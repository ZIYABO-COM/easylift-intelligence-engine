using System.Globalization;
using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Orders;
using EasyLift.Application.Features.Intelligence.Quotations;
using Microsoft.Extensions.Logging;

namespace EasyLift.Application.Features.Intelligence.Extensions;

public interface IOrderExtensionPreviewService
{
    Task<PreviewOutcome> PreviewAsync(Guid orderId, string requestBody, ExtensionAccess access, CancellationToken ct);
}

/// <summary>
/// P05 (EL-W05-05): order-extension preview for one rental order (contract §2 - §8). Check the request, read the order
/// and all commitments in ONE read-only snapshot, build the transient scenario, call the private evaluator (only for an
/// assessable scenario), validate its answer, add the P04 history, map the public result. Nothing is saved, no
/// extension, reservation, price or other ERP record is created or changed (EL-T17). Same logging rule as P01 / P04:
/// one line per outcome with correlation ID, status, outcome code and duration only.
/// </summary>
public sealed class OrderExtensionPreviewService : IOrderExtensionPreviewService
{
    private readonly IIntelligenceReadStore _store;
    private readonly IIntelligenceOrderReadStore _orders;
    private readonly IIntelligenceExtensionReadStore _extension;
    private readonly IIntelligenceFinanceReadStore _finance;
    private readonly IExtensionEvaluatorClient _evaluator;
    private readonly IOrderPerformancePreviewService _performance;
    private readonly TimeProvider _clock;
    private readonly ILogger<OrderExtensionPreviewService> _logger;

    public OrderExtensionPreviewService(
        IIntelligenceReadStore store, IIntelligenceOrderReadStore orders, IIntelligenceExtensionReadStore extension,
        IIntelligenceFinanceReadStore finance, IExtensionEvaluatorClient evaluator, IOrderPerformancePreviewService performance,
        TimeProvider clock, ILogger<OrderExtensionPreviewService> logger)
    {
        _store = store;
        _orders = orders;
        _extension = extension;
        _finance = finance;
        _evaluator = evaluator;
        _performance = performance;
        _clock = clock;
        _logger = logger;
    }

    public async Task<PreviewOutcome> PreviewAsync(Guid orderId, string requestBody, ExtensionAccess access, CancellationToken ct)
    {
        var correlationId = Guid.NewGuid();
        var started = _clock.GetTimestamp();
        try
        {
            var outcome = await PreviewCoreAsync(orderId, requestBody, access, correlationId, ct);
            _logger.LogInformation(
                "Intelligence order extension {CorrelationId} finished: status {StatusCode}, outcome {Outcome}, {ElapsedMs} ms.",
                correlationId, outcome.StatusCode, OutcomeCode(outcome), (long)_clock.GetElapsedTime(started).TotalMilliseconds);
            return outcome;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            _logger.LogInformation(
                "Intelligence order extension {CorrelationId} cancelled by the caller after {ElapsedMs} ms.",
                correlationId, (long)_clock.GetElapsedTime(started).TotalMilliseconds);
            throw;
        }
    }

    private static string OutcomeCode(PreviewOutcome outcome) => outcome.Body switch
    {
        ProblemDto p => p.Code,
        OrderExtensionResultDto r => r.Outcome,
        _ => "unknown"
    };

