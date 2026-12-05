using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Domain.Enums;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P02 EL-W02-04 part 2: cost components (CVQ P02-D1..D6 fallbacks) and the validator's known-cost checks.
/// No database, no evaluator. Period 10-19 Jan 2027 (10 UAE days).
/// </summary>
public sealed class CostTests
{
    private static readonly DateTime AssessedAt = new(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Category = Guid.Parse("20000000-0000-4000-8000-0000000000bb");
    private static readonly Guid Supplier = Guid.Parse("90000000-0000-4000-8000-0000000000bb");
    private static readonly DateTime Jan1 = new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Feb1 = new(2027, 2, 1, 0, 0, 0, DateTimeKind.Utc);
    private static int _n;

    private static EquipmentSnapshot Unit(string code, VehicleSourceType source = VehicleSourceType.Own)
        => new(Guid.NewGuid(), code, code, Category, source, EquipmentStatus.Available, true);

    private static SubRentalSnapshot Sr(SubRentalOrderStatus status, string plate = "P-1")
        => new(Guid.NewGuid(), $"TST-SR-{Interlocked.Increment(ref _n):D4}", Supplier, status, Jan1, Feb1, null, null,
            null, null, null, Category, plate, true, 1);

    private static BuiltAssessment Build(IReadOnlyList<EquipmentSnapshot> units, IReadOnlyList<SubRentalSnapshot> subs,
        CostFacts? costs)
    {
        var q = new QuotationSnapshot(Guid.NewGuid(), "QT-T", 0, QuotationStatus.Approved, QuotationType.Rental, null, Guid.NewGuid(),
            new[] { new QuotationLineSnapshot(Guid.NewGuid(), 1, units[0].Id, 2, null, "crane") });
        var facts = new PreviewFacts(q, null, units, new List<OrderCommitmentSnapshot>(), new List<MobilizationSnapshot>())
        {
            Supply = SupplySourceProjector.Project(units, subs, []),
            Costs = costs
        };
        return OwnedFleetProjectionBuilder.Build(facts, new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 20), AssessedAt,
            Guid.NewGuid(), new PreviewAccess(true, true, true));
    }

    private static CostFacts Rates(string? currency, params (SubRentalSnapshot Sr, RateBasis Basis, decimal Rate)[] r)
        => new(r.ToDictionary(x => x.Sr.Id, x => new SubRentalRateSnapshot(x.Sr.Id, x.Basis, x.Rate, 5m)), currency);

    private static List<(string Key, string Obligation, string State, string? Amount)> Components(BuiltAssessment b, string planType)
        => b.Input.CandidatePlans.Single(p => p.PlanType == planType).CostComponents.Select(c =>
            (c.GetProperty("costKey").GetString()!, c.GetProperty("obligationKey").GetString()!, c.GetProperty("state").GetString()!,
             c.GetProperty("amount").ValueKind == JsonValueKind.Null ? null : c.GetProperty("amount").GetProperty("amount").GetString()))
            .ToList();

    [Fact]
    public void Without_cost_permission_no_component_is_sent_and_commercial_is_not_applicable()
    {
        var a = Unit("A");
        var sr = Sr(SubRentalOrderStatus.Confirmed);
        var b = Build(new[] { a }, new[] { sr }, costs: null);
        Assert.All(b.Input.CandidatePlans, p => Assert.Empty(p.CostComponents));
        Assert.Equal("not_applicable", b.Input.Projections.Single(p => p.Code == "commercial").State);
        Assert.DoesNotContain(b.Evidence, e => e.EvidenceId.StartsWith("e-cost", StringComparison.Ordinal));
    }

    [Fact]
    public void EL_T10_supplier_daily_rate_is_verified_transport_and_owned_are_missing_investor_assumed()
    {
        var a = Unit("A");
        var inv = Unit("INV", VehicleSourceType.Investor);
        var sr = Sr(SubRentalOrderStatus.Confirmed);
        var b = Build(new[] { a, inv }, new[] { sr }, Rates("AED", (sr, RateBasis.Daily, 1500m)));

        Assert.Equal(new[]
        {
            ("transport", "transport", "missing", (string?)null),
            ("owned-cost", "owned-units", "missing", null)
        }, Components(b, "owned"));

        // Hand calculation: 1,500 per day x 1 unit x 10 days (10-19 Jan) = 15,000.00, excluding tax.
        Assert.Equal(new[]
        {
            ("transport", "transport", "missing", (string?)null),
            ("owned-cost", "owned-units", "missing", null),
            ("unit-2-payable", "unit-2", "assumed", null),
            ("supplier-1-p1c-rate", "supplier-1-p1c", "verified", "15000.00")
        }, Components(b, "mixed"));
        Assert.Contains("= AED 15000.00, excluding tax (5% recorded)", b.Evidence.Single(e => e.EvidenceId == "e-cost-supplier-1-p1c").Label);
        Assert.Equal("complete", b.Input.Projections.Single(p => p.Code == "commercial").State);
        Assert.Null(b.Input.Policy.EconomicPolicyVersion);            // never a ranking (P02-D5)
    }

