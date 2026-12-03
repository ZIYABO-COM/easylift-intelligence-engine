using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Domain.Enums;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>P01 step 3: business-rule mapping from EasyLift facts to the evaluator input. No database, no evaluator.</summary>
public sealed class ProjectionBuilderTests
{
    private static readonly DateTime AssessedAt = new(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Category = Guid.NewGuid();
    private static readonly PreviewAccess FullAccess = new(true, true, true);
    private static readonly DateOnly Start = new(2027, 1, 10);
    private static readonly DateOnly End = new(2027, 1, 20);

    private static EquipmentSnapshot Unit(string code, EquipmentStatus status = EquipmentStatus.Available,
        VehicleSourceType source = VehicleSourceType.Own, Guid? category = null)
        => new(Guid.NewGuid(), code, code, category ?? Category, source, status, true);

    private static QuotationSnapshot Quote(params QuotationLineSnapshot[] lines)
        => new(Guid.NewGuid(), "QT-T", 0, QuotationStatus.Approved, QuotationType.Rental, null, Guid.NewGuid(), lines);

    private static QuotationLineSnapshot Line(int sort, Guid? equipmentId, decimal qty = 1, string? chargeType = null)
        => new(Guid.NewGuid(), sort, equipmentId, qty, chargeType, $"line {sort}");

    private static DateTime Utc(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);

    private static BuiltAssessment Build(QuotationSnapshot q, IEnumerable<EquipmentSnapshot> units,
        IEnumerable<OrderCommitmentSnapshot>? orders = null, IEnumerable<MobilizationSnapshot>? mobs = null,
        bool withDates = true, QuotationSnapshot? earlier = null, PreviewAccess? access = null)
        => OwnedFleetProjectionBuilder.Build(
            new PreviewFacts(q, earlier, units.ToList(), (orders ?? []).ToList(), (mobs ?? []).ToList()),
            withDates ? Start : null, withDates ? End : null, AssessedAt, Guid.NewGuid(), access ?? FullAccess);

    private static CoverageClaimDto ClaimFor(BuiltAssessment b, int index) => b.Input.CandidatePlans[0].CoverageClaims[index];

    private static string Gate(CoverageClaimDto c, string code) => c.Gates.Single(g => g.Code == code).State;

    [Fact]
    public void Scenario_dates_become_uae_day_boundaries()
    {
        var a = Unit("A");
        var b = Build(Quote(Line(1, a.Id)), new[] { a });

        Assert.Equal("2027-01-09T20:00:00Z", b.Input.ServiceWindow!.Interval.StartUtc);
        Assert.Equal("2027-01-19T20:00:00Z", b.Input.ServiceWindow.Interval.EndUtcExclusive);
        Assert.Equal("scenario", b.Input.ServiceWindow.Basis);
        Assert.Equal("Asia/Dubai", b.Window!.Timezone);
    }

    [Fact]
    public void Without_dates_there_is_no_window_and_valid_until_is_not_used()
    {
        var a = Unit("A");
        var b = Build(Quote(Line(1, a.Id, 2)), new[] { a }, withDates: false);

        Assert.Null(b.Input.ServiceWindow);
        Assert.Null(b.Window);
        Assert.Empty(b.Input.CandidatePlans[0].CoverageClaims);
        Assert.Equal("missing", b.Input.Evidence.Single(e => e.EvidenceId == "e-dates").Kind);
        Assert.Equal(2, b.Input.Requirements.Single().RequiredUnits);
    }

    [Fact]
    public void Charge_lines_are_not_requirements()
    {
        var a = Unit("A");
        var b = Build(Quote(Line(1, a.Id, 2), Line(2, null, 1, "Mobilization & Demobilization Charge")), new[] { a });

        Assert.Single(b.Input.Requirements);
        Assert.Equal("line-1", b.Input.Requirements[0].RequirementKey);
    }

    [Fact]
    public void Line_without_selected_unit_is_unresolved_and_gets_the_earlier_revision_hint()
    {
        var a = Unit("TST-CR-01");
        var earlier = Quote(Line(1, a.Id));
        var current = Quote(Line(1, null));

        var b = Build(current, new[] { a }, earlier: earlier);

        var req = b.Input.Requirements.Single();
        Assert.Null(req.RequiredUnits);
        Assert.Contains("e-hint-1", req.EvidenceIds);
        Assert.Contains("TST-CR-01", b.Evidence.Single(e => e.EvidenceId == "e-hint-1").Label);
        Assert.Empty(b.Input.CandidatePlans[0].CoverageClaims);
    }

    [Fact]
    public void Non_whole_quantity_is_unresolved()
    {
        var a = Unit("A");
        var b = Build(Quote(Line(1, a.Id, 1.5m)), new[] { a });
        Assert.Null(b.Input.Requirements.Single().RequiredUnits);
    }

    [Fact]
    public void Selected_unit_is_a_fit_and_same_category_units_need_confirmation()
    {
        var a = Unit("A");
        var b2 = Unit("B");
        var b = Build(Quote(Line(1, a.Id, 2)), new[] { a, b2 });

        Assert.Equal(2, b.Input.CandidatePlans[0].CoverageClaims.Count);
        Assert.Equal("passed", Gate(ClaimFor(b, 0), "equipment_fit"));
        Assert.Equal("pending", Gate(ClaimFor(b, 1), "equipment_fit"));
    }

    [Fact]
    public void One_unit_keeps_one_supply_key_across_lines()
    {
        var a = Unit("A");
        var b = Build(Quote(Line(1, a.Id), Line(2, a.Id)), new[] { a });

        var keys = b.Input.CandidatePlans[0].CoverageClaims.Select(c => c.SupplyKey).Distinct().ToList();
        Assert.Single(keys);
        Assert.Equal(2, b.Input.CandidatePlans[0].CoverageClaims.Count);
    }

    [Fact]
    public void Draft_order_is_a_provisional_block_clipped_to_the_window()
    {
        var a = Unit("A");
        var order = new OrderCommitmentSnapshot(Guid.NewGuid(), Guid.NewGuid(), "RO-1", RentalOrderStatus.Draft, a.Id,
            Utc(2027, 1, 5), Utc(2027, 1, 15), null);

        var b = Build(Quote(Line(1, a.Id)), new[] { a }, new[] { order });

        var block = ClaimFor(b, 0).BlockedWindows.Single();
        Assert.Equal("2027-01-09T20:00:00Z", block.Interval.StartUtc);   // clipped to the window start
        Assert.Equal("2027-01-14T20:00:00Z", block.Interval.EndUtcExclusive); // free from 15 Jan (UAE)
        Assert.Contains("provisional", b.Evidence.Single(e => e.EvidenceId == block.EvidenceIds[0]).Label);
    }

    [Fact]
    public void Same_day_handover_does_not_block()
    {
        var a = Unit("A");
        var order = new OrderCommitmentSnapshot(Guid.NewGuid(), Guid.NewGuid(), "RO-1", RentalOrderStatus.Confirmed, a.Id,
            Utc(2027, 1, 1), Utc(2027, 1, 10), null);

        var b = Build(Quote(Line(1, a.Id)), new[] { a }, new[] { order });
        Assert.Empty(ClaimFor(b, 0).BlockedWindows);
    }

    [Fact]
    public void Open_ended_rental_blocks_until_the_window_end()
    {
        var a = Unit("A", EquipmentStatus.Rented);
        var order = new OrderCommitmentSnapshot(Guid.NewGuid(), Guid.NewGuid(), "RO-1", RentalOrderStatus.Active, a.Id,
            Utc(2026, 11, 1), null, null);

        var b = Build(Quote(Line(1, a.Id)), new[] { a }, new[] { order });

        var block = ClaimFor(b, 0).BlockedWindows.Single();
        Assert.Equal(b.Input.ServiceWindow!.Interval.StartUtc, block.Interval.StartUtc);
        Assert.Equal(b.Input.ServiceWindow.Interval.EndUtcExclusive, block.Interval.EndUtcExclusive);
    }

    [Fact]
    public void Overdue_order_without_return_still_blocks()
    {
        var a = Unit("A", EquipmentStatus.Rented);
        var order = new OrderCommitmentSnapshot(Guid.NewGuid(), Guid.NewGuid(), "RO-1", RentalOrderStatus.ReturnDue, a.Id,
            Utc(2026, 10, 1), Utc(2026, 11, 30), null);   // ended before the assessment, not returned

        var b = Build(Quote(Line(1, a.Id)), new[] { a }, new[] { order });
        Assert.Single(ClaimFor(b, 0).BlockedWindows);
    }

    [Fact]
    public void Returned_order_releases_only_an_available_unit()
    {
        var a = Unit("A", EquipmentStatus.Available);
        var c = Unit("C", EquipmentStatus.Returned);
        var orders = new[]
        {
            new OrderCommitmentSnapshot(Guid.NewGuid(), Guid.NewGuid(), "RO-1", RentalOrderStatus.Returned, a.Id, Utc(2026, 10, 1), Utc(2026, 11, 1), null),
            new OrderCommitmentSnapshot(Guid.NewGuid(), Guid.NewGuid(), "RO-2", RentalOrderStatus.Returned, c.Id, Utc(2026, 10, 1), Utc(2026, 11, 1), null)
        };

        var b = Build(Quote(Line(1, a.Id), Line(2, c.Id)), new[] { a, c }, orders);

        var claimA = b.Input.CandidatePlans[0].CoverageClaims.First(x => x.RequirementKey == "line-1" && x.EvidenceIds.Contains("e-line-1"));
        var claimC = b.Input.CandidatePlans[0].CoverageClaims.First(x => x.RequirementKey == "line-2" && x.EvidenceIds.Contains("e-line-2"));
        Assert.Equal("passed", Gate(claimA, "return_readiness"));
        Assert.Equal("unknown", Gate(claimC, "return_readiness"));
    }

    [Fact]
    public void Allocated_unit_without_clash_is_conditional_after_release()
    {
        var a = Unit("A", EquipmentStatus.Allocated);
        var b = Build(Quote(Line(1, a.Id)), new[] { a });
        Assert.Equal("pending", Gate(ClaimFor(b, 0), "return_readiness"));
    }

    [Fact]
    public void Unit_under_maintenance_is_unknown()
    {
        var a = Unit("A", EquipmentStatus.UnderMaintenance);
        var b = Build(Quote(Line(1, a.Id)), new[] { a });
        Assert.Equal("unknown", Gate(ClaimFor(b, 0), "maintenance"));
    }

    [Fact]
    public void Open_mobilization_blocks_the_unit()
    {
        var a = Unit("A");
        var mob = new MobilizationSnapshot(Guid.NewGuid(), a.Id, null, Utc(2026, 11, 20), null, MobilizationStatus.Mobilized);

        var b = Build(Quote(Line(1, a.Id)), new[] { a }, mobs: new[] { mob });
        Assert.Single(ClaimFor(b, 0).BlockedWindows);
    }

    [Fact]
    public void Selected_supplier_unit_is_not_claimed_as_owned()
    {
        var sup = Unit("SUP", source: VehicleSourceType.Supplier);
        var b = Build(Quote(Line(1, sup.Id)), new[] { sup });

        Assert.Empty(b.Input.CandidatePlans[0].CoverageClaims);
        Assert.Contains("e-notowned-line-1", b.Input.Requirements.Single().EvidenceIds);
    }

    [Fact]
    public void Non_rental_quotation_is_unresolved()
    {
        var q = new QuotationSnapshot(Guid.NewGuid(), "QT-S", 0, QuotationStatus.Approved, QuotationType.Sales, null, Guid.NewGuid(),
            new[] { Line(1, null) });
        var b = Build(q, Array.Empty<EquipmentSnapshot>());

        var req = b.Input.Requirements.Single();
        Assert.Equal("quotation", req.RequirementKey);
        Assert.Null(req.RequiredUnits);
    }

    [Fact]
    public void Without_rental_order_access_labels_hide_the_order()
    {
        var a = Unit("A");
        var order = new OrderCommitmentSnapshot(Guid.NewGuid(), Guid.NewGuid(), "RO-SECRET", RentalOrderStatus.Confirmed, a.Id,
            Utc(2027, 1, 5), Utc(2027, 1, 15), null);

        var b = Build(Quote(Line(1, a.Id)), new[] { a }, new[] { order }, access: new PreviewAccess(true, false, false));

        Assert.DoesNotContain(b.Evidence, e => e.Label.Contains("RO-SECRET"));
        Assert.DoesNotContain(b.Evidence, e => e.Href is not null && !e.Href.StartsWith("/quotations/"));
    }

    [Fact]
    public void Every_referenced_evidence_id_exists()
    {
        var a = Unit("A");
        var c = Unit("C", EquipmentStatus.Allocated);
        var order = new OrderCommitmentSnapshot(Guid.NewGuid(), Guid.NewGuid(), "RO-1", RentalOrderStatus.Draft, c.Id,
            Utc(2027, 1, 5), Utc(2027, 1, 15), null);
        var b = Build(Quote(Line(1, a.Id, 2), Line(2, null)), new[] { a, c }, new[] { order });

        var known = b.Input.Evidence.Select(e => e.EvidenceId).ToHashSet();
        var referenced = b.Input.Requirements.SelectMany(r => r.EvidenceIds)
            .Concat(b.Input.CandidatePlans.SelectMany(p => p.CoverageClaims).SelectMany(cl =>
                cl.EvidenceIds.Concat(cl.Gates.SelectMany(g => g.EvidenceIds)).Concat(cl.BlockedWindows.SelectMany(w => w.EvidenceIds))))
            .Concat(b.Input.Projections.SelectMany(p => p.EvidenceIds));
        Assert.All(referenced, id => Assert.Contains(id, known));
        Assert.Equal(known.Count, b.Input.Evidence.Count);   // no duplicates
    }
}