    private async Task<PreviewOutcome> PreviewCoreAsync(
        Guid orderId, string requestBody, ExtensionAccess access, Guid correlationId, CancellationToken ct)
    {
        // 1. Request shape -> 400
        if (!TryParseRequest(requestBody, out var request, out var proposed, out var error))
            return Problem(400, correlationId, "invalid_request", error);

        // 2. This order's scope -> 404 (same answer for "does not exist" and "not yours to see")
        if (!access.CanViewRentalOrders)
            return NotFound(correlationId);

        try
        {
            var now = _clock.GetUtcNow().UtcDateTime;
            var assessedAt = new DateTime(now.Ticks - now.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
            var assessmentDate = OwnedFleetProjectionBuilder.BusinessDate(assessedAt);

            // 3. All reads in ONE read-only snapshot (sub-rentals only when the caller may see them).
            var facts = await _store.InSnapshotAsync(
                inner => ExtensionFactsReader.ReadAsync(_store, _orders, _extension, orderId, access.CanViewSubRentals, inner), ct);
            if (facts is null)
                return NotFound(correlationId);
            var stamp = IntelligenceJson.Utc(facts.Order.StampUtc);
            if (request!.ExpectedStamp is not null && request.ExpectedStamp != stamp)
                return Problem(409, correlationId, "revision_conflict",
                    "This rental order has changed since the page was opened. Reload the order and check again.");

            // 4. The transient scenario (never saved).
            var scenario = ExtensionScenarioBuilder.Build(facts.Order, facts.PlannedReturnDateUtc, proposed);
            if (!scenario.IsAssessable)
            {
                var naHistory = await ExtensionHistoryBuilder.ReadAsync(_performance, _finance, orderId, stamp, access.History, ct);
                return new PreviewOutcome(200, ExtensionResultMapper.NotAssessable(facts, scenario, naHistory, correlationId, assessedAt, assessmentDate));
            }

            // 5. Evaluator input (opaque keys) -> private evaluator -> .NET check of the answer (contract §5).
            BuiltExtensionInput built;
            try
            {
                built = ExtensionInputBuilder.Build(facts, scenario, assessmentDate, assessedAt, correlationId);
            }
            catch (ExtensionInputBuilder.BoundsExceededException ex)
            {
                _logger.LogWarning("Intelligence order extension {CorrelationId}: bounds exceeded ({Reason}).", correlationId, ex.Message);
                return Unavailable(correlationId);
            }
            var evaluation = await _evaluator.EvaluateAsync(built.Input, ct);
            var problems = ExtensionEvaluationValidator.Validate(built.Input, evaluation);
            if (problems.Count > 0)
            {
                _logger.LogWarning("Intelligence order extension {CorrelationId}: evaluator answer rejected ({Count} problems, first: {First}).",
                    correlationId, problems.Count, problems[0]);
                return Unavailable(correlationId);
            }

            // 6. History: the accepted P04 result, separately (its failure never hides the conflict result).
            var history = await ExtensionHistoryBuilder.ReadAsync(_performance, _finance, orderId, stamp, access.History, ct);

            return new PreviewOutcome(200, ExtensionResultMapper.Map(facts, scenario, built, evaluation, access, history, assessedAt, assessmentDate));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // A failed commitment read or evaluator call never becomes a conflict conclusion (review §7).
            _logger.LogWarning("Intelligence order extension {CorrelationId} unavailable: {ErrorType}", correlationId, ex.GetType().Name);
            return Unavailable(correlationId);
        }
    }

    public static bool TryParseRequest(string body, out OrderExtensionRequest? request, out DateOnly proposed, out string error)
    {
        request = null;
        proposed = default;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(body))
        {
            error = "The request body is empty.";
            return false;
        }
        try
        {
            request = JsonSerializer.Deserialize<OrderExtensionRequest>(body, IntelligenceJson.Options);
        }
        catch (JsonException)
        {
            error = "The request is not a valid order_extension_request (check field names and types).";
            return false;
        }
        if (request is null || request.Kind != "order_extension_request")
        {
            error = "kind must be order_extension_request.";
            return false;
        }
        if (request.SchemaVersion != ExtensionContractVersions.Schema)
        {
            error = $"schemaVersion {ExtensionContractVersions.Schema} is required.";
            return false;
        }
        if (request.ExpectedStamp is not null &&
            !DateTime.TryParseExact(request.ExpectedStamp, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out _))
        {
            error = "expectedStamp must be a UTC time such as 2027-01-10T08:30:00Z.";
            return false;
        }
        if (!DateOnly.TryParseExact(request.ProposedLastDay, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out proposed))
        {
            error = "proposedLastDay must use the format YYYY-MM-DD.";
            return false;
        }
        if (proposed.Year < 2000 || proposed.Year > 2100)
        {
            error = "proposedLastDay is outside the supported range.";
            return false;
        }
        return true;
    }

    private static PreviewOutcome NotFound(Guid correlationId)
        => Problem(404, correlationId, "not_found", "The rental order was not found.");

    private static PreviewOutcome Unavailable(Guid correlationId)
        => Problem(503, correlationId, "temporarily_unavailable",
            "The extension check is temporarily unavailable. The rental order itself is not affected.");

    private static PreviewOutcome Problem(int status, Guid correlationId, string code, string message)
        => new(status, new ProblemDto { CorrelationId = correlationId, Code = code, Message = message });
}
