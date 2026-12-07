using System.Globalization;
using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using Microsoft.Extensions.Logging;

namespace EasyLift.Application.Features.Intelligence.Quotations;

/// <summary>HTTP status + JSON body for the controller to send.</summary>
public sealed record PreviewOutcome(int StatusCode, object Body);

public interface IQuotationPreviewService
{
    Task<PreviewOutcome> PreviewAsync(Guid quotationId, string requestBody, PreviewAccess access, CancellationToken ct);
}

/// <summary>
/// Quotation preview (P01 owned fleet; P02 adds investor and supplier supply as a mixed plan): check the request, read scoped facts with the read-only store,
/// build the evaluator input, call the private evaluator, check the echo, and build the public answer.
/// Transient: nothing is saved and no EasyLift record is changed.
/// </summary>
public sealed class QuotationPreviewService : IQuotationPreviewService
{
    public const int MaxScenarioDays = 366;

    private readonly IIntelligenceReadStore _store;
    private readonly IIntelligenceSupplyReadStore _supply;
    private readonly IIntelligenceFinanceReadStore _finance;
    private readonly IIntelligenceEvaluatorClient _evaluator;
    private readonly TimeProvider _clock;
    private readonly ILogger<QuotationPreviewService> _logger;

    public QuotationPreviewService(
        IIntelligenceReadStore store, IIntelligenceSupplyReadStore supply, IIntelligenceFinanceReadStore finance,
        IIntelligenceEvaluatorClient evaluator, TimeProvider clock, ILogger<QuotationPreviewService> logger)
    {
        _store = store;
        _supply = supply;
        _finance = finance;
        _evaluator = evaluator;
        _clock = clock;
        _logger = logger;
    }

    public async Task<PreviewOutcome> PreviewAsync(Guid quotationId, string requestBody, PreviewAccess access, CancellationToken ct)
    {
        // P03 F-P03-01 (EL-T25): every outcome is logged once with its correlation ID, status, outcome code and duration.
        // Only these values are logged: never the request body, amounts, names, tokens or other business facts.
        var correlationId = Guid.NewGuid();
        var started = _clock.GetTimestamp();
        try
        {
            var outcome = await PreviewCoreAsync(quotationId, requestBody, access, correlationId, ct);
            _logger.LogInformation(
                "Intelligence preview {CorrelationId} finished: status {StatusCode}, outcome {Outcome}, {ElapsedMs} ms.",
                correlationId, outcome.StatusCode, OutcomeCode(outcome), (long)_clock.GetElapsedTime(started).TotalMilliseconds);
            return outcome;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            _logger.LogInformation(
                "Intelligence preview {CorrelationId} cancelled by the caller after {ElapsedMs} ms.",
                correlationId, (long)_clock.GetElapsedTime(started).TotalMilliseconds);
            throw;
        }
    }

    private static string OutcomeCode(PreviewOutcome outcome) => outcome.Body switch
    {
        ProblemDto p => p.Code,
        AssessmentResultDto r => r.AssessmentState,
        _ => "unknown"
    };

