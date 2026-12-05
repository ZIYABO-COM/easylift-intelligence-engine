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

        // A partial (truncated) fleet list can only under-report capacity, so it can never prove "infeasible" (R4-A).
        var fleetPartial = input.Projections.Any(p => p.Code == "fleet" && p.State == "partial");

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

            if (fleetPartial && plan.State == "infeasible") errors.Add($"{where}: 'infeasible' cannot be proved with a partial fleet list");

            CheckReasons(errors, where, plan.Reasons, evidence);
            CheckCoverage(errors, where, plan, sent, requirements, evidence, windowStart, windowEnd, unresolved);
        }
        if (seenPlans.Count != sentPlans.Count) errors.Add("plans: not every plan that was sent was answered");

        // 3. Economics: no costs sent -> no amounts may come back; costs sent -> every amount must be reproducible
        //    from the components .NET sent (P02 EL-W02-04): no invented amounts, no zero for missing data, no ranking.
        if (!EconomicsStates.Contains(result.Economics.State)) errors.Add($"economics.state '{result.Economics.State}'");
        var costsSent = input.CandidatePlans.Any(p => p.CostComponents.Count > 0);
        if (!costsSent && (result.Economics.KnownCosts.Count > 0 || result.Economics.State == "comparable"))
            errors.Add("economics: amounts returned although no costs were sent");
        if (costsSent) CheckKnownCosts(errors, input, result);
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

        // Review item R4-B: the claimed units must be achievable with the real, eligible physical units, not just
        // fit an aggregate total. In every time segment one unit serves at most its capacity across all requirements.
        CheckPhysicalUnits(errors, where, sent, rows, windowStart.Value, windowEnd.Value);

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

    private enum UnitUse { None, Conditional, Verified }

    /// <summary>
    /// What one claimed unit can give in one time segment, with the same rules as the evaluator: right supply type,
    /// inside its free window, not blocked, no blocked or unknown gate; a pending gate makes it conditional.
    /// </summary>
    private static UnitUse UseInSegment(CoverageClaimDto claim, string planType, DateTime s, DateTime e)
    {
        if (planType != "mixed" && claim.SupplyType != planType) return UnitUse.None;
        if (claim.CandidateWindow is null
            || !TryParseUtc(claim.CandidateWindow.StartUtc, out var cs)
            || !TryParseUtc(claim.CandidateWindow.EndUtcExclusive, out var ce)
            || s < cs || e > ce) return UnitUse.None;
        foreach (var b in claim.BlockedWindows)
        {
            if (!TryParseUtc(b.Interval.StartUtc, out var bs) || !TryParseUtc(b.Interval.EndUtcExclusive, out var be)) return UnitUse.None;
            if (bs < e && s < be) return UnitUse.None;
        }
        if (claim.Gates.Any(g => g.State is "blocked" or "unknown")) return UnitUse.None;
        return claim.Gates.Any(g => g.State == "pending") ? UnitUse.Conditional : UnitUse.Verified;
    }

    private static void CheckPhysicalUnits(
        List<string> errors, string where, CandidatePlanDto sent,
        List<(string Key, DateTime Start, DateTime End, int Covered, int Verified, int Required)> rows,
        DateTime windowStart, DateTime windowEnd)
    {
        if (rows.Count == 0) return;

        var points = new SortedSet<DateTime> { windowStart, windowEnd };
        foreach (var r in rows) { points.Add(r.Start); points.Add(r.End); }
        foreach (var c in sent.CoverageClaims)
        {
            var windows = c.BlockedWindows.Select(b => b.Interval).ToList();
            if (c.CandidateWindow is not null) windows.Add(c.CandidateWindow);
            foreach (var w in windows)
                foreach (var v in new[] { w.StartUtc, w.EndUtcExclusive })
                    if (TryParseUtc(v, out var t) && t > windowStart && t < windowEnd) points.Add(t);
        }

        var supplies = sent.CoverageClaims.GroupBy(c => c.SupplyKey, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => (Key: g.Key, Capacity: g.First().CapacityUnits)).ToList();
        var requirementKeys = rows.Select(r => r.Key).Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();

        var list = points.ToList();
        for (var i = 0; i + 1 < list.Count; i++)
        {
            var (s, e) = (list[i], list[i + 1]);
            var demand = requirementKeys.ToDictionary(k => k,
                k => rows.FirstOrDefault(r => r.Key == k && r.Start <= s && s < r.End), StringComparer.Ordinal);
            var needed = demand.Values.Sum(r => r.Covered);
            if (needed == 0) continue;

            // Network: source -> (requirement, verified) and (requirement, conditional) -> unit -> sink.
            // Verified units can only be counted as verified, conditional units only as conditional (as in the evaluator).
            var reqCount = requirementKeys.Count;
            var source = 0; var sink = 1;
            int VNode(int n) => 2 + n;
            int CNode(int n) => 2 + reqCount + n;
            int UNode(int n) => 2 + 2 * reqCount + n;
            var net = new MaxFlow(2 + 2 * reqCount + supplies.Count);
            for (var r = 0; r < reqCount; r++)
            {
                var row = demand[requirementKeys[r]];
                net.Add(source, VNode(r), row.Verified);
                net.Add(source, CNode(r), row.Covered - row.Verified);
            }
            for (var u = 0; u < supplies.Count; u++) net.Add(UNode(u), sink, supplies[u].Capacity);
            foreach (var c in sent.CoverageClaims)
            {
                var r = requirementKeys.IndexOf(c.RequirementKey);
                if (r < 0) continue;
                var u = supplies.FindIndex(x => x.Key == c.SupplyKey);
                var use = UseInSegment(c, sent.PlanType, s, e);
                if (use == UnitUse.Verified) net.Add(VNode(r), UNode(u), c.CapacityUnits);
                if (use == UnitUse.Conditional) net.Add(CNode(r), UNode(u), c.CapacityUnits);
            }
            if (net.Run(source, sink) < needed)
                errors.Add($"{where}: coverage at {IntelligenceJson.Utc(s)} cannot be achieved with the eligible units");
        }
    }

    /// <summary>Small max-flow (Edmonds-Karp) for the physical-unit check.</summary>
    private sealed class MaxFlow(int nodes)
    {
        private readonly List<int[]>[] _graph = Enumerable.Range(0, nodes).Select(_ => new List<int[]>()).ToArray();

        public void Add(int from, int to, int capacity)
        {
            if (capacity <= 0) return;
            _graph[from].Add(new[] { to, capacity, _graph[to].Count });
            _graph[to].Add(new[] { from, 0, _graph[from].Count - 1 });
        }

        public int Run(int source, int sink)
        {
            var total = 0;
            while (true)
            {
                var prev = new (int Node, int Edge)?[_graph.Length];
                var queue = new Queue<int>();
                queue.Enqueue(source);
                prev[source] = (source, -1);
                while (queue.Count > 0 && prev[sink] is null)
                {
                    var u = queue.Dequeue();
                    for (var i = 0; i < _graph[u].Count; i++)
                    {
                        var edge = _graph[u][i];
                        if (edge[1] > 0 && prev[edge[0]] is null) { prev[edge[0]] = (u, i); queue.Enqueue(edge[0]); }
                    }
                }
                if (prev[sink] is null) return total;
                var push = int.MaxValue;
                for (var v = sink; v != source; v = prev[v]!.Value.Node)
                    push = Math.Min(push, _graph[prev[v]!.Value.Node][prev[v]!.Value.Edge][1]);
                for (var v = sink; v != source; v = prev[v]!.Value.Node)
                {
                    var (u, i) = prev[v]!.Value;
                    var edge = _graph[u][i];
                    edge[1] -= push;
                    _graph[v][edge[2]][1] += push;
                }
                total += push;
            }
        }
    }

    /// <summary>
    /// P02 EL-W02-04: each known cost must equal the sum of the plan's VERIFIED components for plan-level obligations
    /// plus the verified components of SOME of its supplies (the ones the evaluator found in use), all in the stated
    /// currency and tax basis. A plan without any verified amount may not appear (never a verified zero for missing
    /// data). "comparable" needs an approved economic policy.
    /// </summary>
    private static void CheckKnownCosts(List<string> errors, EvaluationInput input, EvaluationResult result)
    {
        if (result.Economics.State == "comparable" && input.Policy.EconomicPolicyVersion is null)
            errors.Add("economics: 'comparable' without an approved economic policy");

        var sent = input.CandidatePlans.ToDictionary(p => p.PlanKey, StringComparer.Ordinal);
        var evidence = input.Evidence.Select(e => e.EvidenceId).ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var cost in result.Economics.KnownCosts)
        {
            if (!TryReadPlanCost(cost, out var planKey, out var amount, out var currency, out var tax))
            {
                errors.Add("economics: unreadable knownCost");
                continue;
            }
            var where = $"economics knownCost '{planKey}'";
            if (!sent.TryGetValue(planKey, out var plan)) { errors.Add($"{where}: unknown planKey"); continue; }
            if (cost.TryGetProperty("evidenceIds", out var ids) && ids.ValueKind == System.Text.Json.JsonValueKind.Array)
                CheckEvidence(errors, where, ids.EnumerateArray().Select(x => x.GetString() ?? string.Empty), evidence);
            else errors.Add($"{where}: evidenceIds missing");
            if (!seen.Add(planKey)) errors.Add($"{where}: duplicate");

            var supplyKeys = plan.CoverageClaims.Select(c => c.SupplyKey).ToHashSet(StringComparer.Ordinal);
            var verified = plan.CostComponents.Select(ReadComponent)
                .Where(c => c is { State: "verified", Amount: not null })
                .Select(c => c!.Value).ToList();
            if (verified.Count == 0) { errors.Add($"{where}: amount without any verified component"); continue; }
            if (verified.Any(c => c.Currency != currency || c.TaxBasis != tax))
                errors.Add($"{where}: currency or tax basis differs from the components");

            var fixedPart = verified.Where(c => !supplyKeys.Contains(c.Obligation)).Sum(c => c.Amount!.Value);
            var optional = verified.Where(c => supplyKeys.Contains(c.Obligation)).Select(c => c.Amount!.Value).ToList();
            if (!ReachableTotal(fixedPart, optional, amount))
                errors.Add($"{where}: amount does not match the verified components");
        }
    }

    private static bool ReachableTotal(decimal fixedPart, List<decimal> optional, decimal target)
    {
        if (optional.Count > 16) return fixedPart + optional.Sum() == target;
        for (var mask = 0; mask < 1 << optional.Count; mask++)
        {
            var sum = fixedPart;
            for (var i = 0; i < optional.Count; i++) if ((mask & (1 << i)) != 0) sum += optional[i];
            if (sum == target) return true;
        }
        return false;
    }

    private readonly record struct Component(string State, string Obligation, decimal? Amount, string? Currency, string? TaxBasis);

    private static Component? ReadComponent(System.Text.Json.JsonElement c)
    {
        try
        {
            decimal? amount = null; string? currency = null, tax = null;
            var a = c.GetProperty("amount");
            if (a.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                amount = decimal.Parse(a.GetProperty("amount").GetString()!, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
                currency = a.GetProperty("currency").GetString();
                tax = a.GetProperty("taxBasis").GetString();
            }
            return new Component(c.GetProperty("state").GetString()!, c.GetProperty("obligationKey").GetString()!, amount, currency, tax);
        }
        catch (Exception) { return null; }
    }

    private static bool TryReadPlanCost(System.Text.Json.JsonElement e, out string planKey, out decimal amount, out string currency, out string tax)
    {
        planKey = currency = tax = string.Empty;
        amount = 0;
        try
        {
            planKey = e.GetProperty("planKey").GetString()!;
            var k = e.GetProperty("knownCost");
            amount = decimal.Parse(k.GetProperty("amount").GetString()!, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            currency = k.GetProperty("currency").GetString()!;
            tax = k.GetProperty("taxBasis").GetString()!;
            return true;
        }
        catch (Exception) { return false; }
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
