using System.Globalization;
using EasyLift.Application.Features.Intelligence.Contracts;

namespace EasyLift.Application.Features.Intelligence.Quotations;

/// <summary>
/// Checks that the evaluator's answer is safe to show (EL-T04, EL-T15). JSON shape is already checked when the
/// answer is read (unknown or missing fields are rejected). This class checks what a schema cannot:
/// the answer must belong to this request, use only keys, codes and evidence IDs that .NET sent or allows,
/// stay inside the requested period, never count more units than required or available, and have a plan
/// state that matches its own numbers. Any error = the answer is not used (503).
/// </summary>
public static class EvaluationResultValidator
{
    private static readonly HashSet<string> AssessmentStates = new(StringComparer.Ordinal) { "assessed", "insufficient_evidence" };
    private static readonly HashSet<string> PlanStates = new(StringComparer.Ordinal) { "feasible", "conditional", "insufficient_evidence", "infeasible" };
    private static readonly HashSet<string> EconomicsStates = new(StringComparer.Ordinal) { "comparable", "insufficient_evidence", "unavailable" };

    private static readonly HashSet<string> ReasonCodes = new(StringComparer.Ordinal)
    {
        "equipment_conflict", "requirement_unresolved", "dates_unverified", "incomplete_coverage", "return_unconfirmed",
        "supplier_unconfirmed", "equipment_fit_unconfirmed", "maintenance_unconfirmed", "driver_readiness_unconfirmed",
        "site_clearance_unconfirmed", "commercial_basis_unconfirmed", "material_cost_missing", "data_stale",
        "source_unavailable", "unsupported_supply_class"
    };

    private static readonly HashSet<string> ActionCodes = new(StringComparer.Ordinal)
    {
        "review_supported_plan", "confirm_requirements", "confirm_supplier", "confirm_return", "verify_operations",
        "verify_commercial_terms", "review_alternatives"
    };

    /// <summary>Returns the problems found. An empty list means the answer is safe to use.</summary>
    public static IReadOnlyList<string> Validate(EvaluationInput input, EvaluationResult result)
    {
        var errors = new List<string>();

        // 1. The answer belongs to this request.
        if (result.Kind != "evaluation_result") errors.Add("kind");
        if (result.SchemaVersion != input.SchemaVersion) errors.Add("schemaVersion");
        if (result.CorrelationId != input.CorrelationId) errors.Add("correlationId");
        if (result.AssessmentKey != input.AssessmentKey) errors.Add("assessmentKey");
        if (result.RuleVersion != input.Policy.RuleVersion) errors.Add("ruleVersion");
        if (!AssessmentStates.Contains(result.AssessmentState)) errors.Add($"assessmentState '{result.AssessmentState}'");
        if (input.ServiceWindow is null && result.AssessmentState != "insufficient_evidence")
            errors.Add("assessmentState must be insufficient_evidence without a service window");

        var evidence = input.Evidence.Select(e => e.EvidenceId).ToHashSet(StringComparer.Ordinal);
        var requirements = input.Requirements.ToDictionary(r => r.RequirementKey, StringComparer.Ordinal);
        var unresolved = input.Requirements.Any(r => r.RequiredUnits is null);

        DateTime? windowStart = null, windowEnd = null;
        if (input.ServiceWindow is not null)
        {
            windowStart = ParseUtc(input.ServiceWindow.Interval.StartUtc);
            windowEnd = ParseUtc(input.ServiceWindow.Interval.EndUtcExclusive);
        }

        // 2. Exactly the plans that were sent.
        var sentPlans = input.CandidatePlans.ToDictionary(p => p.PlanKey, StringComparer.Ordinal);
        var seenPlans = new HashSet<string>(StringComparer.Ordinal);
        foreach (var plan in result.Plans)
        {
            var where = $"plan '{plan.PlanKey}'";
            if (!sentPlans.TryGetValue(plan.PlanKey, out var sent)) { errors.Add($"{where}: unknown planKey"); continue; }
            if (!seenPlans.Add(plan.PlanKey)) errors.Add($"{where}: duplicate");
            if (plan.PlanType != sent.PlanType) errors.Add($"{where}: planType changed");
            if (!PlanStates.Contains(plan.State)) errors.Add($"{where}: state '{plan.State}'");

            CheckReasons(errors, where, plan.Reasons, evidence);
            CheckCoverage(errors, where, plan, sent, requirements, evidence, windowStart, windowEnd, unresolved);
        }
        if (seenPlans.Count != sentPlans.Count) errors.Add("plans: not every plan that was sent was answered");

        // 3. Economics: no costs were sent, so no amounts may come back.
        if (!EconomicsStates.Contains(result.Economics.State)) errors.Add($"economics.state '{result.Economics.State}'");
        var costsSent = input.CandidatePlans.Any(p => p.CostComponents.Count > 0);
        if (!costsSent && (result.Economics.KnownCosts.Count > 0 || result.Economics.State == "comparable"))
            errors.Add("economics: amounts returned although no costs were sent");
        CheckReasons(errors, "economics", result.Economics.Limitations, evidence);

        // 4. Limitations and next action.
        CheckReasons(errors, "limitations", result.Limitations, evidence);
        if (result.NextAction is not null)
        {
            if (!ActionCodes.Contains(result.NextAction.Code)) errors.Add($"nextAction code '{result.NextAction.Code}'");
            if (result.NextAction.PlanKey is not null && !sentPlans.ContainsKey(result.NextAction.PlanKey))
                errors.Add("nextAction: unknown planKey");
            CheckEvidence(errors, "nextAction", result.NextAction.EvidenceIds, evidence);
        }

        return errors;
    }

