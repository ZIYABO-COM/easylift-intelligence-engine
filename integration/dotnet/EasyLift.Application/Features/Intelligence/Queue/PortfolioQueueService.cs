using System.Globalization;
using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Orders;
using EasyLift.Application.Features.Intelligence.Quotations;
using Microsoft.Extensions.Logging;

namespace EasyLift.Application.Features.Intelligence.Queue;

public interface IPortfolioQueueService
{
    Task<PreviewOutcome> QueryAsync(string requestBody, QueueAccess access, CancellationToken ct);
}

/// <summary>
/// P06 (EL-W06-03 / 04): the portfolio review queue (docs/P06/P06_Portfolio_Queue_Contract_v1.md).
/// 1 request check (400) -> 2 page token check against this caller and these filters (400) -> 3 scope first: only the
/// sources the caller holds, filtered by anchor type -> 4 bounded candidate reads in one read-only snapshot -> 5 each
/// candidate assessed by the ACCEPTED P01 / P02 or P04 service as the same caller (a failure = not assessed, never a
/// finding) -> 6 private evaluator EL-QUEUE-1.0 on opaque keys and codes -> 7 .NET validation (503 if unsafe) ->
/// 8 links built here from the anchor id -> 9 one page with a signed token.
/// Transient: nothing is stored (no queue, job or assignment) and no EasyLift record changes (EL-T17). Logging as P01 – P05:
/// one line per outcome with correlation ID, status, outcome code and duration only.
/// </summary>
public sealed class PortfolioQueueService : IPortfolioQueueService
{
    /// <summary>Time budget for assessing candidates (P06-C1 fallback); later candidates are not assessed (partial).</summary>
    public static readonly TimeSpan CandidateBudget = TimeSpan.FromSeconds(25);
    public const int MaxTokenLength = 512;

    private readonly IIntelligenceReadStore _store;
    private readonly IIntelligenceQueueReadStore _queue;
    private readonly IQuotationPreviewService _quotes;
    private readonly IOrderPerformancePreviewService _orders;
    private readonly IQueueEvaluatorClient _evaluator;
    private readonly QueuePageTokens _tokens;
    private readonly TimeProvider _clock;
    private readonly ILogger<PortfolioQueueService> _logger;

    public PortfolioQueueService(
        IIntelligenceReadStore store, IIntelligenceQueueReadStore queue, IQuotationPreviewService quotes,
        IOrderPerformancePreviewService orders, IQueueEvaluatorClient evaluator, QueuePageTokens tokens,
        TimeProvider clock, ILogger<PortfolioQueueService> logger)
    {
        _store = store;
        _queue = queue;
        _quotes = quotes;
        _orders = orders;
        _evaluator = evaluator;
        _tokens = tokens;
        _clock = clock;
        _logger = logger;
    }

    public async Task<PreviewOutcome> QueryAsync(string requestBody, QueueAccess access, CancellationToken ct)
    {
        var correlationId = Guid.NewGuid();
        var started = _clock.GetTimestamp();
        try
        {
            var outcome = await QueryCoreAsync(requestBody, access, correlationId, ct);
            _logger.LogInformation(
                "Intelligence portfolio queue {CorrelationId} finished: status {StatusCode}, outcome {Outcome}, {ElapsedMs} ms.",
                correlationId, outcome.StatusCode, OutcomeCode(outcome), (long)_clock.GetElapsedTime(started).TotalMilliseconds);
            return outcome;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            _logger.LogInformation("Intelligence portfolio queue {CorrelationId} cancelled by the caller after {ElapsedMs} ms.",
                correlationId, (long)_clock.GetElapsedTime(started).TotalMilliseconds);
            throw;
        }
    }

    private static string OutcomeCode(PreviewOutcome outcome) => outcome.Body switch
    {
        ProblemDto p => p.Code,
        PortfolioQueueResultDto r => r.Completeness.State,
        _ => "unknown"
    };

    private sealed record ParsedRequest(QueueFiltersDto Filters, int PageSize, string? PageToken);

