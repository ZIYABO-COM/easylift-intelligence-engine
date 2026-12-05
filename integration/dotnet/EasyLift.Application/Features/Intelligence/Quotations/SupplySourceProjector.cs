using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Domain.Enums;

namespace EasyLift.Application.Features.Intelligence.Quotations;

/// <summary>
/// Supplier capacity in ONE time slice (half-open: StartUtc included, EndUtc not included; null = no end recorded).
/// CommittedUnits come only from Confirmed / Mobilized sub-rentals active in the WHOLE slice (still conditional,
/// P02-A3). CandidateUnits are the extra units that only Draft or PartiallyReturned sub-rentals suggest: Procurement
/// must confirm them, so they are never counted as coverage. Committed and candidate units never overlap.
/// </summary>
public sealed record SupplierCapacitySlice(
    DateTime StartUtc,
    DateTime? EndUtc,
    int CommittedUnits,
    int CandidateUnits,
    bool QuantityUnresolved,
    IReadOnlyList<Guid> SubRentalIds)
{
    /// <summary>P02 (EL-W02-04): the Confirmed / Mobilized records behind CommittedUnits (for the supplier rate).</summary>
    public IReadOnlyList<Guid> CommittedSubRentalIds { get; init; } = Array.Empty<Guid>();
}

/// <summary>
/// All supplier capacity of ONE supplier for ONE equipment category, as consecutive time slices. Records that are
/// active at the same time may describe the same supply (for example one linked to the quotation and one to its
/// order), so inside a slice they are never added together (EL-T08).
/// </summary>
public sealed record SupplierCapacity(
    string Key,
    Guid SupplierId,
    Guid? CategoryId,
    IReadOnlyList<SupplierCapacitySlice> Slices,
    IReadOnlyList<Guid> SubRentalIds,
    IReadOnlyList<string> PlateNumbers,
    IReadOnlyList<Guid> MatchingSupplierEquipmentIds,
    bool DriverIncluded);

/// <summary>The separated supply sources of one assessment (EL-W02-02). No costs here (EL-W02-04).</summary>
public sealed record SupplySources(
    IReadOnlyList<EquipmentSnapshot> OwnedUnits,
    IReadOnlyList<EquipmentSnapshot> InvestorUnits,
    IReadOnlyList<SupplierCapacity> SupplierCapacities,
    IReadOnlyList<EquipmentSnapshot> UnsupportedUnits,
    IReadOnlyList<EquipmentSnapshot> SupplierEquipmentRecords,
    IReadOnlyList<SubRentalSnapshot> ExcludedSubRentals,
    IReadOnlyDictionary<Guid, IReadOnlyList<OwnershipShareSnapshot>> InvestorShares);

/// <summary>
/// P02 EL-W02-02 / EL-W02-03: separates owned, investor and supplier source facts and makes sure supplier capacity is
/// never counted twice and never overstated in time, quantity or commitment (EL-T08; Step 2 review §3).
/// Pure function: no database, no clock, deterministic order.
///
/// Rules (documented fallbacks):
/// 1. Owned = SourceType Own; Investor = SourceType Investor (checked like owned, identity hidden);
///    Sponsor / C/O Sponsor / Muroor = unsupported class (visible, never counted).
/// 2. A supplier vehicle in the Equipment list (SourceType Supplier) is EVIDENCE only, never extra capacity.
/// 3. Supplier capacity comes only from sub-rental orders linked to the quotation or to an order made from it.
///    Cancelled, Closed, Returned sub-rentals and those with an actual return date give no capacity.
/// 4. Per supplier and category, time is cut at every record start and end. In each slice only records active for
///    the WHOLE slice count. Records active at the same time may be the same supply, so units are never added up:
///    units = max(distinct plates, largest single whole quantity). This can under-count, never over-count.
/// 5. Committed units use only Confirmed / Mobilized records. Draft and PartiallyReturned records (returned part
///    unknown) can only add CANDIDATE units on top (= all active units - committed units).
/// 6. A non-whole or non-positive quantity is unresolved: only plate-proven vehicles count for that record.
/// 7. End dates are used as recorded; the builder treats the end day as not included (CVQ P02-A6).
/// </summary>
public static class SupplySourceProjector
{
    private static readonly SubRentalOrderStatus[] NoCapacity =
        { SubRentalOrderStatus.Cancelled, SubRentalOrderStatus.Closed, SubRentalOrderStatus.Returned };

    public static SupplySources Project(
        IReadOnlyList<EquipmentSnapshot> fleet,
        IReadOnlyList<SubRentalSnapshot> subRentals,
        IReadOnlyList<OwnershipShareSnapshot> shares)
    {
        var units = fleet.GroupBy(u => u.Id).Select(g => g.First())
            .Where(u => u.IsActive)
            .OrderBy(u => u.EquipmentCode, StringComparer.Ordinal).ThenBy(u => u.Id)
            .ToList();

        var owned = units.Where(u => u.IsOwned).ToList();
        var investor = units.Where(u => u.IsInvestor).ToList();
        var supplierRecords = units.Where(u => u.IsSupplierRecord).ToList();
        var unsupported = units.Where(u => u.IsUnsupportedClass).ToList();

        var investorIds = investor.Select(u => u.Id).ToHashSet();
        var investorShares = shares
            .Where(s => investorIds.Contains(s.EquipmentId))
            .GroupBy(s => s.EquipmentId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<OwnershipShareSnapshot>)g.OrderBy(s => s.PartyType).ToList());

