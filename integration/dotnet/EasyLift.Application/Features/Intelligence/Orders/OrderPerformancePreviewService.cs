using System.Globalization;
using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;
using Microsoft.Extensions.Logging;

namespace EasyLift.Application.Features.Intelligence.Orders;

public interface IOrderPerformancePreviewService
{
    Task<PreviewOutcome> PreviewAsync(Guid orderId, string requestBody, OrderPerformanceAccess access, CancellationToken ct);
}

/// <summary>
/// P04 (EL-W04-05): order-performance preview for one rental order (contract sections 2, 7, 8). Check the request,
/// read the order and its sources in ONE read-only snapshot, build the effective obligation and the evaluator input
/// (restricted values removed before evaluation), call the private evaluator, validate the answer, map the result.
/// Transient: nothing is saved and no EasyLift record is changed. Same logging rule as the quotation preview
/// (F-P03-01): one line per outcome with correlation ID, status, outcome code and duration only.
/// </summary>
public sealed class OrderPerformancePreviewService : IOrderPerformancePreviewService
{
    private readonly IIntelligenceReadStore _store;
    private readonly IIntelligenceOrderReadStore _orders;
    private readonly IIntelligenceFinanceReadStore _finance;
    private readonly IOrderEvaluatorClient _evaluator;
    private readonly TimeProvider _clock;
    private readonly ILogger<OrderPerformancePreviewService> _logger;

    public OrderPerformancePreviewService(
        IIntelligenceReadStore store, IIntelligenceOrderReadStore orders, IIntelligenceFinanceReadStore finance,
        IOrderEvaluatorClient evaluator, TimeProvider clock, ILogger<OrderPerformancePreviewService> logger)
    {
        _store = store;
        _orders = orders;
        _finance = finance;
        _evaluator = evaluator;
        _clock = clock;
        _logger = logger;
    }

    public async Task<PreviewOutcome> PreviewAsync(Guid orderId, string requestBody, OrderPerformanceAccess access, CancellationToken ct)
    {
        var correlationId = Guid.NewGuid();
        var started = _clock.GetTimestamp();
        try
        {
            var outcome = await PreviewCoreAsync(orderId, requestBody, access, correlationId, ct);
            _logger.LogInformation(
                "Intelligence order performance {CorrelationId} finished: status {StatusCode}, outcome {Outcome}, {ElapsedMs} ms.",
                correlationId, outcome.StatusCode, OutcomeCode(outcome), (long)_clock.GetElapsedTime(started).TotalMilliseconds);
            return outcome;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            _logger.LogInformation(
                "Intelligence order performance {CorrelationId} cancelled by the caller after {ElapsedMs} ms.",
                correlationId, (long)_clock.GetElapsedTime(started).TotalMilliseconds);
            throw;
        }
    }

    private static string OutcomeCode(PreviewOutcome outcome) => outcome.Body switch
    {
        ProblemDto p => p.Code,
        OrderPerformanceResultDto => "assessed",
        _ => "unknown"
    };

    private sealed record Snapshot(
        OrderTermsSnapshot? Order, EffectiveObligationOutcome? Built, OrderSourcesSnapshot? Sources,
        OrderEconomicsSnapshot? Economics, string? Currency);

