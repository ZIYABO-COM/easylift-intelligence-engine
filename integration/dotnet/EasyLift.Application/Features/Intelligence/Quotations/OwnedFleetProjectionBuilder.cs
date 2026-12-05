using System.Text.Json;
using System.Globalization;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Domain.Enums;

namespace EasyLift.Application.Features.Intelligence.Quotations;

/// <summary>What the signed-in reviewer may see (decides links and how much detail a label shows).</summary>
public sealed record PreviewAccess(bool CanViewQuotations, bool CanViewRentalOrders, bool CanViewEquipment)
{
    /// <summary>
    /// P02 (EL-W02-03): may supplier sub-rental capacity be used (Purchase.SubRentalOrders.View)? When false, sub-rentals
    /// are not even read, so nothing about them can reach the evaluator or the answer. Default false (deny).
    /// </summary>
    public bool CanUseSupplierSupply { get; init; }

    /// <summary>P02: may investor-owned units be used (Purchase.Investors.View)? When false they are left out before the
    /// evaluator input is built. Default false (deny).</summary>
    public bool CanUseInvestorSupply { get; init; }

    /// <summary>P02 (EL-W02-04): may customer exposure be read and shown? Default false. The controller sets it only when
    /// the field-scope approval switch is on AND the caller has Finance.CustomerStatement.View (CVQ P02-F5).</summary>
    public bool CanViewExposure { get; init; }

    /// <summary>P02 (EL-W02-04): may supply costs (supplier rates, known-cost subtotals) be read and shown? Default false.
    /// The controller sets it only when the approval switch is on AND the caller has Finance.VendorBills.View (P02-F4).</summary>
    public bool CanViewCosts { get; init; }
}

/// <summary>Everything read from EasyLift for one preview (read-only snapshots).</summary>
public sealed record PreviewFacts(
    QuotationSnapshot Quotation,
    QuotationSnapshot? EarlierRevision,
    IReadOnlyList<EquipmentSnapshot> Units,
    IReadOnlyList<OrderCommitmentSnapshot> Commitments,
    IReadOnlyList<MobilizationSnapshot> Mobilizations)
{
    /// <summary>
    /// P02 (EL-W02-03): investor / supplier / unsupported sources after de-duplication (SupplySourceProjector).
    /// Null = not read (P01 behaviour: owned plan only).
    /// </summary>
    public SupplySources? Supply { get; init; }

    /// <summary>P02 (EL-W02-04): the customer's receivables. Null = not read (caller may not see exposure).</summary>
    public CustomerReceivables? Receivables { get; init; }

    /// <summary>P02 (EL-W02-04): cost facts. Null = not read (caller may not see costs) -> no cost components at all.</summary>
    public CostFacts? Costs { get; init; }
}

/// <summary>P02 (EL-W02-04): supplier rates of the committed sub-rentals, and the company currency (null = none recorded).</summary>
public sealed record CostFacts(IReadOnlyDictionary<Guid, SubRentalRateSnapshot> SubRentalRates, string? CompanyCurrency);

/// <summary>The evaluator input plus what .NET keeps to build the public answer.</summary>
public sealed class BuiltAssessment
{
    public required EvaluationInput Input { get; init; }
    public required PublicWindowDto? Window { get; init; }
    public required List<PublicRequirementDto> Requirements { get; init; }
    public required IReadOnlyList<PublicEvidenceDto> Evidence { get; init; }

    /// <summary>P02: limitations that .NET itself knows (for example an unsupported supply class). Never from the evaluator.</summary>
    public List<ReasonDto> NetLimitations { get; init; } = new();