    [Fact]
    public void Draft_capacity_never_gets_a_cost()
    {
        var a = Unit("A");
        var sr = Sr(SubRentalOrderStatus.Draft);
        var b = Build(new[] { a }, new[] { sr }, Rates("AED", (sr, RateBasis.Daily, 1500m)));
        Assert.DoesNotContain(Components(b, "mixed"), c => c.Key.StartsWith("supplier", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(RateBasis.Monthly)]
    [InlineData(RateBasis.Weekly)]
    [InlineData(RateBasis.Custom)]
    public void Non_daily_rate_is_assumed_without_an_amount(RateBasis basis)
    {
        var a = Unit("A");
        var sr = Sr(SubRentalOrderStatus.Confirmed);
        var b = Build(new[] { a }, new[] { sr }, Rates("AED", (sr, basis, 30000m)));
        Assert.Contains(("supplier-1-p1c-rate", "supplier-1-p1c", "assumed", (string?)null), Components(b, "mixed"));
    }

    [Fact]
    public void Two_committed_records_with_different_rates_give_no_amount()
    {
        var a = Unit("A");
        var s1 = Sr(SubRentalOrderStatus.Confirmed);
        var s2 = Sr(SubRentalOrderStatus.Mobilized);   // same plate = same vehicle, different recorded rate
        var b = Build(new[] { a }, new[] { s1, s2 }, Rates("AED", (s1, RateBasis.Daily, 1500m), (s2, RateBasis.Daily, 1400m)));
        Assert.Contains(("supplier-1-p1c-rate", "supplier-1-p1c", "assumed", (string?)null), Components(b, "mixed"));
    }

    [Fact]
    public void Invalid_company_currency_gives_no_amount_and_missing_currency_uses_AED()
    {
        var a = Unit("A");
        var sr = Sr(SubRentalOrderStatus.Confirmed);
        Assert.Contains(("supplier-1-p1c-rate", "supplier-1-p1c", "assumed", (string?)null),
            Components(Build(new[] { a }, new[] { sr }, Rates("dirham", (sr, RateBasis.Daily, 1500m))), "mixed"));

        var none = Build(new[] { a }, new[] { sr }, Rates(null, (sr, RateBasis.Daily, 1500m)));
        var c = none.Input.CandidatePlans.Single(p => p.PlanType == "mixed").CostComponents.Last();
        Assert.Equal("AED", c.GetProperty("amount").GetProperty("currency").GetString());
        Assert.Contains("ERP default", none.Evidence.Single(e => e.EvidenceId == "e-cost-supplier-1-p1c").Label);
    }

    // ── Validator (EL-T04 / EL-T15 for economics) ──

    private static EvaluationResult Answer(BuiltAssessment b, string state, params (string PlanKey, string Amount)[] known)
        => new()
        {
            Kind = "evaluation_result", SchemaVersion = b.Input.SchemaVersion, CorrelationId = b.Input.CorrelationId,
            AssessmentKey = b.Input.AssessmentKey, RuleVersion = b.Input.Policy.RuleVersion, AssessmentState = "assessed",
            Plans = b.Input.CandidatePlans.Select(p => new InternalPlanDto
            {
                PlanKey = p.PlanKey, PlanType = p.PlanType, State = "insufficient_evidence", Coverage = new(), Reasons = new()
            }).ToList(),
            Economics = new InternalEconomicsDto
            {
                State = state,
                KnownCosts = known.Select(k => JsonSerializer.SerializeToElement(new
                {
                    planKey = k.PlanKey,
                    knownCost = new { amount = k.Amount, currency = "AED", taxBasis = "exclusive" },
                    evidenceIds = new[] { "e-cost-supplier-1-p1c" }
                })).ToList(),
                Limitations = new()
            },
            Limitations = new(),
            NextAction = null
        };

    private static BuiltAssessment Priced()
    {
        var a = Unit("A");
        var sr = Sr(SubRentalOrderStatus.Confirmed);
        return Build(new[] { a }, new[] { sr }, Rates("AED", (sr, RateBasis.Daily, 1500m)));
    }

    private static IReadOnlyList<string> Economics(IReadOnlyList<string> all) => all.Where(e => e.StartsWith("economics", StringComparison.Ordinal)).ToList();

    [Fact]
    public void Validator_accepts_the_verified_supplier_amount_and_no_amount_when_the_supplier_is_unused()
    {
        var b = Priced();
        Assert.Empty(Economics(EvaluationResultValidator.Validate(b.Input, Answer(b, "insufficient_evidence", ("plan-mixed", "15000.00")))));
        Assert.Empty(Economics(EvaluationResultValidator.Validate(b.Input, Answer(b, "insufficient_evidence"))));
    }

    [Fact]
    public void Validator_rejects_an_invented_amount_a_cost_for_a_plan_without_verified_amounts_and_comparable_without_policy()
    {
        var b = Priced();
        Assert.NotEmpty(Economics(EvaluationResultValidator.Validate(b.Input, Answer(b, "insufficient_evidence", ("plan-mixed", "14000.00")))));
        Assert.NotEmpty(Economics(EvaluationResultValidator.Validate(b.Input, Answer(b, "insufficient_evidence", ("plan-owned", "0.00")))));
        Assert.NotEmpty(Economics(EvaluationResultValidator.Validate(b.Input, Answer(b, "comparable", ("plan-mixed", "15000.00")))));
        Assert.NotEmpty(Economics(EvaluationResultValidator.Validate(b.Input, Answer(b, "insufficient_evidence", ("plan-invented", "1.00")))));
    }
}
