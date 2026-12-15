using EasyLift.Application.Features.Intelligence.Contracts;

namespace EasyLift.Application.Features.Intelligence.Queue;

/// <summary>
/// P06 (EL-W06-03): .NET check of the evaluator answer before anything is shown (contract §7; same rules as
/// check_queue_evaluation_semantics in evaluator/src/easylift_evaluator/queue_contract.py). Any problem -> the answer is
/// not used (safe 503). Checks: versions and correlation; every anchor key known, assessed and grouped once; every finding
/// supported by that candidate's own signals and the reviewer-function table; no duplicate; filters respected; decision
/// date and order (§4.5); counts, completeness and limitations equal to the values recomputed from the input (§4.6).
/// </summary>
public static class QueueEvaluationValidator
{
    public static IReadOnlyList<string> Validate(PortfolioQueueInput input, PortfolioQueueEvaluation ev)
    {
        var errors = new List<string>();
        if (ev.Kind != "portfolio_queue_evaluation") errors.Add("kind must be portfolio_queue_evaluation");
        if (ev.SchemaVersion != QueueContractVersions.Schema) errors.Add("schemaVersion differs");
        if (ev.RuleVersion != QueueContractVersions.Rule) errors.Add("ruleVersion differs");
        if (ev.CorrelationId != input.CorrelationId) errors.Add("correlationId differs from the input");

        var candidates = input.Candidates.ToDictionary(c => c.AnchorKey, StringComparer.Ordinal);
        var functions = input.Filters.ReviewerFunctions.ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var keys = new List<(bool Missing, string Date, int Type, int Rank)>();

        foreach (var g in ev.Groups)
        {
            var where = $"group {g.AnchorKey}";
            if (!candidates.TryGetValue(g.AnchorKey, out var c)) { errors.Add($"{where}: unknown anchorKey"); continue; }
            if (!seen.Add(g.AnchorKey)) errors.Add($"{where}: anchor grouped twice");
            if (c.Assessment != "assessed") { errors.Add($"{where}: a candidate that was not assessed cannot have findings"); continue; }
            if (g.Findings.Count == 0) errors.Add($"{where}: a group needs at least one finding");
            CheckFindings(where, g.Findings, c.AnchorType, errors);
            if (functions.Count > 0 && g.Findings.Any(f => !functions.Contains(f.ReviewerFunction)))
                errors.Add($"{where}: finding outside the reviewer-function filter");

            (string? Date, string Basis) want;
            if (c.AnchorType == QueueCodes.Quotation)
            {
                var q = c.Quotation;
                if (q is null) { errors.Add($"{where}: quotation signals missing"); continue; }
                want = q.ServiceWindowStart is not null ? (q.ServiceWindowStart, "service_window_start")
                     : c.FallbackDecisionDate is not null ? (c.FallbackDecisionDate, "valid_until")
                     : ((string?)null, "none");
                if (q.NextAction is null || q.NextAction.Code == "review_supported_plan")
                    errors.Add($"{where}: a quotation with no next action or a supported plan is not actionable");
                if (q.LimitationCodes.Any(QueueCodes.QuoteDegraded.Contains))
                    errors.Add($"{where}: a degraded quotation result is not assessed, never a finding");
                CheckQuotationFindings(where, q, g.Findings, errors);
            }
            else
            {
                var o = c.Order;
                if (o is null) { errors.Add($"{where}: order signals missing"); continue; }
                var actionable = o.Segments.Where(s => !QueueCodes.OrderNotActionableChecks.Contains(s.NextCheck)).ToList();
                if (actionable.Count == 0) { errors.Add($"{where}: order has no actionable segment"); continue; }
                want = (actionable.Select(s => s.StartDate).Min(StringComparer.Ordinal), "earliest_actionable_period");
                var pairs = actionable.Select(s => (s.State, s.NextCheck)).ToHashSet();
                foreach (var f in g.Findings)
                    if (!pairs.Contains((f.Code, f.NextCheck)))
                        errors.Add($"{where}: finding {f.Code}/{f.NextCheck} has no actionable segment");
            }
            if (g.DecisionDate != want.Date || g.DecisionDateBasis != want.Basis)
                errors.Add($"{where}: decision date must be {want.Date ?? "null"} ({want.Basis})");
            keys.Add((g.DecisionDate is null, g.DecisionDate ?? "", QueueCodes.AnchorOrder(c.AnchorType), c.TieBreakRank));
        }

        for (var i = 1; i < keys.Count; i++)
            if (Compare(keys[i - 1], keys[i]) > 0) { errors.Add("groups must be ordered by decision date, anchor type, tie-break rank"); break; }

        var counts = Count(ev.Groups);
        if (!SameCounts(ev.Counts, counts)) errors.Add("counts differ from the groups");
        var comp = ExpectedCompleteness(input);
        if (!SameCompleteness(ev.Completeness, comp)) errors.Add($"completeness must be {comp.State}");
        var undated = input.Candidates.Any(c => c.Assessment == "assessed" && c.AnchorType == QueueCodes.Quotation
                                                && c.Quotation?.ServiceWindowStart is null);
        var lim = ExpectedLimitations(comp, undated);
        if (!ev.Limitations.SequenceEqual(lim, StringComparer.Ordinal)) errors.Add($"limitations must be {string.Join(",", lim)}");
        return errors;
    }