    /// <summary>P02 (EL-W02-04): customer exposure computed by .NET (never by the evaluator). Null = not shown.</summary>
    public CustomerExposureDto? Exposure { get; init; }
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
/// P02 (EL-W02-03), only when supply facts were read:
/// - A second plan "mixed" = the owned claims + investor-owned units (same checks as owned, identity never shown)
///   + supplier capacity from linked sub-rentals (already de-duplicated, EL-T08). It is sent only when such supply
///   exists for a requirement. The owned plan stays exactly as in P01.
/// - Supplier capacity: same category as the selected unit (fit pending); a confirmed sub-rental is a pending
///   supplier gate (conditional), a draft-only sub-rental is unknown (never counted). Its window is the sub-rental
///   start day up to its end day, the end day NOT included (shorter reading, CVQ P02-A6). Supplier, plate and
///   sub-rental numbers are not shown.
/// - Sponsor / C/O Sponsor / Muroor units are never counted; .NET adds the limitation unsupported_supply_class.
/// </summary>
public static class OwnedFleetProjectionBuilder
{
    public const string BusinessTimeZone = "Asia/Dubai";
    public const int MaxCandidatesPerCategory = 100;
    public const string FleetPartialEvidenceId = "e-fleet-partial";
    public const string PlanKey = "plan-owned";
    public const string MixedPlanKey = "plan-mixed";
    public const string InvestorPlanKey = "plan-investor";
    public const string SupplierPlanKey = "plan-supplier";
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
        var otherClaims = new List<CoverageClaimDto>();     // P02: investor and supplier claims (mixed plan only)
        var netLimitations = new List<ReasonDto>();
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

                // P02: driver / CICPA requested on the line -> open prerequisite (pending) for every unit of this line.
                var needs = LineNeeds.None;
                if (line.WithDriver == true || line.WithCicpa == true)
                {
                    string? dEv = null, sEv = null;
                    if (line.WithDriver == true)
                    {
                        dEv = $"e-driver-{n}";
                        ctx.Add(dEv, "missing", $"Line {line.SortOrder} asks for a driver / operator. Driver readiness is not checked in this preview; Operations must confirm it.");
                    }
                    if (line.WithCicpa == true)
                    {
                        sEv = $"e-site-{n}";
                        ctx.Add(sEv, "missing", $"Line {line.SortOrder} asks for CICPA site access. Site clearance is not checked in this preview; Operations must confirm it.");
                    }
                    needs = new LineNeeds(dEv, sEv);
                }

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
                    var claim = BuildClaim(ctx, unit, isNamed, key, lineEv, reqEvidence, "owned", needs);
                    if (claim is not null) claims.Add(claim);
                }

