using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Domain.Enums;

namespace EasyLift.Application.Features.Intelligence.Extensions;

/// <summary>
/// P05 (EL-W05-03): reads everything one extension preview needs. Call it INSIDE IIntelligenceReadStore.InSnapshotAsync
/// so all facts come from one moment. Reuses the accepted P01 / P04 reads; the three P05 reads are
/// IIntelligenceExtensionReadStore. Sub-rentals are read only when the caller may see them (authorization before the
/// read, P02 rule). Read-only: there is no write path.
/// </summary>
public static class ExtensionFactsReader
{
    /// <summary>The facts, or null when the order does not exist or is deleted (404).</summary>
    public static async Task<ExtensionFacts?> ReadAsync(
        IIntelligenceReadStore p01, IIntelligenceOrderReadStore orders, IIntelligenceExtensionReadStore p05,
        Guid orderId, bool subRentalsInScope, CancellationToken ct)
    {
        var order = await orders.GetOrderTermsAsync(orderId, ct);
        if (order is null) return null;
        var planned = await p05.GetPlannedReturnDateAsync(orderId, ct);

        var lineUnitIds = order.Lines.Where(l => l.EquipmentId is not null).Select(l => l.EquipmentId!.Value).Distinct().ToList();
        var lineUnits = await p01.GetEquipmentAsync(lineUnitIds, ct);
        var categories = lineUnits.Where(u => u.CategoryId is not null).Select(u => u.CategoryId!.Value).ToHashSet();
        var categoryOwned = await p01.GetOwnedUnitsInCategoriesAsync(categories, ct);
        var candidates = ExtensionInputBuilder.SelectCandidates(categoryOwned, categories, lineUnitIds.ToHashSet());

        var units = lineUnitIds.Concat(candidates.Select(c => c.Id)).Distinct().ToList();
        var commitments = await p01.GetOrderCommitmentsAsync(units, ct);
        var open = await p01.GetOpenMobilizationsAsync(units, ct);
        var returnedOrders = commitments
            .Where(c => c.OrderId != orderId && c.OrderStatus is RentalOrderStatus.Returned or RentalOrderStatus.FinalBilling)
            .Select(c => c.OrderId).Distinct().ToList();
        var completed = await p05.GetCompletedMobilizationsAsync(units, returnedOrders, ct);
        var thisOrder = await p05.GetOrderMobilizationsAsync(orderId, lineUnitIds, ct);
        var subRentals = subRentalsInScope ? await p05.GetSubRentalsForRentalOrderAsync(orderId, ct) : null;

        return new ExtensionFacts(order, planned, lineUnits, candidates, commitments, open, completed, thisOrder, subRentals);
    }
}
