using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Domain.Enums;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P02 EL-W02-02: separation of owned / investor / supplier / unsupported sources and
/// EL-T08 "supplier capacity is never counted twice". Pure tests: no database.
/// </summary>
public sealed class SupplySourceProjectorTests
{
    private static readonly Guid Cat = Guid.Parse("20000000-0000-4000-8000-000000000002");
    private static readonly Guid SupA = Guid.Parse("90000000-0000-4000-8000-000000000001");
    private static readonly Guid SupB = Guid.Parse("90000000-0000-4000-8000-000000000002");
    private static readonly DateTime Jan8 = new(2027, 1, 8, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Jan25 = new(2027, 1, 25, 0, 0, 0, DateTimeKind.Utc);

    private static EquipmentSnapshot Unit(int n, VehicleSourceType source, Guid? supplier = null, string? plate = null, bool active = true) =>
        new(Guid.Parse($"30000000-0000-4000-8000-0000000000{n:D2}"), $"TST-U-{n:D2}", $"Unit {n}", Cat, source, EquipmentStatus.Available, active)
        { SourceSupplierId = supplier, PlateNumber = plate };

    private static SubRentalSnapshot Sr(int n, SubRentalOrderStatus status, string? plate, decimal qty = 1,
        Guid? supplier = null, DateTime? start = null, DateTime? end = null, DateTime? actualReturn = null, bool driver = true) =>
        new(Guid.Parse($"b0000000-0000-4000-8000-0000000000{n:D2}"), $"TST-SR-{n:D4}", supplier ?? SupA, status,
            start ?? Jan8, end ?? Jan25, null, actualReturn, null, null, null, Cat, plate, driver, qty);

    private static SupplySources Project(IReadOnlyList<EquipmentSnapshot>? fleet = null, params SubRentalSnapshot[] subRentals) =>
        SupplySourceProjector.Project(fleet ?? Array.Empty<EquipmentSnapshot>(), subRentals, Array.Empty<OwnershipShareSnapshot>());

    [Fact]
    public void Sources_are_separated_by_source_type()
    {
        var fleet = new[]
        {
            Unit(11, VehicleSourceType.Own), Unit(13, VehicleSourceType.Investor),
            Unit(14, VehicleSourceType.COSponsor), Unit(16, VehicleSourceType.Sponsor), Unit(17, VehicleSourceType.Muroor),
            Unit(15, VehicleSourceType.Supplier, SupA, "TST-PLT-1111"),
            Unit(18, VehicleSourceType.Own, active: false)
        };

        var s = Project(fleet);

        Assert.Single(s.OwnedUnits);                       // inactive unit 18 is ignored
        Assert.Single(s.InvestorUnits);
        Assert.Equal(3, s.UnsupportedUnits.Count);         // Sponsor, C/O Sponsor, Muroor: visible, never counted
        Assert.Single(s.SupplierEquipmentRecords);
        Assert.Empty(s.SupplierCapacities);                // a supplier vehicle record alone is NOT capacity
    }

    private static (DateTime, DateTime?, int, int) S(SupplierCapacitySlice x) => (x.StartUtc, x.EndUtc, x.CommittedUnits, x.CandidateUnits);
    private static DateTime D(int m, int d) => new(2027, m, d, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void EL_T08_same_vehicle_linked_to_quotation_and_order_counts_once()
    {
        var s = Project(null,
            Sr(1, SubRentalOrderStatus.Confirmed, "TST-PLT-1111"),
            Sr(2, SubRentalOrderStatus.Draft, "tst plt 1111"));   // same plate, other spelling

        var c = Assert.Single(s.SupplierCapacities);
        Assert.Equal((Jan8, (DateTime?)Jan25, 1, 0), S(Assert.Single(c.Slices)));   // 1 committed, no extra candidate
        Assert.Equal(2, c.SubRentalIds.Count);
        Assert.Equal("supplier-1", c.Key);
    }

    [Fact]
    public void EL_T08_the_same_record_given_twice_counts_once()
    {
        var sr = Sr(1, SubRentalOrderStatus.Confirmed, "TST-PLT-1111");
        var c = Assert.Single(Project(null, sr, sr).SupplierCapacities);
        Assert.Equal(1, Assert.Single(c.Slices).CommittedUnits);
        Assert.Single(c.SubRentalIds);
    }

    [Fact]
    public void EL_T08_supplier_equipment_record_is_evidence_not_extra_capacity()
    {
        var fleet = new[] { Unit(15, VehicleSourceType.Supplier, SupA, "TST-PLT-1111") };
        var s = Project(fleet, Sr(1, SubRentalOrderStatus.Confirmed, "TST-PLT-1111"));

        var c = Assert.Single(s.SupplierCapacities);
        Assert.Equal(1, Assert.Single(c.Slices).CommittedUnits);                // not 2
        Assert.Equal(fleet[0].Id, Assert.Single(c.MatchingSupplierEquipmentIds));
        Assert.Empty(s.OwnedUnits);
    }

    [Fact]
    public void Review3_confirmed_1_overlapping_draft_2_never_gives_2_confirmed_units()
    {
        // Lead's example: confirmed 1 unit 1-10 Jan, draft 2 units 5-20 Jan (no plates).
        var c = Assert.Single(Project(null,
            Sr(1, SubRentalOrderStatus.Confirmed, null, qty: 1, start: D(1, 1), end: D(1, 10)),
            Sr(2, SubRentalOrderStatus.Draft, null, qty: 2, start: D(1, 5), end: D(1, 20))).SupplierCapacities);

        Assert.Equal(new[]
        {
            (D(1, 1), (DateTime?)D(1, 5), 1, 0),     // only the confirmed record
            (D(1, 5), (DateTime?)D(1, 10), 1, 1),    // both: 1 committed + 1 extra candidate, never 2 committed
            (D(1, 10), (DateTime?)D(1, 20), 0, 2)    // draft only: candidates, nothing committed
        }, c.Slices.Select(S));
    }

    [Fact]
    public void Review3_capacity_is_never_stretched_over_a_period_its_records_do_not_cover()
    {
        // Two confirmed records with a gap between them: no capacity in the gap.
        var c = Assert.Single(Project(null,
            Sr(1, SubRentalOrderStatus.Confirmed, "P1", start: D(1, 1), end: D(1, 5)),
            Sr(2, SubRentalOrderStatus.Confirmed, "P1", start: D(1, 10), end: D(1, 15))).SupplierCapacities);
        Assert.Equal(new[] { (D(1, 1), (DateTime?)D(1, 5), 1, 0), (D(1, 10), (DateTime?)D(1, 15), 1, 0) }, c.Slices.Select(S));
    }

    [Fact]
    public void Review3_partially_returned_is_only_a_candidate()
    {
        var c = Assert.Single(Project(null, Sr(1, SubRentalOrderStatus.PartiallyReturned, null, qty: 3)).SupplierCapacities);
        Assert.Equal((Jan8, (DateTime?)Jan25, 0, 3), S(Assert.Single(c.Slices)));
    }

    [Fact]
    public void Mobilized_counts_as_committed()
    {
        var c = Assert.Single(Project(null, Sr(1, SubRentalOrderStatus.Mobilized, "P1")).SupplierCapacities);
        Assert.Equal(1, Assert.Single(c.Slices).CommittedUnits);
    }

    [Fact]
    public void Overlapping_records_without_plates_are_not_added_together()
    {
        var c = Assert.Single(Project(null,
            Sr(1, SubRentalOrderStatus.Confirmed, null, qty: 1),
            Sr(2, SubRentalOrderStatus.Confirmed, null, qty: 2)).SupplierCapacities);
        Assert.Equal(2, Assert.Single(c.Slices).CommittedUnits);   // max, not 3
    }

    [Fact]
    public void Different_plates_prove_different_vehicles()
    {
        var c = Assert.Single(Project(null,
            Sr(1, SubRentalOrderStatus.Confirmed, "TST-PLT-1111"),
            Sr(2, SubRentalOrderStatus.Confirmed, "TST-PLT-3333")).SupplierCapacities);
        Assert.Equal(2, Assert.Single(c.Slices).CommittedUnits);
        Assert.Equal(new[] { "TSTPLT1111", "TSTPLT3333" }, c.PlateNumbers);
    }

    [Fact]
    public void Different_suppliers_stay_separate()
    {
        var s = Project(null,
            Sr(1, SubRentalOrderStatus.Confirmed, "TST-PLT-1111"),
            Sr(2, SubRentalOrderStatus.Confirmed, "TST-PLT-1111", supplier: SupB));
        Assert.Equal(new[] { "supplier-1", "supplier-2" }, s.SupplierCapacities.Select(c => c.Key));
    }

    [Fact]
    public void Back_to_back_records_of_the_same_vehicle_never_overlap()
    {
        var c = Assert.Single(Project(null,
            Sr(1, SubRentalOrderStatus.Confirmed, "P1", start: Jan8, end: Jan25),
            Sr(2, SubRentalOrderStatus.Confirmed, "P1", start: Jan25, end: Jan25.AddDays(5))).SupplierCapacities);
        Assert.All(c.Slices, x => Assert.Equal(1, x.CommittedUnits));
        Assert.All(c.Slices.Zip(c.Slices.Skip(1)), p => Assert.True(p.First.EndUtc <= p.Second.StartUtc));
    }

    [Theory]
    [InlineData(SubRentalOrderStatus.Cancelled)]
    [InlineData(SubRentalOrderStatus.Closed)]
    [InlineData(SubRentalOrderStatus.Returned)]
    public void Finished_or_cancelled_sub_rentals_give_no_capacity(SubRentalOrderStatus status)
    {
        var s = Project(null, Sr(3, status, "TST-PLT-2222"));
        Assert.Empty(s.SupplierCapacities);
        Assert.Single(s.ExcludedSubRentals);
    }

    [Fact]
    public void Actual_return_date_means_no_capacity()
    {
        var s = Project(null, Sr(1, SubRentalOrderStatus.Mobilized, "TST-PLT-1111", actualReturn: Jan8.AddDays(2)));
        Assert.Empty(s.SupplierCapacities);
    }

    [Fact]
    public void Draft_only_gives_candidates_and_no_committed_units()
    {
        var c = Assert.Single(Project(null, Sr(2, SubRentalOrderStatus.Draft, "TST-PLT-1111")).SupplierCapacities);
        Assert.Equal((Jan8, (DateTime?)Jan25, 0, 1), S(Assert.Single(c.Slices)));
    }

    [Fact]
    public void Fractional_quantity_is_unresolved_and_never_rounded_up()
    {
        var slice = Assert.Single(Assert.Single(Project(null, Sr(1, SubRentalOrderStatus.Confirmed, null, qty: 1.5m)).SupplierCapacities).Slices);
        Assert.True(slice.QuantityUnresolved);
        Assert.Equal(0, slice.CommittedUnits + slice.CandidateUnits);
    }

    [Fact]
    public void No_end_date_gives_an_open_slice()
    {
        var sr = Sr(1, SubRentalOrderStatus.Confirmed, "P1") with { RentalEndDateUtc = null, ExpectedReturnDateUtc = null };
        var slice = Assert.Single(Assert.Single(Project(null, sr).SupplierCapacities).Slices);
        Assert.Null(slice.EndUtc);
    }

    [Fact]
    public void Investor_shares_are_kept_without_party_names()
    {
        var inv = Unit(13, VehicleSourceType.Investor);
        var shares = new[]
        {
            new OwnershipShareSnapshot(inv.Id, OwnershipSharePartyType.Investor, 0.5m),
            new OwnershipShareSnapshot(inv.Id, OwnershipSharePartyType.Own, 0.5m),
            new OwnershipShareSnapshot(Guid.NewGuid(), OwnershipSharePartyType.Investor, 1m)   // not in fleet: dropped
        };
        var s = SupplySourceProjector.Project(new[] { inv }, Array.Empty<SubRentalSnapshot>(), shares);

        var list = Assert.Single(s.InvestorShares).Value;
        Assert.Equal(new[] { OwnershipSharePartyType.Own, OwnershipSharePartyType.Investor }, list.Select(x => x.PartyType));
        Assert.DoesNotContain(typeof(OwnershipShareSnapshot).GetProperties(), p => p.Name.Contains("Name"));
    }

    [Fact]
    public void Result_is_deterministic_whatever_the_input_order()
    {
        var a = Sr(1, SubRentalOrderStatus.Confirmed, "TST-PLT-1111");
        var b = Sr(2, SubRentalOrderStatus.Confirmed, "TST-PLT-3333", supplier: SupB);
        var x = Project(null, a, b).SupplierCapacities;
        var y = Project(null, b, a).SupplierCapacities;
        Assert.Equal(x.Select(c => (c.Key, c.SupplierId)), y.Select(c => (c.Key, c.SupplierId)));
    }
}