                if (facts.Supply is not null)
                    AddOtherSupplyClaims(ctx, facts.Supply, named, key, lineEv, reqEvidence, needs, otherClaims);
            }
        }

        // P02: Sponsor / C/O Sponsor / Muroor units of the requested categories are shown, never counted.
        if (facts.Supply is not null)
        {
            var requestedCategories = equipmentLines
                .Select(l => l.EquipmentId is Guid id ? ctx.Unit(id)?.CategoryId : null)
                .Where(c => c is not null).ToHashSet();
            var unsupported = facts.Supply.UnsupportedUnits.Where(u => requestedCategories.Contains(u.CategoryId)).ToList();
            if (unsupported.Count > 0)
            {
                var ids = new List<string>();
                var n2 = 0;
                foreach (var u in unsupported)
                {
                    var id = $"e-unsupported-{++n2}";
                    // Step 3 review §4B (EL-T14): the unit code only for callers who may view equipment details.
                    ctx.Add(id, "observed",
                        access.CanViewEquipment
                            ? $"Unit {u.EquipmentCode} ({SourceName(u.SourceType)} source) is in a requested category. This kind of supply is not assessed yet and is not counted."
                            : $"A unit with a {SourceName(u.SourceType)} source is in a requested category. This kind of supply is not assessed yet and is not counted.",
                        access.CanViewEquipment ? $"/equipment/{u.Id}" : null);
                    ids.Add(id);
                }
                netLimitations.Add(new ReasonDto { Code = "unsupported_supply_class", EvidenceIds = ids });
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
            CandidatePlans = Plans(ctx, facts.Costs, claims, otherClaims),
            Projections = new List<ProjectionDto>
            {
                new() { Code = "requirements", State = "complete", ObservedAt = observedAt, EvidenceIds = new() { "e-quote" } },
                new() { Code = "fleet", State = ctx.FleetTruncated ? "partial" : "complete", ObservedAt = observedAt,
                        EvidenceIds = ctx.FleetTruncated ? new() { FleetPartialEvidenceId } : new() },
                new() { Code = "driver_site", State = "not_applicable", ObservedAt = null, EvidenceIds = new() },
                facts.Supply is null
                    ? new() { Code = "supplier", State = "not_applicable", ObservedAt = null, EvidenceIds = new() }
                    : new() { Code = "supplier", State = "complete", ObservedAt = observedAt, EvidenceIds = new() },
                facts.Costs is null
                    ? new() { Code = "commercial", State = "not_applicable", ObservedAt = null, EvidenceIds = new() }
                    : new() { Code = "commercial", State = "complete", ObservedAt = observedAt, EvidenceIds = new() }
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
            Evidence = ctx.Evidence,
            NetLimitations = netLimitations,
            Exposure = facts.Receivables is null ? null : BuildExposure(ctx, facts.Receivables, assessedAtUtc)
        };
    }

    public const string ExposureEvidenceId = "e-exposure";
    private static readonly System.Text.RegularExpressions.Regex CurrencyCode = new("^[A-Z]{3}$");

    /// <summary>
    /// P02 EL-W02-04: customer exposure as facts (CVQ P02-E1..E4). Invoice GrandTotal includes tax, so the tax basis is
    /// "inclusive". Currency: the company currency setting (P02-D1); none recorded -> AED, the ERP default, said in the
    /// evidence; an invalid code -> no exposure (never guessed). Unallocated receipts and unapplied credit notes are
    /// shown separately, never deducted. No credit advice.
    /// </summary>
    private static CustomerExposureDto? BuildExposure(BuildContext ctx, CustomerReceivables r, DateTime asOfUtc)
    {
        var setting = r.CompanyCurrency?.Trim().ToUpperInvariant();
        string currency;
        var currencyNote = string.Empty;
        if (string.IsNullOrEmpty(setting)) { currency = "AED"; currencyNote = " No company currency is recorded; AED (the ERP default) is used."; }
        else if (CurrencyCode.IsMatch(setting)) currency = setting;
        else
        {
            ctx.Add(ExposureEvidenceId, "missing", "Customer exposure is not shown: the company currency setting is not a valid currency code.");
            return null;
        }

        var f = ExposureCalculator.Compute(r, asOfUtc);
        var parts = new List<string>
        {
            $"{f.InvoicesWithBalance} confirmed invoice(s) with a balance, {f.OverdueInvoices} of them past their due date"
        };
        if (f.InvoicesWithoutDueDate > 0) parts.Add($"{f.InvoicesWithoutDueDate} without a due date (not counted as overdue)");
        ctx.Add(ExposureEvidenceId, "observed",
            $"Customer receivables as of {Day(BusinessDate(asOfUtc))} (same rule as the Customer Statement): {string.Join("; ", parts)}. " +
            $"Not deducted, shown separately: unallocated receipts {currency} {Amount(f.UnallocatedReceipts)}; " +
            $"confirmed credit notes not yet applied {currency} {Amount(f.UnappliedConfirmedCredits)}. " +
            $"Amounts include tax. Facts only — no credit advice.{currencyNote}");

        return new CustomerExposureDto
        {
            AsOfUtc = IntelligenceJson.Utc(asOfUtc),
            CurrentOutstanding = Money(f.CurrentOutstanding, currency),
            OverdueOutstanding = Money(f.OverdueOutstanding, currency),
            EvidenceIds = new() { ExposureEvidenceId }
        };
    }

    private static MoneyDto Money(decimal amount, string currency)
        => new() { Amount = Amount(amount), Currency = currency, TaxBasis = "inclusive" };

    /// <summary>Contract money format: plain decimal, 2 places, invariant (for example 6000.00).</summary>
    public static string Amount(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero).ToString("0.00", Inv);

    private static List<CandidatePlanDto> Plans(BuildContext ctx, CostFacts? costs, List<CoverageClaimDto> owned, List<CoverageClaimDto> other)
    {
        // Step 3 review §4A: every SUPPORTED alternative is its own plan, so the options can be told apart:
        // owned only (P01, unchanged), investor-owned only, supplier only, and the combination (mixed). A source plan is
        // sent only when that source has a claim inside the period; nothing is invented.
        var plans = new List<CandidatePlanDto>
        {
            new() { PlanKey = PlanKey, PlanType = "owned", CoverageClaims = owned, CostComponents = new() }
        };
        var investor = other.Where(c => c.SupplyType == "investor_owned").ToList();
        var supplier = other.Where(c => c.SupplyType == "supplier_sub_rental").ToList();
        if (investor.Count > 0)
            plans.Add(new CandidatePlanDto { PlanKey = InvestorPlanKey, PlanType = "investor_owned", CoverageClaims = investor, CostComponents = new() });
        if (supplier.Count > 0)
            plans.Add(new CandidatePlanDto { PlanKey = SupplierPlanKey, PlanType = "supplier_sub_rental", CoverageClaims = supplier, CostComponents = new() });
        if (other.Count > 0)
            plans.Add(new CandidatePlanDto
            {
                PlanKey = MixedPlanKey, PlanType = "mixed",
                CoverageClaims = owned.Concat(other).ToList(), CostComponents = new()
            });
        if (costs is not null && ctx.HasWindow)
            foreach (var plan in plans) plan.CostComponents.AddRange(CostComponents(ctx, costs, plan));
        return plans;
    }

    /// <summary>
    /// P02 EL-W02-04 — cost components of one plan (CVQ fallbacks P02-D1..D6; only for callers allowed to see costs):
    /// - transport: always MISSING (no structured source, D3);
    /// - owned units: MISSING (no approved internal cost, D4);
    /// - investor-owned unit: ASSUMED without an amount (owner payable is monthly; period conversion not approved, D6);
    /// - supplier, committed slice only: VERIFIED = recorded daily rate x units x UAE days of the slice in the period,
    ///   tax-exclusive (D2); weekly / monthly / custom rate, or different rates on the records -> ASSUMED without amount.
    ///   The obligation is the slice's supply key, so the evaluator counts it only if the plan USES that supply.
    ///   Candidate (draft) units never get a cost. Currency: company setting; none -> AED (ERP default); invalid -> ASSUMED.
    /// No ranking: the economic policy version stays null (D5).
    /// </summary>
    private static List<JsonElement> CostComponents(BuildContext ctx, CostFacts costs, CandidatePlanDto plan)
    {
        var list = new List<JsonElement>();
        var window = Iv(ctx.WindowStart!.Value, ctx.WindowEnd!.Value);

        ctx.Add("e-cost-transport", "missing", "Transport / mobilisation cost: no structured source in EasyLift, so it is missing for every plan.");
        list.Add(Cost("transport", "transport", "missing", window, null, "e-cost-transport"));

        if (plan.CoverageClaims.Any(c => c.SupplyType == "owned"))
        {
            ctx.Add("e-cost-owned", "missing", "Owned-unit cost: no approved internal cost (depreciation, maintenance), so it is missing.");
            list.Add(Cost("owned-cost", "owned-units", "missing", window, null, "e-cost-owned"));
        }

        foreach (var key in plan.CoverageClaims.Where(c => c.SupplyType == "investor_owned").Select(c => c.SupplyKey).Distinct().OrderBy(k => k, StringComparer.Ordinal))
        {
            ctx.Add("e-cost-investor", "derived",
                "Investor-owned unit: the owner payable is a monthly amount; converting it to this period is not approved, so its cost is not added.");
            list.Add(Cost($"{key}-payable", key, "assumed", window, null, "e-cost-investor"));
        }

        var setting = costs.CompanyCurrency?.Trim().ToUpperInvariant();
        var currency = string.IsNullOrEmpty(setting) ? "AED" : setting;
        var currencyOk = CurrencyCode.IsMatch(currency);

        foreach (var claim in plan.CoverageClaims.Where(c => c.SupplyType == "supplier_sub_rental")
                     .GroupBy(c => c.SupplyKey).Select(g => g.First()).OrderBy(c => c.SupplyKey, StringComparer.Ordinal))
        {
            if (!ctx.SupplierSlices.TryGetValue(claim.SupplyKey, out var info) || !info.Committed) continue;   // candidates: no cost
            var evId = $"e-cost-{claim.SupplyKey}";
            var rates = info.Slice.CommittedSubRentalIds
                .Select(id => costs.SubRentalRates.TryGetValue(id, out var r) ? r : null).ToList();
            var distinct = rates.Where(r => r is not null).Select(r => (r!.RateBasis, r.UnitRate, r.TaxPercent)).Distinct().ToList();
            var days = (int)Math.Round((info.End - info.Start).TotalDays);
            var period = $"{Day(BusinessDate(info.Start))} to {Day(BusinessDate(info.End).AddDays(-1))}";

            if (rates.Any(r => r is null) || distinct.Count != 1 || !currencyOk)
            {
                ctx.Add(evId, "derived", $"Supplier rate for {period}: the records do not give one clear rate, so the cost is not added.");
                list.Add(Cost($"{claim.SupplyKey}-rate", claim.SupplyKey, "assumed", claim.CandidateWindow, null, evId));
                continue;
            }
            var (basis, rate, tax) = distinct[0];
            if (basis != RateBasis.Daily)
            {
                ctx.Add(evId, "derived",
                    $"Supplier rate for {period}: {currency} {Amount(rate)} per {basis.ToString().ToLowerInvariant()} period. Converting it to days is not approved, so the cost is not added.");
                list.Add(Cost($"{claim.SupplyKey}-rate", claim.SupplyKey, "assumed", claim.CandidateWindow, null, evId));
                continue;
            }
            var total = rate * info.Units * days;
            var note = string.IsNullOrEmpty(setting) ? " No company currency is recorded; AED (the ERP default) is used." : string.Empty;
            ctx.Add(evId, "observed",
                $"Derived supplier amount if this supply is used, {period}: {currency} {Amount(rate)} per day x {info.Units} unit(s) x {days} day(s) = {currency} {Amount(total)}, excluding tax ({tax.ToString("0.##", Inv)}% recorded). " +
                $"Derived from the recorded rate and booked days; not a confirmed payable, contractual total or profitability (CVQ P02-D7).{note}");
            list.Add(Cost($"{claim.SupplyKey}-rate", claim.SupplyKey, "verified", claim.CandidateWindow,
                new MoneyDto { Amount = Amount(total), Currency = currency, TaxBasis = "exclusive" }, evId));
        }
        return list;
    }

    private static JsonElement Cost(string costKey, string obligationKey, string state, IntervalDto? window, MoneyDto? amount, string evidenceId)
        => JsonSerializer.SerializeToElement(new
        {
            costKey,
            obligationKey,
            state,
            serviceWindow = window,
            amount,
            evidenceIds = new[] { evidenceId }
        }, IntelligenceJson.Options);

    /// <summary>P02: investor-owned units of the same category, and de-duplicated supplier capacity.</summary>
    private static void AddOtherSupplyClaims(
        BuildContext ctx, SupplySources supply, EquipmentSnapshot named, string key, string lineEv,
        List<string> reqEvidence, LineNeeds needs, List<CoverageClaimDto> into)
    {
        // Investor-owned: the selected unit (if investor) first, then same-category investor units by code.
        var investors = new List<(EquipmentSnapshot Unit, bool Named)>();
        if (named.IsInvestor && supply.InvestorUnits.Any(u => u.Id == named.Id)) investors.Add((named, true));
        if (named.CategoryId is Guid cat)
        {
            var same = supply.InvestorUnits
                .Where(u => u.Id != named.Id && u.CategoryId == cat)
                .OrderBy(u => u.EquipmentCode, StringComparer.Ordinal).ThenBy(u => u.Id).ToList();
            if (same.Count > MaxCandidatesPerCategory && !ctx.FleetTruncated)
            {
                ctx.FleetTruncated = true;
                ctx.Add(FleetPartialEvidenceId, "missing",
                    $"More than {MaxCandidatesPerCategory} units of one kind in this category; only the first {MaxCandidatesPerCategory} (by unit code) were checked. Units not checked could change the result.");
            }
            investors.AddRange(same.Take(MaxCandidatesPerCategory).Select(u => (u, false)));
        }
        foreach (var (unit, isNamed) in investors)
        {
            var claim = BuildClaim(ctx, unit, isNamed, key, lineEv, reqEvidence, "investor_owned", needs);
            if (claim is not null) into.Add(claim);
        }

        // Supplier capacity of the same category: one claim per time slice and tier (committed / candidate).
        if (named.CategoryId is not Guid category) return;
        foreach (var cap in supply.SupplierCapacities.Where(c => c.CategoryId == category))
            into.AddRange(BuildSupplierClaims(ctx, cap, key, needs));
    }

    /// <summary>
    /// Supplier capacity as claims (Step 2 review §3). Every time slice of the capacity becomes its own supply key with
    /// its own window, so capacity is only offered where its source records cover the WHOLE slice, and two slices never
    /// overlap (no unit counted twice in a segment). Committed units: supplier gate pending (conditional at best).
    /// Candidate units (draft / partially returned): supplier gate unknown, never counted as coverage.
    /// The slice end day is not included (shorter reading, CVQ P02-A6).
    /// </summary>
    private static List<CoverageClaimDto> BuildSupplierClaims(BuildContext ctx, SupplierCapacity cap, string requirementKey, LineNeeds needs)
    {
        var ws = ctx.WindowStart!.Value;
        var we = ctx.WindowEnd!.Value;
        var capEv = "e-" + cap.Key;
        var fitEv = $"e-{cap.Key}-fit";

        var parts = new List<string>();
        var claims = new List<CoverageClaimDto>();
        var n = 0;
        foreach (var slice in cap.Slices)
        {
            n++;
            var start = LocalMidnightUtc(BusinessDate(slice.StartUtc));
            var end = slice.EndUtc is DateTime e ? LocalMidnightUtc(BusinessDate(e)) : we;
            var days = slice.EndUtc is DateTime e2
                ? (BusinessDate(e2) > BusinessDate(slice.StartUtc)
                    ? $"{Day(BusinessDate(slice.StartUtc))} to {Day(BusinessDate(e2).AddDays(-1))}"
                    : $"{Day(BusinessDate(slice.StartUtc))} (less than a day)")
                : $"from {Day(BusinessDate(slice.StartUtc))}, no end date recorded";
            var what = new List<string>();
            if (slice.CommittedUnits > 0) what.Add($"{slice.CommittedUnits} unit(s) from a confirmed sub-rental (still to be confirmed by Procurement)");
            if (slice.CandidateUnits > 0) what.Add($"{slice.CandidateUnits} more unit(s) only on a draft or partly returned sub-rental (not counted)");
            if (slice.QuantityUnresolved) what.Add("a quantity that is not a whole number of units (not counted)");
            parts.Add($"{days}: {string.Join("; ", what)}");

            var cs = Max(start, ws);
            var ce = Min(end, we);
            if (cs >= ce) continue;   // outside the requested period (or shorter than a day): shown, not offered

            if (slice.CommittedUnits > 0)
            {
                ctx.SupplierSlices[$"{cap.Key}-p{n}c"] = (slice, true, slice.CommittedUnits, cs, ce);
                claims.Add(SupplierClaim(ctx, requirementKey, $"{cap.Key}-p{n}c", slice.CommittedUnits, cs, ce, "pending", capEv, fitEv, needs));
            }
            if (slice.CandidateUnits > 0)
                claims.Add(SupplierClaim(ctx, requirementKey, $"{cap.Key}-p{n}d", slice.CandidateUnits, cs, ce, "unknown", capEv, fitEv, needs));
        }

        var records = cap.SubRentalIds.Count == 1 ? "1 linked sub-rental record"
            : $"{cap.SubRentalIds.Count} linked sub-rental records; records active at the same time are counted once";
        var match = cap.MatchingSupplierEquipmentIds.Count > 0 ? "; the matching supplier vehicle record is not counted again" : "";
        ctx.Add(capEv, "observed",
            $"Supplier sub-rental capacity (supplier not shown) — {string.Join(" | ", parts)}. Based on {records}{match}. The sub-rental end day is not counted.");
        if (claims.Count > 0)
            ctx.Add(fitEv, "derived",
                "The supplier sub-rental is for the same equipment category as the selected unit. Operations must confirm it fits.");
        return claims;
    }

    private static CoverageClaimDto SupplierClaim(
        BuildContext ctx, string requirementKey, string supplyKey, int units, DateTime cs, DateTime ce,
        string supplierGate, string capEv, string fitEv, LineNeeds needs) => new()
    {
        RequirementKey = requirementKey,
        SupplyKey = supplyKey,
        SupplyType = "supplier_sub_rental",
        CapacityUnits = units,
        CandidateWindow = Iv(cs, ce),
        BlockedWindows = new(),
        Gates = new List<GateDto>
        {
            new() { Code = "equipment_fit", State = "pending", EvidenceIds = new() { fitEv } },
            new() { Code = "maintenance", State = "not_applicable", EvidenceIds = new() },
            needs.DriverGate(),
            needs.SiteGate(),
            new() { Code = "return_readiness", State = "not_applicable", EvidenceIds = new() },
            new() { Code = "supplier_commitment", State = supplierGate, EvidenceIds = new() { capEv } }
        },
        EvidenceIds = new() { capEv }
    };

    /// <summary>
    /// P02 EL-W02-03: what a quotation line asks for beyond the unit (fallback EL-D03: no driver or site data is read,
    /// so a requested driver or CICPA access is an open prerequisite = pending, never verified).
    /// Lines that do not ask (P01 fixtures: not set) keep the P01 gates (not_applicable).
    /// </summary>
    private sealed record LineNeeds(string? DriverEvidenceId, string? SiteEvidenceId)
    {
        public static readonly LineNeeds None = new(null, null);

        public GateDto DriverGate() => DriverEvidenceId is null
            ? new() { Code = "driver", State = "not_applicable", EvidenceIds = new() }
            : new() { Code = "driver", State = "pending", EvidenceIds = new() { DriverEvidenceId } };

        public GateDto SiteGate() => SiteEvidenceId is null
            ? new() { Code = "site", State = "not_applicable", EvidenceIds = new() }
            : new() { Code = "site", State = "pending", EvidenceIds = new() { SiteEvidenceId } };
    }

    private static string SourceName(VehicleSourceType t) => t switch
    {
        VehicleSourceType.Sponsor => "Sponsor",
        VehicleSourceType.COSponsor => "C/O Sponsor",
        VehicleSourceType.Muroor => "Muroor",
        _ => t.ToString()
    };

    private static CoverageClaimDto? BuildClaim(
        BuildContext ctx, EquipmentSnapshot unit, bool isNamed, string requirementKey, string lineEv, List<string> reqEvidence,
        string supplyType, LineNeeds needs)
    {
        var investor = supplyType == "investor_owned";
        if (investor ? !unit.IsInvestor : !unit.IsOwned)
        {
            if (isNamed && !investor)
            {
                var id = $"e-notowned-{requirementKey}";
                ctx.Add(id, "observed", $"Selected unit {unit.EquipmentCode} is not company-owned, so the owned plan does not count it.");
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
        ctx.Add(unitEv, "observed",
            investor
                ? $"Investor-owned unit {unit.EquipmentCode} (owner not shown): current status {unit.Status}."
                : $"Owned unit {unit.EquipmentCode}: current status {unit.Status}.",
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
            SupplyType = supplyType,
            CapacityUnits = 1,
            CandidateWindow = Iv(ws, we),
            BlockedWindows = blocked,
            Gates = new List<GateDto>
            {
                new() { Code = "equipment_fit", State = fitState, EvidenceIds = fitEvidence },
                new() { Code = "maintenance", State = maintenanceState, EvidenceIds = new() { unitEv } },
                needs.DriverGate(),
                needs.SiteGate(),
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

        /// <summary>P02 (EL-W02-04): supplier claim key -> its slice, tier, units and window (for the supplier cost).</summary>
        public Dictionary<string, (SupplierCapacitySlice Slice, bool Committed, int Units, DateTime Start, DateTime End)> SupplierSlices { get; }
            = new(StringComparer.Ordinal);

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
