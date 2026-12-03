using System.Globalization;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Domain.Enums;

namespace EasyLift.Application.Features.Intelligence.Quotations;

/// <summary>What the signed-in reviewer may see (decides links and how much detail a label shows).</summary>
public sealed record PreviewAccess(bool CanViewQuotations, bool CanViewRentalOrders, bool CanViewEquipment);

/// <summary>Everything read from EasyLift for one preview (read-only snapshots).</summary>
public sealed record PreviewFacts(
    QuotationSnapshot Quotation,
    QuotationSnapshot? EarlierRevision,
    IReadOnlyList<EquipmentSnapshot> Units,
    IReadOnlyList<OrderCommitmentSnapshot> Commitments,
    IReadOnlyList<MobilizationSnapshot> Mobilizations);

/// <summary>The evaluator input plus what .NET keeps to build the public answer.</summary>
public sealed class BuiltAssessment
{
    public required EvaluationInput Input { get; init; }
    public required PublicWindowDto? Window { get; init; }
    public required List<PublicRequirementDto> Requirements { get; init; }
    public required IReadOnlyList<PublicEvidenceDto> Evidence { get; init; }
}

/// <summary>
/// Turns EasyLift facts into the evaluator input (P01, owned fleet only). Pure code: no database, no clock.
/// Business rules applied (P00 decisions):
/// - Charge lines are not equipment. A line without a selected unit, or with a non-whole quantity, is unresolved.
/// - ValidUntil is never a rental period. Without scenario dates there is no service window.
/// - UAE business days (UTC+4). Intervals are half-open; same-day handover needs no buffer.
/// - Owned = SourceType Own. The selected unit counts as a fit; other owned units of the same category are
///   candidates whose fit Operations must confirm (conditional).
/// - Draft orders are provisional holds and still block the unit. Open-ended or overdue commitments block
///   until a verified return. An order is released only when Returned/FinalBilling AND the unit is Available.
/// - Allocated/Rented without a date clash = conditional ("after release"). Returned/UnderService without a
///   dated source = unknown.
/// </summary>
public static class OwnedFleetProjectionBuilder
{
    public const string BusinessTimeZone = "Asia/Dubai";
    public const int MaxCandidatesPerCategory = 100;
    public const string FleetPartialEvidenceId = "e-fleet-partial";
    public const string PlanKey = "plan-owned";
    private static readonly TimeSpan UaeOffset = TimeSpan.FromHours(4);   // the UAE has no daylight saving
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Start of a UAE business day, as a UTC instant.</summary>
    public static DateTime LocalMidnightUtc(DateOnly date)
        => DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue) - UaeOffset, DateTimeKind.Utc);

    /// <summary>The UAE business day that a stored UTC value falls on.</summary>
    public static DateOnly BusinessDate(DateTime utc)
        => DateOnly.FromDateTime(DateTime.SpecifyKind(utc, DateTimeKind.Utc) + UaeOffset);

    public static BuiltAssessment Build(
        PreviewFacts facts, DateOnly? startDate, DateOnly? endDateExclusive,
        DateTime assessedAtUtc, Guid correlationId, PreviewAccess access)
    {
        var ctx = new BuildContext(facts, access, IntelligenceJson.Utc(assessedAtUtc), assessedAtUtc);
        var q = facts.Quotation;

        ctx.Add("e-quote", "observed",
            $"Quotation {q.QuotationNumber}, revision {q.RevisionNumber} (the revision you opened)",
            access.CanViewQuotations ? $"/quotations/{q.Id}" : null);

        // ── Service window ──
        EvaluationWindowDto? window = null;
        PublicWindowDto? publicWindow = null;
        if (startDate is DateOnly sd && endDateExclusive is DateOnly ed)
        {
            ctx.WindowStart = LocalMidnightUtc(sd);
            ctx.WindowEnd = LocalMidnightUtc(ed);
            ctx.Add("e-dates", "scenario_assumption",
                $"Scenario dates {Day(sd)} to {Day(ed.AddDays(-1))} (UAE time). Not saved on the quotation.");
            window = new EvaluationWindowDto { Interval = Iv(ctx.WindowStart.Value, ctx.WindowEnd.Value), Basis = "scenario" };
            publicWindow = new PublicWindowDto
            {
                Dates = new DateWindowDto { StartDate = IntelligenceJson.Date(sd), EndDateExclusive = IntelligenceJson.Date(ed) },
                Timezone = BusinessTimeZone,
                Basis = "scenario"
            };
        }
        else
        {
            ctx.Add("e-dates", "missing", "No service dates are set. The quotation's Valid Until date is not a rental period.");
        }

        // ── Requirements and claims ──
        var requirements = new List<RequirementInputDto>();
        var publicRequirements = new List<PublicRequirementDto>();
        var claims = new List<CoverageClaimDto>();
        var equipmentLines = q.Lines.Where(l => !l.IsChargeLine).ToList();

        if (q.QuotationType != QuotationType.Rental || equipmentLines.Count == 0)
        {
            var text = q.QuotationType != QuotationType.Rental
                ? $"Only rental quotations are assessed. This is a {q.QuotationType} quotation."
                : "This quotation revision has no equipment lines.";
            ctx.Add("e-scope", "missing", text);
            var ids = new List<string> { "e-quote", "e-scope" };
            requirements.Add(new RequirementInputDto { RequirementKey = "quotation", RequiredUnits = null, EvidenceIds = ids });
            publicRequirements.Add(new PublicRequirementDto { RequirementKey = "quotation", Label = text, RequiredUnits = null, EvidenceIds = ids });
        }
        else
        {
            var n = 0;
            foreach (var line in equipmentLines)
            {
                n++;
                var key = $"line-{n}";
                var lineEv = $"e-line-{n}";
                var reqEvidence = new List<string> { lineEv, "e-dates" };
                int? required = WholeUnits(line.Quantity);
                var named = line.EquipmentId is Guid nid ? ctx.Unit(nid) : null;

                if (required is null)
                {
                    ctx.Add(lineEv, "missing", $"Line {line.SortOrder}: quantity {line.Quantity.ToString(Inv)} is not a whole number of units.");
                }
                else if (line.EquipmentId is null)
                {
                    required = null;
                    ctx.Add(lineEv, "missing", $"Line {line.SortOrder}: no equipment is selected. The line description is not used as a match.");
                    AddEarlierRevisionHint(ctx, line, n, reqEvidence);
                }
                else if (named is null)
                {
                    required = null;
                    ctx.Add(lineEv, "missing", $"Line {line.SortOrder}: the selected equipment could not be read.");
                }
                else
                {
                    ctx.Add(lineEv, "observed", $"Line {line.SortOrder}: {required} unit(s) required; selected unit {named.EquipmentCode}.");
                }

                requirements.Add(new RequirementInputDto { RequirementKey = key, RequiredUnits = required, EvidenceIds = reqEvidence });
                publicRequirements.Add(new PublicRequirementDto
                {
                    RequirementKey = key,
                    Label = Truncate($"Quotation line {line.SortOrder} · {line.Description}", 160),
                    RequiredUnits = required,
                    EvidenceIds = reqEvidence
                });

                if (required is null || named is null || !ctx.HasWindow) continue;

                // Candidates: the selected unit first, then owned units of the same category (by code).
                var candidates = new List<(EquipmentSnapshot Unit, bool Named)> { (named, true) };
                if (named.CategoryId is Guid cat)
                {
                    var sameCategory = facts.Units
                        .Where(u => u.Id != named.Id && u.CategoryId == cat && u.IsOwned)
                        .OrderBy(u => u.EquipmentCode, StringComparer.Ordinal)
                        .ToList();
                    if (sameCategory.Count > MaxCandidatesPerCategory && !ctx.FleetTruncated)
                    {
                        // Review item R4-A: say so when the candidate list is cut, so a shortfall is never read as proof.
                        ctx.FleetTruncated = true;
                        ctx.Add(FleetPartialEvidenceId, "missing",
                            $"More than {MaxCandidatesPerCategory} owned units in this category; only the first {MaxCandidatesPerCategory} (by unit code) were checked. Units not checked could change the result.");
                    }
                    candidates.AddRange(sameCategory.Take(MaxCandidatesPerCategory).Select(u => (u, false)));
                }

                foreach (var (unit, isNamed) in candidates)
                {
                    var claim = BuildClaim(ctx, unit, isNamed, key, lineEv, reqEvidence);
                    if (claim is not null) claims.Add(claim);
                }
            }
        }

        var observedAt = ctx.ObservedAt;
        var input = new EvaluationInput
        {
            CorrelationId = correlationId,
            AssessmentKey = "qa-" + correlationId.ToString("N")[..12],
            AssessedAt = observedAt,
            Policy = new EvaluationPolicyDto { RuleVersion = ContractVersions.Rule, EconomicPolicyVersion = null },
            ServiceWindow = window,
            Requirements = requirements,
            CandidatePlans = new List<CandidatePlanDto>
            {
                new() { PlanKey = PlanKey, PlanType = "owned", CoverageClaims = claims, CostComponents = new() }
            },
            Projections = new List<ProjectionDto>
            {
                new() { Code = "requirements", State = "complete", ObservedAt = observedAt, EvidenceIds = new() { "e-quote" } },
                new() { Code = "fleet", State = ctx.FleetTruncated ? "partial" : "complete", ObservedAt = observedAt,
                        EvidenceIds = ctx.FleetTruncated ? new() { FleetPartialEvidenceId } : new() },
                new() { Code = "driver_site", State = "not_applicable", ObservedAt = null, EvidenceIds = new() },
                new() { Code = "supplier", State = "not_applicable", ObservedAt = null, EvidenceIds = new() },
                new() { Code = "commercial", State = "not_applicable", ObservedAt = null, EvidenceIds = new() }
            },
            Evidence = ctx.Evidence
                .Select(e => new InternalEvidenceDto { EvidenceId = e.EvidenceId, Kind = e.Kind, ObservedAt = e.ObservedAt })
                .ToList()
        };

        return new BuiltAssessment
        {
            Input = input,
            Window = publicWindow,
            Requirements = publicRequirements,
            Evidence = ctx.Evidence
        };
    }

    private static CoverageClaimDto? BuildClaim(
        BuildContext ctx, EquipmentSnapshot unit, bool isNamed, string requirementKey, string lineEv, List<string> reqEvidence)
    {
        if (!unit.IsOwned)
        {
            if (isNamed)
            {
                var id = $"e-notowned-{requirementKey}";
                ctx.Add(id, "observed", $"Selected unit {unit.EquipmentCode} is not company-owned. This preview covers owned units only.");
                reqEvidence.Add(id);
            }
            return null;
        }
        if (!unit.IsActive || unit.Status is EquipmentStatus.Retired or EquipmentStatus.Purchasing)
        {
            if (isNamed)
            {
                var id = $"e-inactive-{requirementKey}";
                ctx.Add(id, "observed", $"Selected unit {unit.EquipmentCode} is not in active service ({unit.Status}).");
                reqEvidence.Add(id);
            }
            return null;
        }

        var supplyKey = ctx.SupplyKey(unit.Id);
        var unitEv = "e-" + supplyKey;
        ctx.Add(unitEv, "observed", $"Owned unit {unit.EquipmentCode}: current status {unit.Status}.",
            ctx.Access.CanViewEquipment ? $"/equipment/{unit.Id}" : null);

        var ws = ctx.WindowStart!.Value;
        var we = ctx.WindowEnd!.Value;
        var blocked = new List<BlockedWindowDto>();
        var releasedButNotReady = new List<string>();

        foreach (var c in ctx.Facts.Commitments.Where(x => x.EquipmentId == unit.Id))
        {
            var evId = ctx.CommitmentEvidenceId("order", c.OrderLineId);
            if (c.OrderStatus is RentalOrderStatus.Returned or RentalOrderStatus.FinalBilling)
            {
                if (unit.Status == EquipmentStatus.Available) continue;    // released: returned and Available
                ctx.Add(evId, "observed",
                    $"Unit {unit.EquipmentCode}: {OrderName(ctx, c)} is marked {c.OrderStatus}, but the unit is not Available yet.",
                    OrderHref(ctx, c));
                releasedButNotReady.Add(evId);
                continue;
            }

            var (s, e, open) = CommitmentWindow(c.RentalStartDateUtc, c.RentalEndDateUtc ?? c.PlannedReturnDateUtc, ws, we, ctx.AssessedAtUtc);
            if (!(s < we && e > ws)) continue;                                // no overlap with the requested period
            var clipped = Iv(Max(s, ws), Min(e, we));
            var hold = c.OrderStatus == RentalOrderStatus.Draft
                ? (ctx.Access.CanViewRentalOrders ? $"provisional hold by draft rental order {c.OrderNumber}" : "provisional hold by a draft rental order")
                : $"committed to {OrderName(ctx, c)} (status {c.OrderStatus})";
            ctx.Add(evId, "observed",
                $"Unit {unit.EquipmentCode}: {hold}, {Period(s, e, open)}.", OrderHref(ctx, c), clipped);
            blocked.Add(new BlockedWindowDto { Interval = clipped, EvidenceIds = new() { evId } });
        }

        foreach (var m in ctx.Facts.Mobilizations.Where(x => x.EquipmentId == unit.Id))
        {
            var (s, e, open) = CommitmentWindow(m.MobilizationDateUtc, m.DemobilizationDateUtc, ws, we, ctx.AssessedAtUtc);
            if (!(s < we && e > ws)) continue;
            var clipped = Iv(Max(s, ws), Min(e, we));
            var evId = ctx.CommitmentEvidenceId("mob", m.Id);
            ctx.Add(evId, "observed",
                $"Unit {unit.EquipmentCode}: mobilized (open mobilization), {Period(s, e, open)}.", null, clipped);
            blocked.Add(new BlockedWindowDto { Interval = clipped, EvidenceIds = new() { evId } });
        }

        // ── Gates ──
        string fitState;
        List<string> fitEvidence;
        if (isNamed)
        {
            fitState = "passed";
            fitEvidence = new() { lineEv, unitEv };
        }
        else
        {
            var catEv = "e-cat-" + supplyKey;
            ctx.Add(catEv, "derived",
                $"Unit {unit.EquipmentCode} is in the same equipment category as the selected unit. Operations must confirm it fits.");
            fitState = "pending";
            fitEvidence = new() { catEv };
        }

        var maintenanceState = unit.Status is EquipmentStatus.UnderMaintenance or EquipmentStatus.UnderService or EquipmentStatus.Damaged
            ? "unknown" : "passed";

        string returnState;
        if (releasedButNotReady.Count > 0 || unit.Status == EquipmentStatus.Returned) returnState = "unknown";
        else if (unit.Status == EquipmentStatus.Available) returnState = "passed";
        else if (unit.Status is EquipmentStatus.Reserved or EquipmentStatus.Allocated or EquipmentStatus.UnderDelivery
                 or EquipmentStatus.Rented or EquipmentStatus.Installed) returnState = "pending";
        else returnState = "unknown";

        var returnEvidence = new List<string> { unitEv };
        returnEvidence.AddRange(releasedButNotReady);

        return new CoverageClaimDto
        {
            RequirementKey = requirementKey,
            SupplyKey = supplyKey,
            SupplyType = "owned",
            CapacityUnits = 1,
            CandidateWindow = Iv(ws, we),
            BlockedWindows = blocked,
            Gates = new List<GateDto>
            {
                new() { Code = "equipment_fit", State = fitState, EvidenceIds = fitEvidence },
                new() { Code = "maintenance", State = maintenanceState, EvidenceIds = new() { unitEv } },
                new() { Code = "driver", State = "not_applicable", EvidenceIds = new() },
                new() { Code = "site", State = "not_applicable", EvidenceIds = new() },
                new() { Code = "return_readiness", State = returnState, EvidenceIds = returnEvidence.Distinct().ToList() },
                new() { Code = "supplier_commitment", State = "not_applicable", EvidenceIds = new() }
            },
            EvidenceIds = isNamed ? new() { lineEv, unitEv } : new() { unitEv }
        };
    }

    /// <summary>
    /// The period a commitment holds a unit. Unknown start: assume it already holds the unit.
    /// No end, or an end already in the past without a return: open-ended until a verified return.
    /// The end date itself is free (same-day handover).
    /// </summary>
    private static (DateTime Start, DateTime End, bool Open) CommitmentWindow(
        DateTime? startUtc, DateTime? endUtc, DateTime windowStart, DateTime windowEnd, DateTime assessedAtUtc)
    {
        var start = startUtc is DateTime s ? LocalMidnightUtc(BusinessDate(s)) : windowStart;
        var open = endUtc is null;
        var end = windowEnd;
        if (endUtc is DateTime e)
        {
            end = LocalMidnightUtc(BusinessDate(e));
            if (end < assessedAtUtc)
            {
                open = true;   // should have ended already, but no return is recorded
                end = windowEnd;
            }
        }
        if (open && end < windowEnd) end = windowEnd;
        if (end <= start) end = start.AddDays(1);
        return (start, end, open);
    }

    private static void AddEarlierRevisionHint(BuildContext ctx, QuotationLineSnapshot line, int n, List<string> reqEvidence)
    {
        var earlier = ctx.Facts.EarlierRevision;
        var match = earlier?.Lines.FirstOrDefault(l => l.SortOrder == line.SortOrder && !l.IsChargeLine && l.EquipmentId is not null);
        if (earlier is null || match?.EquipmentId is not Guid hintId) return;

        var unit = ctx.Unit(hintId);
        var name = unit is null ? "a unit" : $"unit {unit.EquipmentCode}";
        var hintEv = $"e-hint-{n}";
        ctx.Add(hintEv, "derived",
            $"Hint only: revision {earlier.RevisionNumber} named {name} on this line. It is not used. Select it on the quotation if it still applies.");
        reqEvidence.Add(hintEv);
    }

    private static string OrderName(BuildContext ctx, OrderCommitmentSnapshot c)
        => ctx.Access.CanViewRentalOrders ? $"rental order {c.OrderNumber}" : "another rental order";

    private static string? OrderHref(BuildContext ctx, OrderCommitmentSnapshot c)
        => ctx.Access.CanViewRentalOrders ? $"/rental-orders/{c.OrderId}" : null;

    private static string Period(DateTime start, DateTime end, bool open)
        => open
            ? $"from {Day(BusinessDate(start))}, open-ended until a verified return"
            : $"{Day(BusinessDate(start))} to {Day(BusinessDate(end).AddDays(-1))} (free from {Day(BusinessDate(end))})";

    private static int? WholeUnits(decimal quantity)
        => quantity >= 1 && quantity <= 1000 && quantity == decimal.Truncate(quantity) ? (int)quantity : null;

    private static IntervalDto Iv(DateTime start, DateTime end)
        => new() { StartUtc = IntelligenceJson.Utc(start), EndUtcExclusive = IntelligenceJson.Utc(end) };

    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;
    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
    private static string Day(DateOnly d) => d.ToString("d MMM yyyy", Inv);
    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    /// <summary>State shared while building one assessment.</summary>
    private sealed class BuildContext
    {
        private readonly Dictionary<Guid, EquipmentSnapshot> _units;
        private readonly Dictionary<Guid, string> _supplyKeys = new();
        private readonly Dictionary<string, string> _commitmentKeys = new(StringComparer.Ordinal);
        private readonly Dictionary<string, PublicEvidenceDto> _evidence = new(StringComparer.Ordinal);
        private readonly List<PublicEvidenceDto> _ordered = new();

        public BuildContext(PreviewFacts facts, PreviewAccess access, string observedAt, DateTime assessedAtUtc)
        {
            Facts = facts;
            Access = access;
            ObservedAt = observedAt;
            AssessedAtUtc = assessedAtUtc;
            _units = facts.Units.GroupBy(u => u.Id).ToDictionary(g => g.Key, g => g.First());
        }

        public PreviewFacts Facts { get; }
        public PreviewAccess Access { get; }
        public string ObservedAt { get; }
        public DateTime AssessedAtUtc { get; }
        public DateTime? WindowStart { get; set; }
        public DateTime? WindowEnd { get; set; }
        public bool HasWindow => WindowStart is not null && WindowEnd is not null;
        public bool FleetTruncated { get; set; }
        public IReadOnlyList<PublicEvidenceDto> Evidence => _ordered;

        public EquipmentSnapshot? Unit(Guid id) => _units.TryGetValue(id, out var u) ? u : null;

        /// <summary>One opaque key per physical unit, shared by every requirement (one unit = one capacity).</summary>
        public string SupplyKey(Guid unitId)
        {
            if (!_supplyKeys.TryGetValue(unitId, out var key))
            {
                key = $"unit-{_supplyKeys.Count + 1}";
                _supplyKeys[unitId] = key;
            }
            return key;
        }

        public string CommitmentEvidenceId(string kind, Guid sourceId)
        {
            var lookup = $"{kind}:{sourceId}";
            if (!_commitmentKeys.TryGetValue(lookup, out var id))
            {
                id = $"e-{kind}-{_commitmentKeys.Count + 1}";
                _commitmentKeys[lookup] = id;
            }
            return id;
        }

        /// <summary>Adds an evidence item once (the first label wins).</summary>
        public void Add(string id, string kind, string label, string? href = null, IntervalDto? effectiveWindow = null)
        {
            if (_evidence.ContainsKey(id)) return;
            var item = new PublicEvidenceDto
            {
                EvidenceId = id,
                Kind = kind,
                ObservedAt = kind is "observed" or "derived" ? ObservedAt : null,
                Label = label,
                Href = href,
                EffectiveWindow = effectiveWindow
            };
            _evidence[id] = item;
            _ordered.Add(item);
        }
    }
}