        var distinct = subRentals.GroupBy(s => s.Id).Select(g => g.First()).ToList();
        var excluded = distinct.Where(s => NoCapacity.Contains(s.Status) || s.ActualReturnDateUtc is not null
                                           || (EndOrMax(s) <= s.RentalStartDateUtc))
            .OrderBy(s => s.SubRentalOrderNumber, StringComparer.Ordinal).ThenBy(s => s.Id).ToList();
        var usable = distinct.Except(excluded).ToList();

        var capacities = usable
            .GroupBy(s => (s.SupplierId, s.EquipmentCategoryId))
            .Select(family => ToCapacity(family.ToList(), supplierRecords))
            .Where(c => c.Slices.Count > 0)
            .OrderBy(c => c.Slices[0].StartUtc).ThenBy(c => c.SupplierId).ThenBy(c => c.CategoryId)
            .Select((c, i) => c with { Key = $"supplier-{i + 1}" })
            .ToList();

        return new SupplySources(owned, investor, capacities, unsupported, supplierRecords, excluded, investorShares);
    }

    private static DateTime EndOrMax(SubRentalSnapshot s) => s.RentalEndDateUtc ?? s.ExpectedReturnDateUtc ?? DateTime.MaxValue;

    private static bool IsCommitted(SubRentalSnapshot s)
        => s.Status is SubRentalOrderStatus.Confirmed or SubRentalOrderStatus.Mobilized;

    private static SupplierCapacity ToCapacity(List<SubRentalSnapshot> records, IReadOnlyList<EquipmentSnapshot> supplierRecords)
    {
        var points = records.SelectMany(s => new[] { s.RentalStartDateUtc, EndOrMax(s) }).Distinct().OrderBy(t => t).ToList();

        var slices = new List<SupplierCapacitySlice>();
        for (var i = 0; i + 1 < points.Count; i++)
        {
            var (from, to) = (points[i], points[i + 1]);
            var active = records.Where(s => s.RentalStartDateUtc <= from && to <= EndOrMax(s))
                .OrderBy(s => s.Id).ToList();
            if (active.Count == 0) continue;

            var committed = Units(active.Where(IsCommitted).ToList());
            var total = Units(active);
            var slice = new SupplierCapacitySlice(
                from, to == DateTime.MaxValue ? null : to,
                committed, Math.Max(0, total - committed),
                active.Any(s => WholeQuantity(s) is null),
                active.Select(s => s.Id).ToList())
            {
                CommittedSubRentalIds = active.Where(IsCommitted).Select(s => s.Id).ToList()
            };
            if (slice.CommittedUnits == 0 && slice.CandidateUnits == 0 && !slice.QuantityUnresolved) continue;

            // Join with the previous slice when nothing changes.
            var prev = slices.Count > 0 ? slices[^1] : null;
            if (prev is not null && prev.EndUtc == slice.StartUtc && prev.CommittedUnits == slice.CommittedUnits
                && prev.CandidateUnits == slice.CandidateUnits && prev.QuantityUnresolved == slice.QuantityUnresolved
                && prev.SubRentalIds.SequenceEqual(slice.SubRentalIds))
                slices[^1] = prev with { EndUtc = slice.EndUtc };
            else
                slices.Add(slice);
        }

        var plates = records.Select(s => Normalize(s.PlateNumber)).Where(p => p is not null).Select(p => p!)
            .Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal).ToList();
        var supplierId = records[0].SupplierId;
        var matches = supplierRecords
            .Where(u => u.SourceSupplierId == supplierId && Normalize(u.PlateNumber) is { } p && plates.Contains(p))
            .Select(u => u.Id).OrderBy(id => id).ToList();

        return new SupplierCapacity(
            Key: string.Empty,
            SupplierId: supplierId,
            CategoryId: records[0].EquipmentCategoryId,
            Slices: slices,
            SubRentalIds: records.Select(s => s.Id).OrderBy(id => id).ToList(),
            PlateNumbers: plates,
            MatchingSupplierEquipmentIds: matches,
            DriverIncluded: records.All(s => s.DriverIncluded));
    }

    /// <summary>Units that a set of records active at the same time can prove, without adding records together.</summary>
    private static int Units(List<SubRentalSnapshot> active)
    {
        if (active.Count == 0) return 0;
        var plates = active.Select(s => Normalize(s.PlateNumber)).Where(p => p is not null).Distinct(StringComparer.Ordinal).Count();
        var largest = active.Select(WholeQuantity).Where(q => q is not null).Select(q => q!.Value).DefaultIfEmpty(0).Max();
        return Math.Max(plates, largest);
    }

    private static int? WholeQuantity(SubRentalSnapshot s)
        => s.Quantity > 0 && s.Quantity <= 1000 && s.Quantity == decimal.Truncate(s.Quantity) ? (int)s.Quantity : null;

    private static string? Normalize(string? plate)
    {
        if (string.IsNullOrWhiteSpace(plate)) return null;
        var chars = plate.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray();
        return chars.Length == 0 ? null : new string(chars);
    }
}