    private static int Compare((bool Missing, string Date, int Type, int Rank) a, (bool Missing, string Date, int Type, int Rank) b)
    {
        var c = a.Missing.CompareTo(b.Missing);
        if (c != 0) return c;
        c = string.CompareOrdinal(a.Date, b.Date);
        if (c != 0) return c;
        c = a.Type.CompareTo(b.Type);
        return c != 0 ? c : a.Rank.CompareTo(b.Rank);
    }

    /// <summary>Contract §4.2: a quotation finding comes from the decision plan (the plan named by the next action), or -
    /// only when no plan is named - from any plan; a summary finding only in its documented case.</summary>
    private static void CheckQuotationFindings(string where, QueueQuotationSignalsDto q, List<QueueFindingDto> findings, List<string> errors)
    {
        if (q.NextAction is null) return;                       // already rejected as not actionable
        HashSet<string> allowed;
        string summary, from;
        if (q.NextAction.PlanRef is not null)
        {
            var plan = q.Plans.FirstOrDefault(p => p.PlanRef == q.NextAction.PlanRef);
            allowed = plan is null ? new HashSet<string>(StringComparer.Ordinal) : plan.ReasonCodes.ToHashSet(StringComparer.Ordinal);
            summary = "plan_conditions_unconfirmed";
            from = $"the decision plan {q.NextAction.PlanRef}";
        }
        else
        {
            allowed = q.Plans.SelectMany(p => p.ReasonCodes).ToHashSet(StringComparer.Ordinal);
            summary = "no_feasible_plan";
            from = "any plan (no plan named by the next action)";
        }
        var mapped = allowed.Any(QueueCodes.QuoteReasonNextCheck.ContainsKey);
        foreach (var f in findings)
        {
            if (QueueCodes.QuoteSummaryCodes.Contains(f.Code))
            {
                if (f.Code != summary || mapped)
                    errors.Add($"{where}: summary finding {f.Code} is not allowed for this result");
                else if (f.Code == "plan_conditions_unconfirmed" && f.NextCheck != q.NextAction.Code)
                    errors.Add($"{where}: plan_conditions_unconfirmed takes the result's own next action");
            }
            else if (!allowed.Contains(f.Code))
                errors.Add($"{where}: finding {f.Code} is not a reason of {from}");
        }
    }

