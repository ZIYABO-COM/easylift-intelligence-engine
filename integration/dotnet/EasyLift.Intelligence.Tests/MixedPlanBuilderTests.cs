using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Domain.Enums;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P02 EL-W02-03: the mixed plan (owned + investor + supplier) in the evaluator input. No database, no evaluator.
/// Scenario window: 10 Jan 2027 to 19 Jan 2027 included (end 20 Jan exclusive), UAE days.
/// </summary>
public sealed class MixedPlanBuilderTests
{
    private static readonly DateTime AssessedAt = new(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Category = Guid.Parse("20000000-0000-4000-8000-0000000000aa");
    private static readonly Guid Supplier = Guid.Parse("90000000-0000-4000-8000-0000000000aa");
    private static readonly PreviewAccess FullAccess = new(true, true, true);
    private static readonly DateOnly Start = new(2027, 1, 10);
    private static readonly DateOnly End = new(2027, 1, 20);
    private static int _n;

    private static EquipmentSnapshot Unit(string code, VehicleSourceType source = VehicleSourceType.Own,
        EquipmentStatus status = EquipmentStatus.Available, Guid? category = null)
        => new(Guid.NewGuid(), code, code, category ?? Category, source, status, true);

    private static QuotationSnapshot Quote(Guid named, decimal qty = 2)
        => new(Guid.NewGuid(), "QT-T", 0, QuotationStatus.Approved, QuotationType.Rental, null, Guid.NewGuid(),
            new[] { new QuotationLineSnapshot(Guid.NewGuid(), 1, named, qty, null, "80T crane") });

    private static DateTime Utc(int m, int d) => new(2027, m, d, 0, 0, 0, DateTimeKind.Utc);

    private static SubRentalSnapshot Sr(SubRentalOrderStatus status, DateTime start, DateTime? end, decimal qty = 1, string? plate = "TST-PLT-9999")
        => new(Guid.NewGuid(), $"TST-SR-{Interlocked.Increment(ref _n):D4}", Supplier, status, start, end, null, null,
            null, null, null, Category, plate, true, qty);

    private static BuiltAssessment Build(QuotationSnapshot q, IReadOnlyList<EquipmentSnapshot> units,
        IReadOnlyList<SubRentalSnapshot>? subs = null, bool withSupply = true, IEnumerable<OrderCommitmentSnapshot>? orders = null)
    {
        var facts = new PreviewFacts(q, null, units, (orders ?? []).ToList(), new List<MobilizationSnapshot>())
        {
            Supply = withSupply ? SupplySourceProjector.Project(units, subs ?? [], []) : null
        };
        return OwnedFleetProjectionBuilder.Build(facts, Start, End, AssessedAt, Guid.Parse("11111111-1111-4111-8111-111111111111"), FullAccess);
    }

    private static CandidatePlanDto Plan(BuiltAssessment b, string type) => b.Input.CandidatePlans.Single(p => p.PlanType == type);
    private static string Gate(CoverageClaimDto c, string code) => c.Gates.Single(g => g.Code == code).State;
    private static string Json(object o) => System.Text.Json.JsonSerializer.Serialize(o, IntelligenceJson.Options);

    [Fact]
    public void Without_other_supply_only_the_owned_plan_is_sent_exactly_as_in_P01()
    {
        var a = Unit("A");
        var b = Unit("B");
        var units = new[] { a, b };

        var p01 = Build(Quote(a.Id), units, withSupply: false);
        var p02 = Build(Quote(a.Id), units);

        Assert.Single(p02.Input.CandidatePlans);
        Assert.Equal(Json(p01.Input.CandidatePlans), Json(p02.Input.CandidatePlans));
        Assert.Equal("complete", p02.Input.Projections.Single(p => p.Code == "supplier").State);
        Assert.Equal("not_applicable", p01.Input.Projections.Single(p => p.Code == "supplier").State);
    }

    [Fact]
    public void Owned_plan_is_unchanged_when_a_mixed_plan_is_added()
    {
        var a = Unit("A");
        var inv = Unit("INV", VehicleSourceType.Investor);
        var q = Quote(a.Id);

        var ownedOnly = Build(q, new[] { a }, withSupply: false);
        var both = Build(q, new[] { a, inv }, new[] { Sr(SubRentalOrderStatus.Confirmed, Utc(1, 1), Utc(2, 1)) });

        Assert.Equal(new[] { "plan-owned", "plan-investor", "plan-supplier", "plan-mixed" }, both.Input.CandidatePlans.Select(p => p.PlanKey));
        Assert.Equal(Json(ownedOnly.Input.CandidatePlans[0]), Json(Plan(both, "owned")));
        Assert.Equal(OwnedFleetProjectionBuilder.MixedPlanKey, Plan(both, "mixed").PlanKey);
    }

    [Fact]
    public void Mixed_plan_has_owned_investor_and_supplier_claims_with_their_own_gates()
    {
        var a = Unit("A");
        var inv = Unit("INV", VehicleSourceType.Investor);
        var b = Build(Quote(a.Id), new[] { a, inv }, new[] { Sr(SubRentalOrderStatus.Confirmed, Utc(1, 1), Utc(2, 1)) });
        var mixed = Plan(b, "mixed");

        Assert.Equal(new[] { "owned", "investor_owned", "supplier_sub_rental" }, mixed.CoverageClaims.Select(c => c.SupplyType));

        var investor = mixed.CoverageClaims.Single(c => c.SupplyType == "investor_owned");
        Assert.Equal("pending", Gate(investor, "equipment_fit"));          // same category: Operations confirm
        Assert.Equal("passed", Gate(investor, "return_readiness"));

        var supplier = mixed.CoverageClaims.Single(c => c.SupplyType == "supplier_sub_rental");
        Assert.Equal("supplier-1-p1c", supplier.SupplyKey);               // capacity supplier-1, slice 1, committed
        Assert.Equal(1, supplier.CapacityUnits);
        Assert.Equal("pending", Gate(supplier, "supplier_commitment"));   // conditional, never verified (P02-A3)
        Assert.Equal("pending", Gate(supplier, "equipment_fit"));
        Assert.Empty(supplier.BlockedWindows);
    }

    [Fact]
    public void Draft_only_supplier_capacity_is_unknown_so_it_can_never_be_counted()
    {
        var a = Unit("A");
        var b = Build(Quote(a.Id), new[] { a }, new[] { Sr(SubRentalOrderStatus.Draft, Utc(1, 1), Utc(2, 1)) });
        var supplier = Plan(b, "mixed").CoverageClaims.Single(c => c.SupplyType == "supplier_sub_rental");
        Assert.Equal("unknown", Gate(supplier, "supplier_commitment"));
    }

    [Fact]
    public void EL_T09_supplier_window_starts_on_its_first_day_and_its_end_day_is_not_counted()
    {
        // Sub-rental 12 Jan to 17 Jan (ERP end date). Shorter reading: available 12, 13, 14, 15, 16 Jan.
        var a = Unit("A");
        var b = Build(Quote(a.Id), new[] { a }, new[] { Sr(SubRentalOrderStatus.Confirmed, Utc(1, 12), Utc(1, 17)) });
        var w = Plan(b, "mixed").CoverageClaims.Single(c => c.SupplyType == "supplier_sub_rental").CandidateWindow!;

        Assert.Equal("2027-01-11T20:00:00Z", w.StartUtc);          // 12 Jan 00:00 UAE
        Assert.Equal("2027-01-16T20:00:00Z", w.EndUtcExclusive);   // 17 Jan 00:00 UAE: 17 Jan not included
    }

    [Fact]
    public void Supplier_window_is_cut_to_the_requested_period_and_open_end_runs_to_its_end()
    {
        var a = Unit("A");
        var b = Build(Quote(a.Id), new[] { a }, new[] { Sr(SubRentalOrderStatus.Confirmed, Utc(1, 1), null) });
        var w = Plan(b, "mixed").CoverageClaims.Single(c => c.SupplyType == "supplier_sub_rental").CandidateWindow!;

        Assert.Equal("2027-01-09T20:00:00Z", w.StartUtc);
        Assert.Equal("2027-01-19T20:00:00Z", w.EndUtcExclusive);
    }

    [Fact]
    public void Supplier_capacity_outside_the_period_adds_no_claim_and_no_mixed_plan()
    {
        var a = Unit("A");
        var b = Build(Quote(a.Id), new[] { a }, new[] { Sr(SubRentalOrderStatus.Confirmed, Utc(2, 1), Utc(3, 1)) });

        Assert.Single(b.Input.CandidatePlans);                          // nothing to add inside the period
        Assert.Contains(b.Evidence, e => e.EvidenceId == "e-supplier-1"); // but the fact is still shown
    }

    [Fact]
    public void Supplier_of_another_category_is_not_offered()
    {
        var a = Unit("A");
        var other = Sr(SubRentalOrderStatus.Confirmed, Utc(1, 1), Utc(2, 1)) with { EquipmentCategoryId = Guid.NewGuid() };
        var b = Build(Quote(a.Id), new[] { a }, new[] { other });
        Assert.Single(b.Input.CandidatePlans);
    }

    [Fact]
    public void EL_T08_one_supplier_capacity_shared_by_two_lines_keeps_one_supply_key()
    {
        var a = Unit("A");
        var c = Unit("C");
        var q = new QuotationSnapshot(Guid.NewGuid(), "QT-T", 0, QuotationStatus.Approved, QuotationType.Rental, null, Guid.NewGuid(),
            new[]
            {
                new QuotationLineSnapshot(Guid.NewGuid(), 1, a.Id, 1, null, "line 1"),
                new QuotationLineSnapshot(Guid.NewGuid(), 2, c.Id, 1, null, "line 2")
            });
        var sr = Sr(SubRentalOrderStatus.Confirmed, Utc(1, 1), Utc(2, 1));
        var b = Build(q, new[] { a, c }, new[] { sr, sr with { Id = Guid.NewGuid(), SubRentalOrderNumber = "TST-SR-DUP" } });

        var supplierClaims = Plan(b, "mixed").CoverageClaims.Where(x => x.SupplyType == "supplier_sub_rental").ToList();
        Assert.Equal(2, supplierClaims.Count);                                   // offered to both lines ...
        Assert.Single(supplierClaims.Select(x => x.SupplyKey).Distinct());       // ... as ONE physical supply
        Assert.All(supplierClaims, x => Assert.Equal(1, x.CapacityUnits));       // two records, one vehicle
    }

    [Fact]
    public void Selected_investor_unit_is_not_counted_by_the_owned_plan_but_fits_in_the_mixed_plan()
    {
        var inv = Unit("INV", VehicleSourceType.Investor);
        var b = Build(Quote(inv.Id, qty: 1), new[] { inv });

        Assert.Empty(Plan(b, "owned").CoverageClaims);
        Assert.Contains("e-notowned-line-1", b.Requirements.Single().EvidenceIds);
        var claim = Assert.Single(Plan(b, "mixed").CoverageClaims);
        Assert.Equal("investor_owned", claim.SupplyType);
        Assert.Equal("passed", Gate(claim, "equipment_fit"));
    }

    [Fact]
    public void Investor_unit_with_a_booking_is_blocked_like_an_owned_unit()
    {
        var a = Unit("A");
        var inv = Unit("INV", VehicleSourceType.Investor, EquipmentStatus.Rented);
        var order = new OrderCommitmentSnapshot(Guid.NewGuid(), Guid.NewGuid(), "RO-X", RentalOrderStatus.Active, inv.Id, Utc(1, 1), Utc(1, 15), null);
        var b = Build(Quote(a.Id), new[] { a, inv }, orders: new[] { order });

        var claim = Plan(b, "mixed").CoverageClaims.Single(c => c.SupplyType == "investor_owned");
        var blocked = Assert.Single(claim.BlockedWindows);
        Assert.Equal("2027-01-14T20:00:00Z", blocked.Interval.EndUtcExclusive);   // free from 15 Jan (UAE)
        Assert.Equal("pending", Gate(claim, "return_readiness"));
    }

    [Fact]
    public void Unsupported_units_are_listed_as_a_limitation_and_never_claimed()
    {
        var a = Unit("A");
        var co = Unit("CO", VehicleSourceType.COSponsor);
        var mu = Unit("MU", VehicleSourceType.Muroor);
        var b = Build(Quote(a.Id), new[] { a, co, mu });

        var lim = Assert.Single(b.NetLimitations);
        Assert.Equal("unsupported_supply_class", lim.Code);
        Assert.Equal(2, lim.EvidenceIds.Count);
        Assert.DoesNotContain(b.Input.CandidatePlans.SelectMany(p => p.CoverageClaims), c => c.SupplyKey == "unit-2" || c.SupplyKey == "unit-3");
        Assert.All(lim.EvidenceIds, id => Assert.Contains(b.Input.Evidence, e => e.EvidenceId == id));
    }

    [Fact]
    public void Field_scope_no_supplier_plate_sub_rental_number_or_investor_name_in_any_text()
    {
        var a = Unit("A");
        var inv = Unit("INV", VehicleSourceType.Investor);
        var sr = Sr(SubRentalOrderStatus.Confirmed, Utc(1, 1), Utc(2, 1), plate: "SECRET-PLATE-77");
        var b = Build(Quote(a.Id), new[] { a, inv }, new[] { sr });

        var all = Json(b.Input) + Json(b.Evidence);
        Assert.DoesNotContain("SECRET-PLATE-77", all);
        Assert.DoesNotContain(sr.SubRentalOrderNumber, all);
        Assert.DoesNotContain(Supplier.ToString(), all);
        Assert.DoesNotContain(sr.Id.ToString(), all);
        Assert.All(b.Evidence.Where(e => e.EvidenceId.StartsWith("e-supplier", StringComparison.Ordinal)), e => Assert.Null(e.Href));
    }

    [Fact]
    public void Quantity_that_is_not_whole_is_shown_but_not_offered()
    {
        var a = Unit("A");
        var b = Build(Quote(a.Id), new[] { a }, new[] { Sr(SubRentalOrderStatus.Confirmed, Utc(1, 1), Utc(2, 1), qty: 0.5m, plate: null) });   // no plate: nothing proves a vehicle
        Assert.Single(b.Input.CandidatePlans);
        Assert.Contains("not a whole number", b.Evidence.Single(e => e.EvidenceId == "e-supplier-1").Label);
    }

    [Fact]
    public void Review3_confirmed_1_and_draft_2_become_slice_claims_that_never_overstate()
    {
        // Confirmed 1 unit 8-15 Jan, draft 2 units 12-25 Jan (no plates). Period 10-19 Jan.
        var a = Unit("A");
        var b = Build(Quote(a.Id), new[] { a }, new[]
        {
            Sr(SubRentalOrderStatus.Confirmed, Utc(1, 8), Utc(1, 15), qty: 1, plate: null),
            Sr(SubRentalOrderStatus.Draft, Utc(1, 12), Utc(1, 25), qty: 2, plate: null)
        });
        var claims = Plan(b, "mixed").CoverageClaims.Where(c => c.SupplyType == "supplier_sub_rental")
            .Select(c => (c.SupplyKey, c.CapacityUnits, Gate(c, "supplier_commitment"), c.CandidateWindow!.StartUtc, c.CandidateWindow!.EndUtcExclusive))
            .ToList();

        Assert.Equal(new[]
        {
            ("supplier-1-p1c", 1, "pending", "2027-01-09T20:00:00Z", "2027-01-11T20:00:00Z"),   // 10-11 Jan (cut to period)
            ("supplier-1-p2c", 1, "pending", "2027-01-11T20:00:00Z", "2027-01-14T20:00:00Z"),   // 12-14 Jan: 1 committed
            ("supplier-1-p2d", 1, "unknown", "2027-01-11T20:00:00Z", "2027-01-14T20:00:00Z"),   //           + 1 candidate
            ("supplier-1-p3d", 2, "unknown", "2027-01-14T20:00:00Z", "2027-01-19T20:00:00Z")    // 15-19 Jan: draft only
        }, claims);
    }

    [Fact]
    public void Line_asking_for_driver_and_cicpa_makes_driver_and_site_pending_for_every_unit()
    {
        var a = Unit("A");
        var inv = Unit("INV", VehicleSourceType.Investor);
        var q = new QuotationSnapshot(Guid.NewGuid(), "QT-T", 0, QuotationStatus.Approved, QuotationType.Rental, null, Guid.NewGuid(),
            new[] { new QuotationLineSnapshot(Guid.NewGuid(), 1, a.Id, 2, null, "80T crane") { WithDriver = true, WithCicpa = true } });
        var b = Build(q, new[] { a, inv }, new[] { Sr(SubRentalOrderStatus.Confirmed, Utc(1, 1), Utc(2, 1)) });

        var all = b.Input.CandidatePlans.SelectMany(p => p.CoverageClaims).ToList();
        Assert.All(all, c => Assert.Equal("pending", Gate(c, "driver")));
        Assert.All(all, c => Assert.Equal("pending", Gate(c, "site")));
        Assert.Equal("missing", b.Evidence.Single(e => e.EvidenceId == "e-driver-1").Kind);
        Assert.Equal("missing", b.Evidence.Single(e => e.EvidenceId == "e-site-1").Kind);
    }

    [Fact]
    public void Line_without_driver_or_cicpa_keeps_the_P01_gates()
    {
        var a = Unit("A");
        var b = Build(Quote(a.Id), new[] { a }, withSupply: false);
        var claim = Assert.Single(Plan(b, "owned").CoverageClaims);
        Assert.Equal("not_applicable", Gate(claim, "driver"));
        Assert.Equal("not_applicable", Gate(claim, "site"));
        Assert.DoesNotContain(b.Evidence, e => e.EvidenceId.StartsWith("e-driver", StringComparison.Ordinal));
    }

    [Fact]
    public void Review3_A_each_supported_source_is_its_own_alternative_and_nothing_is_invented()
    {
        var a = Unit("A");
        var inv = Unit("INV", VehicleSourceType.Investor);

        var investorOnly = Build(Quote(a.Id), new[] { a, inv });
        Assert.Equal(new[] { "owned", "investor_owned", "mixed" }, investorOnly.Input.CandidatePlans.Select(p => p.PlanType));
        Assert.All(Plan(investorOnly, "investor_owned").CoverageClaims, c => Assert.Equal("investor_owned", c.SupplyType));

        var supplierOnly = Build(Quote(a.Id), new[] { a }, new[] { Sr(SubRentalOrderStatus.Confirmed, Utc(1, 1), Utc(2, 1)) });
        Assert.Equal(new[] { "owned", "supplier_sub_rental", "mixed" }, supplierOnly.Input.CandidatePlans.Select(p => p.PlanType));
        Assert.All(Plan(supplierOnly, "supplier_sub_rental").CoverageClaims, c => Assert.Equal("supplier_sub_rental", c.SupplyType));

        var ownedOnly = Build(Quote(a.Id), new[] { a });
        Assert.Equal(new[] { "owned" }, ownedOnly.Input.CandidatePlans.Select(p => p.PlanType));
    }
}
