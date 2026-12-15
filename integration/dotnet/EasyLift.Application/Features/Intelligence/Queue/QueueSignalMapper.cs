using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;

namespace EasyLift.Application.Features.Intelligence.Queue;

/// <summary>
/// P06 (EL-W06-03): turns the caller's OWN P01 / P02 quotation result or P04 order result (the same answer the detail
/// page shows) into the opaque queue signals of contract §2.2: plan states, reason codes, next action, segment periods,
/// states and next checks. Nothing else crosses: no number, id, customer, unit, amount, text, evidence or link.
/// A failed or degraded source is "not assessed" with its reason (contract §3.2) — never a finding, never "nothing to do".
/// </summary>
public static class QueueSignalMapper
{
    public const int MaxPlans = 10;
    public const int MaxSegments = 400;

    public sealed record QuotationSignals(QueueQuotationSignalsDto? Signals, string? NotAssessedReason);
    public sealed record OrderSignals(QueueOrderSignalsDto? Signals, string? NotAssessedReason);

    public static QuotationSignals FromQuotation(PreviewOutcome outcome, Guid quotationId, int revision)
    {
        if (outcome.StatusCode != 200)
            return new(null, ReasonFor(outcome.StatusCode));
        if (outcome.Body is not AssessmentResultDto r || r.QuotationId != quotationId || r.QuotationRevision != revision)
            return new(null, "source_unavailable");

        var limitationCodes = r.Limitations.Select(l => l.Code).Distinct().ToList();
        var reasonCodes = r.Plans.SelectMany(p => p.Reasons).Select(x => x.Code);
        if (limitationCodes.Concat(reasonCodes).Any(QueueCodes.QuoteDegraded.Contains))
            return new(null, "source_degraded");
        if (r.Plans.Count > MaxPlans)
            return new(null, "source_unavailable");

        // Plan keys become P1, P2, ... in the result's own order (no plan type, supplier or investor identity).
        var refs = new Dictionary<string, string>(StringComparer.Ordinal);
        var plans = new List<QueuePlanSignalDto>();
        foreach (var p in r.Plans)
        {
            var planRef = "P" + (plans.Count + 1);
            if (!refs.TryAdd(p.PlanKey, planRef))
                return new(null, "source_unavailable");
            plans.Add(new QueuePlanSignalDto
            {
                PlanRef = planRef,
                State = p.State,
                ReasonCodes = p.Reasons.Select(x => x.Code).Distinct().ToList()
            });
        }

        QueueNextActionDto? next = null;
        if (r.NextAction is PublicActionDto a)
        {
            string? planRef = null;
            if (a.PlanKey is not null)
            {
                if (!refs.TryGetValue(a.PlanKey, out var found))
                    return new(null, "source_unavailable");
                planRef = found;
            }
            next = new QueueNextActionDto { Code = a.Code, PlanRef = planRef };
        }

        return new(new QueueQuotationSignalsDto
        {
            AssessmentState = r.AssessmentState,
            ServiceWindowStart = r.ServiceWindow?.Dates.StartDate,
            Plans = plans,
            NextAction = next,
            LimitationCodes = limitationCodes
        }, null);
    }

    public static OrderSignals FromOrder(PreviewOutcome outcome, Guid orderId)
    {
        if (outcome.StatusCode != 200)
            return new(null, ReasonFor(outcome.StatusCode));
        if (outcome.Body is not OrderPerformanceResultDto r
            || !Guid.TryParse(r.Order.OrderId, out var resultId) || resultId != orderId)
            return new(null, "source_unavailable");

        var segments = r.Obligations
            .SelectMany(o => o.Segments)
            .Select(s => new QueueSegmentSignalDto
            {
                StartDate = s.Period.StartDate,
                EndDateExclusive = s.Period.EndDateExclusive,
                State = s.State,
                NextCheck = s.NextCheck
            })
            .ToList();
        if (segments.Count > MaxSegments)
            return new(null, "source_unavailable");
        return new(new QueueOrderSignalsDto { Segments = segments }, null);
    }

    /// <summary>409 = the record changed while the queue was built; 503 = the source's evaluator or read failed.</summary>
    public static string ReasonFor(int statusCode) => statusCode switch
    {
        409 => "revision_conflict",
        503 => "evaluator_unavailable",
        _ => "source_unavailable"
    };
}