    private async Task<PreviewOutcome> QueryCoreAsync(string requestBody, QueueAccess access, Guid correlationId, CancellationToken ct)
    {
        // 1. Request shape -> 400 (nothing read)
        if (!TryParse(requestBody, out var request, out var error))
            return Problem(400, correlationId, "invalid_request", error);

        var now = _clock.GetUtcNow().UtcDateTime;
        var assessedAt = new DateTime(now.Ticks - now.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
        var assessmentDate = OwnedFleetProjectionBuilder.BusinessDate(assessedAt);
        var filtersFingerprint = QueuePageTokens.FiltersFingerprint(request!.Filters);
        var authFingerprint = access.AuthorizationFingerprint();

        // 2. Page token: bound to this caller's authorization context, these filters, the rule version and the day -> 400
        QueuePagePosition? position = null;
        if (request.PageToken is string token)
        {
            position = _tokens.Verify(token, assessmentDate, filtersFingerprint, authFingerprint);
            if (position is null)
                return Problem(400, correlationId, "invalid_request",
                    "The list has changed or this page link is no longer valid. Start again from the first page.");
        }

        // 3. Scope first (contract §3.1): a source the caller does not hold is not read, not assessed and not counted.
        var types = request.Filters.AnchorTypes;
        var quoteActive = access.Quotations is not null && (types.Count == 0 || types.Contains(QueueCodes.Quotation));
        var orderActive = access.Orders is not null && (types.Count == 0 || types.Contains(QueueCodes.RentalOrder));
        var bound = QueueInputBuilder.BoundFor((quoteActive ? 1 : 0) + (orderActive ? 1 : 0));

        try
        {
            // 4. Bounded candidate reads, one read-only snapshot
            var reads = await _store.InSnapshotAsync<(QueueCandidateRead<QueueQuotationCandidate> Quotes, QueueCandidateRead<QueueOrderCandidate> Orders)>(async inner =>
            {
                var q = quoteActive
                    ? await _queue.GetQueueQuotationCandidatesAsync(OwnedFleetProjectionBuilder.LocalMidnightUtc(assessmentDate), bound, inner)
                    : new QueueCandidateRead<QueueQuotationCandidate>(0, Array.Empty<QueueQuotationCandidate>());
                var o = orderActive
                    ? await _queue.GetQueueOrderCandidatesAsync(bound, inner)
                    : new QueueCandidateRead<QueueOrderCandidate>(0, Array.Empty<QueueOrderCandidate>());
                return (Quotes: q, Orders: o);
            }, ct);

            // 5. Each candidate through the accepted service, as the same caller
            var assessed = new List<QueueAssessment>();
            var budgetStart = _clock.GetTimestamp();
            foreach (var c in reads.Quotes.Selected)
            {
                var candidate = new QueueCandidate(QueueCodes.Quotation, c.Id, c.Number, c.Revision, c.Status.ToString(),
                    c.ValidUntilUtc is DateTime v ? (DateOnly?)OwnedFleetProjectionBuilder.BusinessDate(v) : null);
                if (_clock.GetElapsedTime(budgetStart) > CandidateBudget)
                {
                    assessed.Add(new QueueAssessment(candidate, "deadline_exceeded", null, null));
                    continue;
                }
                var mapped = await AssessQuotationAsync(c, access.Quotations!, ct);
                assessed.Add(new QueueAssessment(candidate, mapped.NotAssessedReason, mapped.Signals, null));
            }
            foreach (var c in reads.Orders.Selected)
            {
                var candidate = new QueueCandidate(QueueCodes.RentalOrder, c.Id, c.Number, null, c.Status.ToString(), null);
                if (_clock.GetElapsedTime(budgetStart) > CandidateBudget)
                {
                    assessed.Add(new QueueAssessment(candidate, "deadline_exceeded", null, null));
                    continue;
                }
                var mapped = await AssessOrderAsync(c, access.Orders!, ct);
                assessed.Add(new QueueAssessment(candidate, mapped.NotAssessedReason, null, mapped.Signals));
            }

            // 6. Private evaluator on opaque keys and codes
            var built = QueueInputBuilder.Build(correlationId, assessmentDate, request.Filters,
                new QueueSourceRead(access.Quotations is not null, quoteActive, reads.Quotes.Found),
                new QueueSourceRead(access.Orders is not null, orderActive, reads.Orders.Found),
                assessed);
            var evaluation = await _evaluator.EvaluateAsync(built.Input, ct);

            // 7. The answer must be safe to show
            var problems = QueueEvaluationValidator.Validate(built.Input, evaluation);
            if (problems.Count > 0)
            {
                _logger.LogWarning("Intelligence portfolio queue {CorrelationId}: evaluator answer rejected ({Count} problems, first: {First}).",
                    correlationId, problems.Count, problems[0]);
                return Unavailable(correlationId);
            }

            // 8 + 9. Links from the anchor id, then one page
            return new PreviewOutcome(200, BuildPage(correlationId, assessedAt, assessmentDate, request, built, evaluation,
                position, filtersFingerprint, authFingerprint));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Candidate read failed, evaluator down / timeout / unreadable answer: a failed read can never be an empty queue.
            _logger.LogWarning("Intelligence portfolio queue {CorrelationId} unavailable: {ErrorType}", correlationId, ex.GetType().Name);
            return Unavailable(correlationId);
        }
    }

    private async Task<QueueSignalMapper.QuotationSignals> AssessQuotationAsync(QueueQuotationCandidate c, PreviewAccess access, CancellationToken ct)
    {
        try
        {
            // P01 / P02 preview WITHOUT a scenario (no user input exists in a queue), pinned to this revision.
            var body = "{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":"
                       + c.Revision.ToString(CultureInfo.InvariantCulture) + "}";
            var outcome = await _quotes.PreviewAsync(c.Id, body, access, ct);
            return QueueSignalMapper.FromQuotation(outcome, c.Id, c.Revision);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return new QueueSignalMapper.QuotationSignals(null, "source_unavailable");
        }
    }

    private async Task<QueueSignalMapper.OrderSignals> AssessOrderAsync(QueueOrderCandidate c, OrderPerformanceAccess access, CancellationToken ct)
    {
        try
        {
            // P04 preview with window null (the P04 default window), as the detail page opens it.
            const string body = "{\"kind\":\"order_performance_request\",\"schemaVersion\":\"1.0\"}";
            var outcome = await _orders.PreviewAsync(c.Id, body, access, ct);
            return QueueSignalMapper.FromOrder(outcome, c.Id);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return new QueueSignalMapper.OrderSignals(null, "source_unavailable");
        }
    }

    private PortfolioQueueResultDto BuildPage(
        Guid correlationId, DateTime assessedAt, DateOnly assessmentDate, ParsedRequest request, QueueInputBuild built,
        PortfolioQueueEvaluation evaluation, QueuePagePosition? position, string filtersFingerprint, string authFingerprint)
    {
        var all = evaluation.Groups.Select(g =>
        {
            var c = built.ByKey[g.AnchorKey];
            var key = new QueueGroupKey(g.DecisionDate, c.AnchorType, c.Number, c.Id);
            return (Key: key, Group: g, Candidate: c);
        }).ToList();

        var start = 0;
        if (position is not null)
        {
            start = all.FindIndex(x => QueueGroupKey.Compare(x.Key, position.After) > 0);
            if (start < 0) start = all.Count;
        }
        var page = all.Skip(start).Take(request.PageSize).ToList();
        var more = start + page.Count < all.Count;

        var groups = page.Select((x, i) => new QueueResultGroupDto
        {
            Position = start + i + 1,
            Anchor = new QueueAnchorDto
            {
                Type = x.Candidate.AnchorType,
                Number = x.Candidate.Number,
                Revision = x.Candidate.Revision,
                Status = x.Candidate.Status,
                // Built here from the anchor id only — never from the evaluator. Opening it runs the detail page's own checks.
                Link = (x.Candidate.AnchorType == QueueCodes.Quotation ? "/quotations/" : "/rental-orders/") + x.Candidate.Id.ToString("D")
            },
            DecisionDate = x.Group.DecisionDate,
            DecisionDateBasis = x.Group.DecisionDateBasis,
            Findings = x.Group.Findings
        }).ToList();

        return new PortfolioQueueResultDto
        {
            CorrelationId = correlationId.ToString(),
            AssessedAt = IntelligenceJson.Utc(assessedAt),
            AssessmentDate = IntelligenceJson.Date(assessmentDate),
            Filters = request.Filters,
            Groups = groups,
            Counts = evaluation.Counts,
            Completeness = evaluation.Completeness,
            Page = new QueuePageDto
            {
                PageSize = request.PageSize,
                Returned = groups.Count,
                NextPageToken = more && page.Count > 0
                    ? _tokens.Issue(page[^1].Key, assessmentDate, filtersFingerprint, authFingerprint)
                    : null
            },
            Limitations = evaluation.Limitations
        };
    }

    private static bool TryParse(string body, out ParsedRequest? request, out string error)
    {
        request = null;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(body))
        {
            error = "The request body is empty.";
            return false;
        }
        PortfolioQueueRequest? r;
        try
        {
            r = JsonSerializer.Deserialize<PortfolioQueueRequest>(body, IntelligenceJson.Options);
        }
        catch (JsonException)
        {
            error = "The request is not a valid portfolio_queue_request (check field names and types).";
            return false;
        }
        if (r is null || r.Kind != "portfolio_queue_request")
        {
            error = "kind must be portfolio_queue_request.";
            return false;
        }
        if (r.SchemaVersion != QueueContractVersions.Schema)
        {
            error = $"schemaVersion {QueueContractVersions.Schema} is required.";
            return false;
        }
        var types = r.Filters?.AnchorTypes ?? new List<string>();
        var functions = r.Filters?.ReviewerFunctions ?? new List<string>();
        if (types.Any(t => !QueueCodes.AnchorTypes.Contains(t)) || types.Distinct().Count() != types.Count)
        {
            error = "filters.anchorTypes may contain quotation and rental_order, each once.";
            return false;
        }
        if (functions.Any(f => !QueueCodes.Functions.Contains(f)) || functions.Distinct().Count() != functions.Count)
        {
            error = "filters.reviewerFunctions may contain sales, operations, procurement, finance and commercial_review, each once.";
            return false;
        }
        var pageSize = r.PageSize ?? QueueContractVersions.PageSizeMax;
        if (pageSize is < 1 or > QueueContractVersions.PageSizeMax)
        {
            error = $"pageSize must be between 1 and {QueueContractVersions.PageSizeMax}.";
            return false;
        }
        if (r.PageToken is not null && (r.PageToken.Length is 0 or > MaxTokenLength
                                        || r.PageToken.Any(ch => !(char.IsAsciiLetterOrDigit(ch) || ch == '-' || ch == '_'))))
        {
            error = "The page link is not valid. Start again from the first page.";
            return false;
        }
        // Normalized (canonical order) filters: used for the evaluator, the result echo and the token fingerprint.
        var normalized = new QueueFiltersDto
        {
            AnchorTypes = QueueCodes.AnchorTypes.Where(types.Contains).ToList(),
            ReviewerFunctions = QueueCodes.Functions.Where(functions.Contains).ToList()
        };
        request = new ParsedRequest(normalized, pageSize, r.PageToken);
        return true;
    }

    private static PreviewOutcome Unavailable(Guid correlationId)
        => Problem(503, correlationId, "temporarily_unavailable",
            "The review queue is temporarily unavailable, so no list is shown. Quotations and rental orders are not affected.");

    private static PreviewOutcome Problem(int status, Guid correlationId, string code, string message)
        => new(status, new ProblemDto { CorrelationId = correlationId, Code = code, Message = message });
}
