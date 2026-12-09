using EasyLift.Application.Features.Intelligence.Contracts;

namespace EasyLift.Application.Features.Intelligence.Orders;

/// <summary>
/// P04 (EL-W04-03, contract §5): checks that the evaluator's order-performance answer is safe to show. JSON shape is
/// checked when the answer is read (unknown or missing fields are rejected). This class checks what a schema cannot:
/// the answer belongs to this request, answers exactly the segments .NET sent, uses only known evidence, agrees with
/// the states .NET already decided from the order terms, and never claims a state the facts cannot support
/// (G-P04-07). Any error = the answer is not used (503).
/// </summary>
public static class OrderEvaluationValidator
{
    private static readonly HashSet<string> States = new(StringComparer.Ordinal)
    {
        "not_assessable", "period_open", "reconciliation_required", "covered_confirmed", "covered_alternate",
        "pending_draft", "verified_gap"
    };

    private static readonly HashSet<string> Reasons = new(StringComparer.Ordinal)
    {
        "unit_not_selected", "rate_basis_unsupported", "order_not_billable", "order_period_unknown", "period_not_ended",
        "overlapping_coverage", "partial_match", "obligation_not_demonstrated", "deployment_link_missing",
        "work_not_approved", "source_read_incomplete"
    };

    private static readonly HashSet<string> NextChecks = new(StringComparer.Ordinal)
    {
        "none", "select_unit_on_order", "link_deployment_to_order", "approve_timesheet", "confirm_draft_invoice",
        "review_overlapping_invoices", "verify_alternate_coverage", "check_billing_record", "await_period_end"
    };

    private static readonly HashSet<string> Limitations = new(StringComparer.Ordinal)
    {
        "historical_terms_unavailable", "quantification_withheld", "billing_schedule_unconfirmed",
        "alternate_coverage_fallback", "rate_basis_unsupported"
    };