    private static void CheckCoverage(
        List<string> errors, string where, InternalPlanDto plan, CandidatePlanDto sent,
        Dictionary<string, RequirementInputDto> requirements, HashSet<string> evidence,
        DateTime? windowStart, DateTime? windowEnd, bool unresolved)
    {
        if (windowStart is null || windowEnd is null)
        {
            if (plan.Coverage.Count > 0) errors.Add($"{where}: coverage without a service window");
            if (plan.State is "feasible" or "conditional" or "infeasible")
                errors.Add($"{where}: state '{plan.State}' without a service window");
            return;
        }

        // Capacity the plan really has: per requirement, and in total (one unit = one capacity).
        var capacityByRequirement = sent.CoverageClaims
            .GroupBy(c => c.RequirementKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.GroupBy(c => c.SupplyKey).Sum(s => s.First().CapacityUnits), StringComparer.Ordinal);
        var totalCapacity = sent.CoverageClaims.GroupBy(c => c.SupplyKey).Sum(s => s.First().CapacityUnits);

        var rows = new List<(string Key, DateTime Start, DateTime End, int Covered, int Verified, int Required)>();
        foreach (var c in plan.Coverage)
        {
            var row = $"{where} coverage '{c.RequirementKey}'";
            if (!requirements.TryGetValue(c.RequirementKey, out var req) || req.RequiredUnits is null)
            {
                errors.Add($"{row}: unknown or unresolved requirement");
                continue;
            }
            if (c.RequiredUnits != req.RequiredUnits) errors.Add($"{row}: requiredUnits changed");
            if (c.VerifiedUnits < 0 || c.ConditionalUnits < 0) errors.Add($"{row}: negative units");
            if (c.VerifiedUnits + c.ConditionalUnits > req.RequiredUnits) errors.Add($"{row}: more units than required");
            var available = capacityByRequirement.TryGetValue(c.RequirementKey, out var cap) ? cap : 0;
            if (c.VerifiedUnits + c.ConditionalUnits > available) errors.Add($"{row}: more units than were offered");
            CheckEvidence(errors, row, c.EvidenceIds, evidence);

            if (!TryParseUtc(c.Interval.StartUtc, out var s) || !TryParseUtc(c.Interval.EndUtcExclusive, out var e))
            {
                errors.Add($"{row}: invalid interval");
                continue;
            }
            if (s >= e) errors.Add($"{row}: start is not before end");
            if (s < windowStart || e > windowEnd) errors.Add($"{row}: outside the requested period");
            rows.Add((c.RequirementKey, s, e, c.VerifiedUnits + c.ConditionalUnits, c.VerifiedUnits, req.RequiredUnits.Value));
        }

        // No overlapping rows for one requirement; for feasible/conditional plans the rows must cover the whole period.
        foreach (var group in rows.GroupBy(r => r.Key, StringComparer.Ordinal))
        {
            var ordered = group.OrderBy(r => r.Start).ToList();
            for (var i = 1; i < ordered.Count; i++)
                if (ordered[i].Start < ordered[i - 1].End) errors.Add($"{where}: overlapping coverage rows for '{group.Key}'");

            if (plan.State is "feasible" or "conditional")
            {
                var gapless = ordered.Count > 0 && ordered[0].Start == windowStart && ordered[^1].End == windowEnd
                              && ordered.Zip(ordered.Skip(1)).All(p => p.First.End == p.Second.Start);
                if (!gapless) errors.Add($"{where}: state '{plan.State}' but '{group.Key}' is not covered for the whole period");
            }
        }

        // The same unit cannot be counted twice across requirements at the same time.
        var points = rows.SelectMany(r => new[] { r.Start, r.End }).Distinct().OrderBy(t => t).ToList();
        for (var i = 0; i + 1 < points.Count; i++)
        {
            var mid = points[i];
            var inUse = rows.Where(r => r.Start <= mid && mid < r.End).Sum(r => r.Covered);
            if (inUse > totalCapacity) errors.Add($"{where}: more units in use at {IntelligenceJson.Utc(mid)} than the plan has");
        }

        // The plan state must match its own numbers.
        var knownRequirements = requirements.Values.Where(r => r.RequiredUnits is not null).Select(r => r.RequirementKey).ToHashSet(StringComparer.Ordinal);
        var everyRequirementHasRows = knownRequirements.All(k => rows.Any(r => r.Key == k));
        var allFull = rows.All(r => r.Covered == r.Required);
        var allVerified = rows.All(r => r.Verified == r.Required);
        if (plan.State == "feasible" && (unresolved || !everyRequirementHasRows || !allVerified))
            errors.Add($"{where}: 'feasible' does not match its coverage");
        if (plan.State == "conditional" && (unresolved || !everyRequirementHasRows || !allFull || allVerified))
            errors.Add($"{where}: 'conditional' does not match its coverage");
        if (plan.State == "infeasible" && rows.Count > 0 && allFull)
            errors.Add($"{where}: 'infeasible' although every requirement is covered");
    }

    private static void CheckReasons(List<string> errors, string where, IEnumerable<ReasonDto> reasons, HashSet<string> evidence)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var r in reasons)
        {
            if (!ReasonCodes.Contains(r.Code)) errors.Add($"{where}: reason code '{r.Code}'");
            if (!seen.Add(r.Code)) errors.Add($"{where}: duplicate reason '{r.Code}'");
            CheckEvidence(errors, $"{where} reason '{r.Code}'", r.EvidenceIds, evidence);
        }
    }

    private static void CheckEvidence(List<string> errors, string where, IEnumerable<string> ids, HashSet<string> evidence)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            if (!evidence.Contains(id)) errors.Add($"{where}: unknown evidence ID");
            if (!seen.Add(id)) errors.Add($"{where}: duplicate evidence ID");
        }
    }

    private static DateTime ParseUtc(string value)
        => TryParseUtc(value, out var d) ? d : throw new InvalidOperationException("Invalid UTC value in the evaluation input.");

    private static bool TryParseUtc(string value, out DateTime utc)
        => DateTime.TryParseExact(value, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out utc);
}