    private static void CheckFindings(string where, List<QueueFindingDto> findings, string anchorType, List<string> errors)
    {
        var wantSource = anchorType == QueueCodes.Quotation ? "quotation_assessment" : "order_performance";
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < findings.Count; i++)
        {
            var f = findings[i];
            var fw = $"{where} finding {i + 1}";
            if (f.Source != wantSource) errors.Add($"{fw}: source must be {wantSource}");
            if (!QueueCodes.NextCheckFunction.TryGetValue(f.NextCheck, out var function) || function != f.ReviewerFunction)
                errors.Add($"{fw}: reviewer function does not match the table for {f.NextCheck}");
            if (anchorType == QueueCodes.Quotation)
            {
                if (QueueCodes.QuoteReasonNextCheck.TryGetValue(f.Code, out var check))
                {
                    if (check != f.NextCheck) errors.Add($"{fw}: {f.Code} has next check {check}");
                }
                else if (f.Code == "no_feasible_plan")
                {
                    if (f.NextCheck != "review_alternatives") errors.Add($"{fw}: no_feasible_plan has next check review_alternatives");
                }
                else if (f.Code != "plan_conditions_unconfirmed")
                    errors.Add($"{fw}: {f.Code} is not a quotation finding");
            }
            else if (!QueueCodes.OrderFindingStates.Contains(f.Code))
                errors.Add($"{fw}: {f.Code} is not an order finding");
            var key = anchorType == QueueCodes.RentalOrder ? f.Code + "/" + f.NextCheck : f.Code;
            if (!seen.Add(key)) errors.Add($"{fw}: duplicate finding {key}");
            if (i > 0 && CompareFindings(findings[i - 1], f) > 0)
                errors.Add($"{where}: findings must be ordered by reviewer function, then code");
        }
    }

    /// <summary>Reviewer function (table order), then code, then next check — ordinal, as the evaluator sorts.</summary>
    public static int CompareFindings(QueueFindingDto a, QueueFindingDto b)
    {
        var c = QueueCodes.FunctionOrder(a.ReviewerFunction).CompareTo(QueueCodes.FunctionOrder(b.ReviewerFunction));
        if (c != 0) return c;
        c = string.CompareOrdinal(a.Code, b.Code);
        return c != 0 ? c : string.CompareOrdinal(a.NextCheck, b.NextCheck);
    }

    /// <summary>Counts of contract §4.6: permitted, filtered findings of the assessed candidate set.</summary>
    public static QueueCountsDto Count(IReadOnlyList<QueueEvaluatedGroupDto> groups)
    {
        int N(string function) => groups.Sum(g => g.Findings.Count(f => f.ReviewerFunction == function));
        return new QueueCountsDto
        {
            Basis = "assessed_candidate_set",
            Groups = groups.Count,
            Findings = groups.Sum(g => g.Findings.Count),
            ByReviewerFunction = new QueueFunctionCountsDto
            {
                Sales = N("sales"), Operations = N("operations"), Procurement = N("procurement"),
                Finance = N("finance"), CommercialReview = N("commercial_review")
            }
        };
    }

    public static QueueCompletenessDto ExpectedCompleteness(PortfolioQueueInput input)
    {
        var assessed = input.Candidates.Count(c => c.Assessment == "assessed");
        var notAssessed = input.Candidates.Count - assessed;
        var sources = new[] { (QueueCodes.Quotation, input.Sources.Quotation), (QueueCodes.RentalOrder, input.Sources.RentalOrder) };
        var notInScope = sources.Where(s => s.Item2.Scope == "not_in_scope").Select(s => s.Item1).ToList();
        var bound = sources.Any(s => s.Item2.CandidatesFound > s.Item2.CandidatesSent);
        var state = notInScope.Count == sources.Length ? "no_sources_in_scope"
                  : bound || notAssessed > 0 ? "partial"
                  : "complete";
        return new QueueCompletenessDto
        {
            State = state, CandidatesAssessed = assessed, NotAssessed = notAssessed, BoundReached = bound, SourcesNotInScope = notInScope
        };
    }

    public static List<string> ExpectedLimitations(QueueCompletenessDto comp, bool quotationUndated)
    {
        var lim = new List<string> { "rules_unconfirmed" };
        if (comp.SourcesNotInScope.Count > 0) lim.Add("source_not_in_scope");
        if (comp.BoundReached) lim.Add("bound_reached");
        if (comp.NotAssessed > 0) lim.Add("candidates_not_assessed");
        if (quotationUndated) lim.Add("quotation_dates_not_stored");
        return lim;
    }

    private static bool SameCounts(QueueCountsDto a, QueueCountsDto b)
        => a.Basis == b.Basis && a.Groups == b.Groups && a.Findings == b.Findings
           && QueueCodes.Functions.All(f => a.ByReviewerFunction.Get(f) == b.ByReviewerFunction.Get(f));

    private static bool SameCompleteness(QueueCompletenessDto a, QueueCompletenessDto b)
        => a.State == b.State && a.CandidatesAssessed == b.CandidatesAssessed && a.NotAssessed == b.NotAssessed
           && a.BoundReached == b.BoundReached && a.SourcesNotInScope.SequenceEqual(b.SourcesNotInScope, StringComparer.Ordinal);
}