    /// <summary>Returns the problems found. An empty list means the answer is safe to use.</summary>
    public static IReadOnlyList<string> Validate(OrderPerformanceInput input, OrderPerformanceEvaluation ev, EffectiveObligation ob)
    {
        var errors = new List<string>();

        // 1. The answer belongs to this request.
        if (ev.Kind != "order_performance_evaluation") errors.Add("kind");
        if (ev.SchemaVersion != input.SchemaVersion) errors.Add("schemaVersion");
        if (ev.RuleVersion != input.RuleVersion) errors.Add("ruleVersion");
        if (ev.CorrelationId != input.CorrelationId) errors.Add("correlationId");

        // 2. Exactly the segments that were sent, in the same order.
        var expected = new List<(string Key, string Start, string End, SegmentPlan Plan)>();
        for (var i = 0; i < input.Obligations.Count; i++)
            for (var j = 0; j < input.Obligations[i].Segments.Count; j++)
            {
                var s = input.Obligations[i].Segments[j];
                expected.Add((input.Obligations[i].ObligationKey, s.StartDate, s.EndDateExclusive, ob.Obligations[i].Segments[j]));
            }
        if (ev.Segments.Count != expected.Count)
        {
            errors.Add("segment count");
            return errors;
        }

        var evidence = input.Evidence.Select(e => e.EvidenceKey).ToHashSet(StringComparer.Ordinal);
        var assessment = DateOnly.Parse(input.AssessmentDate);
        var complete = input.Completeness is { Orders: "complete", Deployments: "complete", Work: "complete", Invoices: "complete" };

        for (var n = 0; n < ev.Segments.Count; n++)
        {
            var s = ev.Segments[n];
            var (key, start, end, plan) = expected[n];
            var where = $"segment {n}";
            if (s.ObligationKey != key || s.Period.StartDate != start || s.Period.EndDateExclusive != end)
            {
                errors.Add($"{where}: does not match the input segment");
                continue;
            }
            if (!States.Contains(s.State)) errors.Add($"{where}: state '{s.State}'");
            if (!NextChecks.Contains(s.NextCheck)) errors.Add($"{where}: nextCheck '{s.NextCheck}'");
            if (s.ReasonCodes.Any(r => !Reasons.Contains(r))) errors.Add($"{where}: unknown reason");
            if (s.ReasonCodes.Distinct(StringComparer.Ordinal).Count() != s.ReasonCodes.Count) errors.Add($"{where}: duplicate reason");
            if (s.EvidenceKeys.Any(k => !evidence.Contains(k))) errors.Add($"{where}: unknown evidence");

            // 3. States .NET decided from the order terms must be the evaluator's states too (and only those).
            if (plan.PreState is not null)
            {
                if (s.State != plan.PreState || !s.ReasonCodes.SequenceEqual(plan.Reasons) || s.NextCheck != plan.NextCheck)
                    errors.Add($"{where}: disagrees with the order terms ({plan.PreState})");
                continue;
            }
            if (s.State is "not_assessable" or "period_open")
                errors.Add($"{where}: {s.State} for a segment that the order terms make assessable");

            // 4. The state must be supported by the facts that were sent.
            var segEnd = DateOnly.Parse(end);
            var obligation = input.Obligations.First(o => o.ObligationKey == key);
            // Approved work of THIS obligation's unit only (another unit's timesheet invoice says nothing here).
            var unitDeployments = input.Deployments.Where(d => d.UnitKey == obligation.UnitKey).Select(d => d.DeploymentKey).ToHashSet(StringComparer.Ordinal);
            var approvedWork = input.Work.Where(w => w.Status == "approved" && unitDeployments.Contains(w.DeploymentKey))
                .Select(w => $"work:{w.WorkKey}").ToHashSet(StringComparer.Ordinal);
            var live = input.Invoices.Where(i => i.Status != "cancelled").ToList();
            bool Contains(DateWindowDto? p) => p is not null
                && string.CompareOrdinal(p.StartDate, start) <= 0 && string.CompareOrdinal(p.EndDateExclusive, end) >= 0;
            bool OrderInvoice(OrderInvoiceDto i) => i.PathType == "rental_order" && i.SourceMatch == "this_order"
                                                   && i.CustomerMatch && Contains(i.Period);
            bool DirectInvoice(OrderInvoiceDto i) => i.PathType == "timesheet" && i.CustomerMatch && approvedWork.Contains(i.SourceMatch);

            switch (s.State)
            {
                case "covered_confirmed":
                    if (!live.Any(i => i.Status == "confirmed" && DirectInvoice(i)))
                        errors.Add($"{where}: covered_confirmed without a confirmed timesheet invoice of approved work");
                    break;
                case "covered_alternate":
                    if (!live.Any(i => i.Status == "confirmed" && OrderInvoice(i) && i.ObligationCopies.Contains(key)))
                        errors.Add($"{where}: covered_alternate without a confirmed order invoice holding a line copy");
                    if (!ev.Limitations.Contains("alternate_coverage_fallback"))
                        errors.Add($"{where}: covered_alternate without the alternate_coverage_fallback limitation");
                    break;
                case "pending_draft":
                    if (!live.Any(i => i.Status == "draft" && (DirectInvoice(i) || (OrderInvoice(i) && i.ObligationCopies.Contains(key)))))
                        errors.Add($"{where}: pending_draft without a matching draft invoice");
                    break;
                case "verified_gap":
                    if (!complete) errors.Add($"{where}: verified_gap with incomplete reads");
                    if (segEnd > assessment) errors.Add($"{where}: verified_gap for a period that has not ended");
                    if (live.Any(i => OrderInvoice(i) || DirectInvoice(i)))
                        errors.Add($"{where}: verified_gap although a matching invoice exists");
                    if (!input.Deployments.Any(d => d.OrderLinked && d.UnitKey == obligation.UnitKey))
                        errors.Add($"{where}: verified_gap without a linked deployment");
                    break;
                case "reconciliation_required":
                    if (s.ReasonCodes.Count == 0) errors.Add($"{where}: reconciliation_required without a reason");
                    break;
            }
            if (s.State != "reconciliation_required" && s.ReasonCodes.Count > 0)
                errors.Add($"{where}: reasons on a {s.State} segment");
        }

        // 5. No amounts without an approved quantification policy (EL-D07); fixed limitations present.
        if (input.QuantificationPolicyVersion is null && (!ev.Quantification.Withheld || ev.Quantification.Gaps.Count > 0))
            errors.Add("amounts without an approved quantification policy");
        if (ev.Limitations.Any(l => !Limitations.Contains(l))) errors.Add("unknown limitation");
        foreach (var required in new[] { "historical_terms_unavailable", "billing_schedule_unconfirmed" })
            if (!ev.Limitations.Contains(required)) errors.Add($"missing limitation {required}");
        if (ev.Quantification.Withheld && !ev.Limitations.Contains("quantification_withheld"))
            errors.Add("missing limitation quantification_withheld");
        return errors;
    }
}