    private async Task<PreviewOutcome> PreviewCoreAsync(
        Guid quotationId, string requestBody, PreviewAccess access, Guid correlationId, CancellationToken ct)
    {
        // 1. Request shape and limits -> 400
        if (!TryParseRequest(requestBody, out var request, out var start, out var end, out var error))
            return Problem(400, correlationId, "invalid_request", error);

        // 2. Scope -> 404 (same answer for "does not exist" and "not yours to see")
        if (!access.CanViewQuotations)
            return NotFound(correlationId);

        try
        {
            // 3 + 4. All reads in ONE read-only snapshot (consistent facts, review item R2-F).
            var expectedRevision = request!.ExpectedRevision;
            var snapshot = await _store.InSnapshotAsync<(QuotationSnapshot? Quote, PreviewFacts? Facts)>(async inner =>
            {
                var q = await _store.GetQuotationAsync(quotationId, inner);
                if (q is null || q.RevisionNumber != expectedRevision)
                    return (q, null);
                var earlier = q.OriginalQuotationId is Guid earlierId
                    ? await _store.GetQuotationAsync(earlierId, inner)
                    : null;
                return (q, await ReadFactsAsync(q, earlier, access, inner));
            }, ct);

            var quote = snapshot.Quote;
            if (quote is null)
                return NotFound(correlationId);

            // Exact revision -> 409 (never switch revisions silently)
            if (quote.RevisionNumber != expectedRevision)
                return Problem(409, correlationId, "revision_conflict",
                    "This quotation revision has changed. Reload the quotation and review it again.");

            var facts = snapshot.Facts!;

            // 5. Evaluator input
            var assessedAt = _clock.GetUtcNow().UtcDateTime;
            assessedAt = new DateTime(assessedAt.Ticks - assessedAt.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
            var built = OwnedFleetProjectionBuilder.Build(facts, start, end, assessedAt, correlationId, access);

            // 6. Private evaluator
            var result = await _evaluator.EvaluateAsync(built.Input, ct);

            // 7. The answer must be safe to show (EL-T04, EL-T15). Otherwise it is not used.
            var problems = EvaluationResultValidator.Validate(built.Input, result);
            if (problems.Count > 0)
            {
                _logger.LogWarning("Intelligence preview {CorrelationId}: evaluator answer rejected ({Count} problems, first: {First}).",
                    correlationId, problems.Count, problems[0]);
                return Unavailable(correlationId);
            }

            return new PreviewOutcome(200, AssessmentResultMapper.Map(built, result, quote.Id, quote.RevisionNumber));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Evaluator down, timeout, unreadable answer, or a failed read: no defensible result.
            _logger.LogWarning("Intelligence preview {CorrelationId} unavailable: {ErrorType}", correlationId, ex.GetType().Name);
            return Unavailable(correlationId);
        }
    }

    private async Task<PreviewFacts> ReadFactsAsync(
        QuotationSnapshot quote, QuotationSnapshot? earlier, PreviewAccess access, CancellationToken ct)
    {
        var lineUnitIds = quote.Lines.Concat(earlier?.Lines ?? Array.Empty<QuotationLineSnapshot>())
            .Where(l => !l.IsChargeLine && l.EquipmentId is not null)
            .Select(l => l.EquipmentId!.Value)
            .Distinct()
            .ToList();

        var selected = await _store.GetEquipmentAsync(lineUnitIds, ct);

        var currentIds = quote.Lines.Where(l => l.EquipmentId is not null).Select(l => l.EquipmentId!.Value).ToHashSet();
        var categories = selected
            .Where(u => currentIds.Contains(u.Id) && u.CategoryId is not null)
            .Select(u => u.CategoryId!.Value)
            .Distinct()
            .ToList();
        var sameCategory = await _store.GetOwnedUnitsInCategoriesAsync(categories, ct);

        // P02 (EL-W02-03): investor, supplier and unsupported units of the same categories, and the sub-rentals
        // linked to this quotation or its orders. Same snapshot transaction. Ownership shares are not read here
        // (not needed for coverage; identity stays hidden).
        // Caller authorization BEFORE the evaluator input: a source the caller may not use is not read (sub-rentals)
        // or is removed (investor units), so it cannot change any count, state, order, reason or link.
        var fleet = (await _supply.GetFleetUnitsInCategoriesAsync(categories, ct))
            .Where(u => access.CanUseInvestorSupply || !u.IsInvestor)
            .ToList();
        var subRentals = access.CanUseSupplierSupply
            ? await _supply.GetSubRentalsForQuotationAsync(quote.Id, ct)
            : Array.Empty<SubRentalSnapshot>();
        var supply = SupplySourceProjector.Project(fleet, subRentals, Array.Empty<OwnershipShareSnapshot>());

        var units = selected.Concat(sameCategory).Concat(supply.InvestorUnits)
            .GroupBy(u => u.Id).Select(g => g.First()).ToList();
        var unitIds = units.Select(u => u.Id).ToList();

        var commitments = await _store.GetOrderCommitmentsAsync(unitIds, ct);
        var mobilizations = await _store.GetOpenMobilizationsAsync(unitIds, ct);
        // P02 (EL-W02-04): receivables only for a caller allowed to see exposure (not read otherwise).
        var receivables = access.CanViewExposure
            ? await _finance.GetCustomerReceivablesAsync(quote.CustomerId, ct)
            : null;

        // P02 (EL-W02-04): supplier rates (committed records only) and the company currency, only for a caller allowed
        // to see costs (not read otherwise -> no cost components -> economics "unavailable").
        CostFacts? costs = null;
        if (access.CanViewCosts)
        {
            var committedIds = supply.SupplierCapacities.SelectMany(c => c.Slices).SelectMany(s => s.CommittedSubRentalIds)
                .Distinct().ToList();
            var rates = await _supply.GetSubRentalRatesAsync(committedIds, ct);
            costs = new CostFacts(rates.ToDictionary(r => r.Id), await _finance.GetCompanyCurrencyAsync(ct));
        }

        return new PreviewFacts(quote, earlier, units, commitments, mobilizations)
        {
            Supply = supply, Receivables = receivables, Costs = costs
        };
    }

    private static bool TryParseRequest(
        string body, out QuotationAssessmentRequest? request, out DateOnly? start, out DateOnly? end, out string error)
    {
        request = null;
        start = null;
        end = null;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(body))
        {
            error = "The request body is empty.";
            return false;
        }
        try
        {
            request = JsonSerializer.Deserialize<QuotationAssessmentRequest>(body, IntelligenceJson.Options);
        }
        catch (JsonException)
        {
            error = "The request is not a valid quotation_assessment_request (check field names and types).";
            return false;
        }
        if (request is null || request.Kind != "quotation_assessment_request")
        {
            error = "kind must be quotation_assessment_request.";
            return false;
        }
        if (request.SchemaVersion != ContractVersions.Schema)
        {
            error = $"schemaVersion {ContractVersions.Schema} is required.";
            return false;
        }
        if (request.ExpectedRevision < 0)
        {
            error = "expectedRevision must be 0 or more.";
            return false;
        }
        if (request.Scenario is null) return true;

        if (!TryDate(request.Scenario.StartDate, out var s) || !TryDate(request.Scenario.EndDateExclusive, out var e))
        {
            error = "Scenario dates must use the format YYYY-MM-DD.";
            return false;
        }
        if (e <= s)
        {
            error = "The scenario end date must be after the start date.";
            return false;
        }
        if (e.DayNumber - s.DayNumber > MaxScenarioDays)
        {
            error = $"The scenario can be at most {MaxScenarioDays} days long.";
            return false;
        }
        if (s.Year < 2000 || e.Year > 2100)
        {
            error = "The scenario dates are outside the supported range.";
            return false;
        }
        start = s;
        end = e;
        return true;
    }

    private static bool TryDate(string value, out DateOnly date)
        => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static PreviewOutcome NotFound(Guid correlationId)
        => Problem(404, correlationId, "not_found", "The quotation was not found.");

    private static PreviewOutcome Unavailable(Guid correlationId)
        => Problem(503, correlationId, "temporarily_unavailable",
            "The rental decision preview is temporarily unavailable. The quotation itself is not affected.");

    private static PreviewOutcome Problem(int status, Guid correlationId, string code, string message)
        => new(status, new ProblemDto { CorrelationId = correlationId, Code = code, Message = message });
}
