using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Domain.Enums;

namespace EasyLift.Application.Features.Intelligence.Quotations;

/// <summary>How firm a supplier capacity is. Even a commitment stays CONDITIONAL in P02 (fallback P02-A3).</summary>
public enum SupplierCapacityState
{
    /// <summary>Only Draft sub-rentals: a candidate that Procurement must verify.</summary>
    Candidate = 0,
    /// <summary>At least one Confirmed / Mobilized / PartiallyReturned sub-rental: a commitment (dates still to confirm).</summary>
    Commitment = 1
}

/// <summary>
/// One piece of supplier capacity after de-duplication: possibly several sub-rental records that describe the
/// SAME supply (for example one linked to the quotation and one linked to its order), counted ONCE.
/// </summary>
public sealed record SupplierCapacity(
    string Key,
    Guid SupplierId,
    Guid? CategoryId,
    int Units,
    bool QuantityUnresolved,
    DateTime StartUtc,
    DateTime? EndUtc,
    SupplierCapacityState State,
    bool DriverIncluded,
    IReadOnlyList<Guid> SubRentalIds,
    IReadOnlyList<string> PlateNumbers,
    IReadOnlyList<Guid> MatchingSupplierEquipmentIds);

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
/// P02 EL-W02-02: separates owned, investor and supplier source facts and makes sure supplier capacity is never
/// counted twice (EL-T08). Pure function: no database, no clock, deterministic order.
///
/// Rules (documented fallbacks, P02 Step 1 review):
/// 1. Owned = SourceType Own; Investor = SourceType Investor (checked like owned, identity hidden);
///    Sponsor / C/O Sponsor / Muroor = unsupported class (visible, never counted).
/// 2. A supplier vehicle in the Equipment list (SourceType Supplier) is EVIDENCE only, never extra capacity.
/// 3. Supplier capacity comes only from sub-rental orders linked to the quotation or to an order made from it.
///    Cancelled, Closed and Returned sub-rentals, and those with an actual return date, give no capacity.
/// 4. Each sub-rental record counts once (by Id). Records of the SAME supplier and category whose periods overlap
///    (or touch) are treated as the SAME supply, unless different plate numbers prove different vehicles:
///    units = max(distinct plates, largest single quantity). This can under-count, never over-count.
/// 5. A non-whole or non-positive quantity is unresolved: only plate-proven vehicles count.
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
        var excluded = distinct.Where(s => NoCapacity.Contains(s.Status) || s.ActualReturnDateUtc is not null)
            .OrderBy(s => s.SubRentalOrderNumber, StringComparer.Ordinal).ThenBy(s => s.Id).ToList();
        var usable = distinct.Except(excluded).ToList();

        var capacities = new List<SupplierCapacity>();
        foreach (var family in usable
                     .GroupBy(s => (s.SupplierId, s.EquipmentCategoryId))
                     .OrderBy(g => g.Key.SupplierId).ThenBy(g => g.Key.EquipmentCategoryId))
        {
            foreach (var group in OverlapGroups(family.ToList()))
                capacities.Add(ToCapacity(group, supplierRecords));
        }

        var ordered = capacities.OrderBy(c => c.StartUtc).ThenBy(c => c.SupplierId).ThenBy(c => c.SubRentalIds[0]).ToList();
        var keyed = ordered.Select((c, i) => c with { Key = $"supplier-{i + 1}" }).ToList();

        return new SupplySources(owned, investor, keyed, unsupported, supplierRecords, excluded, investorShares);
    }

    private static DateTime EndOrMax(SubRentalSnapshot s) => s.RentalEndDateUtc ?? s.ExpectedReturnDateUtc ?? DateTime.MaxValue;

    /// <summary>Records whose periods overlap (directly or through a chain) form one group.</summary>
    private static IEnumerable<List<SubRentalSnapshot>> OverlapGroups(List<SubRentalSnapshot> records)
    {
        var sorted = records.OrderBy(s => s.RentalStartDateUtc).ThenBy(s => s.Id).ToList();
        var group = new List<SubRentalSnapshot>();
        var groupEnd = DateTime.MinValue;
        foreach (var s in sorted)
        {
            // Touching dates also join (the ERP end date may be an included day, CVQ P02-A6): safer to merge.
            if (group.Count > 0 && s.RentalStartDateUtc > groupEnd)
            {
                yield return group;
                group = new List<SubRentalSnapshot>();
                groupEnd = DateTime.MinValue;
            }
            group.Add(s);
            var end = EndOrMax(s);
            if (end > groupEnd) groupEnd = end;
        }
        if (group.Count > 0) yield return group;
    }

    private static SupplierCapacity ToCapacity(List<SubRentalSnapshot> group, IReadOnlyList<EquipmentSnapshot> supplierRecords)
    {
        var plates = group.Select(s => Normalize(s.PlateNumber)).Where(p => p is not null).Select(p => p!)
            .Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal).ToList();

        var wholeQuantities = group.Where(s => s.Quantity > 0 && s.Quantity == decimal.Truncate(s.Quantity))
            .Select(s => (int)s.Quantity).ToList();
        var unresolved = wholeQuantities.Count < group.Count;
        var unitCount = Math.Max(plates.Count, wholeQuantities.Count == 0 ? 0 : wholeQuantities.Max());

        var committed = group.Where(s => s.Status is SubRentalOrderStatus.Confirmed
            or SubRentalOrderStatus.Mobilized or SubRentalOrderStatus.PartiallyReturned).ToList();
        var basis = committed.Count > 0 ? committed : group;
        var start = basis.Min(s => s.RentalStartDateUtc);
        var endMax = basis.Max(EndOrMax);

        var supplierId = group[0].SupplierId;
        var matches = supplierRecords
            .Where(u => u.SourceSupplierId == supplierId && Normalize(u.PlateNumber) is { } p && plates.Contains(p))
            .Select(u => u.Id).OrderBy(id => id).ToList();

        return new SupplierCapacity(
            Key: string.Empty,
            SupplierId: supplierId,
            CategoryId: group[0].EquipmentCategoryId,
            Units: unitCount,
            QuantityUnresolved: unresolved,
            StartUtc: start,
            EndUtc: endMax == DateTime.MaxValue ? null : endMax,
            State: committed.Count > 0 ? SupplierCapacityState.Commitment : SupplierCapacityState.Candidate,
            DriverIncluded: basis.All(s => s.DriverIncluded),
            SubRentalIds: group.Select(s => s.Id).OrderBy(id => id).ToList(),
            PlateNumbers: plates,
            MatchingSupplierEquipmentIds: matches);
    }

    private static string? Normalize(string? plate)
    {
        if (string.IsNullOrWhiteSpace(plate)) return null;
        var chars = plate.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray();
        return chars.Length == 0 ? null : new string(chars);
    }
}