    private async Task<PreviewOutcome> PreviewCoreAsync(
        Guid orderId, string requestBody, OrderPerformanceAccess access, Guid correlationId, CancellationToken ct)
    {
        // 1. Request shape and limits -> 400
        if (!TryParseRequest(requestBody, out var request, out var winStart, out var winEnd, out var error))
            return Problem(400, correlationId, "invalid_request", error);

        // 2. Scope -> 404 (same answer for "does not exist" and "not yours to see")
        if (!access.CanViewRentalOrders)
            return NotFound(correlationId);

        try
        {
            var now = _clock.GetUtcNow().UtcDateTime;
            var assessedAt = new DateTime(now.Ticks - now.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
            var assessmentDate = OwnedFleetProjectionBuilder.BusinessDate(assessedAt);

            // 3. All reads in ONE read-only snapshot.
            var snap = await _store.InSnapshotAsync(async inner =>
            {
                var order = await _orders.GetOrderTermsAsync(orderId, inner);
                if (order is null) return new Snapshot(null, null, null, null, null);
                if (request!.ExpectedStamp is not null && request.ExpectedStamp != IntelligenceJson.Utc(order.StampUtc))
                    return new Snapshot(order, null, null, null, null);
                var built = EffectiveObligationBuilder.Build(order, winStart, winEnd, assessmentDate);
                if (built.Obligation is not EffectiveObligation ob || !ob.PeriodKnown)
                    return new Snapshot(order, built, null, null, null);

                var from = DateTime.SpecifyKind(ob.WindowStart.AddDays(-1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
                var to = DateTime.SpecifyKind(ob.WindowEndExclusive.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
                var sources = await _orders.GetOrderSourcesAsync(order, from, to, inner);
                // Restricted values are not READ unless the caller may see them (EL-T14).
                var currency = access.AmountsAllowed || access.CostsAllowed ? await _finance.GetCompanyCurrencyAsync(inner) : null;
                var economics = access.AmountsAllowed || access.CostsAllowed
                    ? await _orders.GetOrderEconomicsAsync(order, sources.Invoices.Select(i => i.Id).ToList(),
                        access.AmountsAllowed, access.CostsAllowed, inner)
                    : OrderEconomicsSnapshot.None;
                return new Snapshot(order, built, sources, economics, currency);
            }, ct);

            if (snap.Order is null)
                return NotFound(correlationId);
            if (snap.Built is null)
                return Problem(409, correlationId, "revision_conflict",
                    "This rental order has changed since the page was opened. Reload the order and check again.");
            if (snap.Built.InvalidRequest is string invalid)
                return Problem(400, correlationId, "invalid_request", invalid);

            var ob = snap.Built.Obligation!;
            var scope = new OrderFieldScope(access.AmountsAllowed, access.CostsAllowed, snap.Currency);
            var sources = snap.Sources
                ?? new OrderSourcesSnapshot(Array.Empty<OrderDeploymentSnapshot>(), Array.Empty<OrderWorkSnapshot>(), Array.Empty<OrderInvoiceSnapshot>(), true);
            if (!sources.InvoicesComplete)
            {
                // Contract section 4: a failed / bounded source read -> 503 (no approved isolation rule in v1).
                _logger.LogWarning("Intelligence order performance {CorrelationId}: invoice read bounded at {Max}.",
                    correlationId, OrderInputBuilderLimits.MaxInvoices);
                return Unavailable(correlationId);
            }

            // 4. Evaluator input (opaque keys; restricted values only in scope)
            var build = OrderInputBuilder.Build(ob, sources, scope, correlationId, assessedAt, assessmentDate,
                snap.Economics ?? OrderEconomicsSnapshot.None);

            // 5. Private evaluator, unless every segment was already decided from the order terms (no known period).
            var evaluation = ob.PeriodKnown
                ? await _evaluator.EvaluateAsync(build.Input, ct)
                : OrderPerformanceResultMapper.FromOrderTerms(build.Input, ob);

            // 6. The answer must be safe to show (contract section 5). Otherwise it is not used.
            var problems = OrderEvaluationValidator.Validate(build.Input, evaluation, ob);
            if (problems.Count > 0)
            {
                _logger.LogWarning("Intelligence order performance {CorrelationId}: evaluator answer rejected ({Count} problems, first: {First}).",
                    correlationId, problems.Count, problems[0]);
                return Unavailable(correlationId);
            }

            return new PreviewOutcome(200, OrderPerformanceResultMapper.Map(ob, build, evaluation, access, scope, assessedAt));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Intelligence order performance {CorrelationId} unavailable: {ErrorType}", correlationId, ex.GetType().Name);
            return Unavailable(correlationId);
        }
    }

    private static bool TryParseRequest(
        string body, out OrderPerformanceRequest? request, out DateOnly? start, out DateOnly? end, out string error)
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
            request = JsonSerializer.Deserialize<OrderPerformanceRequest>(body, IntelligenceJson.Options);
        }
        catch (JsonException)
        {
            error = "The request is not a valid order_performance_request (check field names and types).";
            return false;
        }
        if (request is null || request.Kind != "order_performance_request")
        {
            error = "kind must be order_performance_request.";
            return false;
        }
        if (request.SchemaVersion != OrderContractVersions.Schema)
        {
            error = $"schemaVersion {OrderContractVersions.Schema} is required.";
            return false;
        }
        if (request.ExpectedStamp is not null &&
            !DateTime.TryParseExact(request.ExpectedStamp, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out _))
        {
            error = "expectedStamp must be a UTC time such as 2027-01-10T08:30:00Z.";
            return false;
        }
        if (request.Window is null) return true;
        if (!TryDate(request.Window.StartDate, out var s) || !TryDate(request.Window.EndDateExclusive, out var e))
        {
            error = "Window dates must use the format YYYY-MM-DD.";
            return false;
        }
        if (s.Year < 2000 || e.Year > 2100)
        {
            error = "The window dates are outside the supported range.";
            return false;
        }
        start = s;   // order-period, length and order checks: EffectiveObligationBuilder (-> 400)
        end = e;
        return true;
    }

    private static bool TryDate(string value, out DateOnly date)
        => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static PreviewOutcome NotFound(Guid correlationId)
        => Problem(404, correlationId, "not_found", "The rental order was not found.");

    private static PreviewOutcome Unavailable(Guid correlationId)
        => Problem(503, correlationId, "temporarily_unavailable",
            "The order performance check is temporarily unavailable. The rental order itself is not affected.");

    private static PreviewOutcome Problem(int status, Guid correlationId, string code, string message)
        => new(status, new ProblemDto { CorrelationId = correlationId, Code = code, Message = message });
}

/// <summary>Shared limit (mirrors IntelligenceReadStore.MaxOrderInvoices, which lives in Infrastructure).</summary>
public static class OrderInputBuilderLimits
{
    public const int MaxInvoices = 500;
}
