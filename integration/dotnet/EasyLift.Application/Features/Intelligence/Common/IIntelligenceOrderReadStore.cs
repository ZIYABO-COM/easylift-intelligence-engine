namespace EasyLift.Application.Features.Intelligence.Common;

/// <summary>
/// P04 (EL-W04-02): read-only order reads for the order-performance assessment. No Save method.
/// Implemented by the same read store as the quotation preview, so all reads of one request share one snapshot
/// (IIntelligenceReadStore.InSnapshotAsync).
/// </summary>
public interface IIntelligenceOrderReadStore
{
    /// <summary>The order with this Id and its lines (not deleted), or null if it does not exist or is deleted.</summary>
    Task<OrderTermsSnapshot?> GetOrderTermsAsync(Guid orderId, CancellationToken ct);

    /// <summary>
    /// P04 (EL-W04-03): the reconciliation sources for the order's units in [fromUtc, toUtc): mobilizations of those
    /// units, their timesheets, and invoices of this order, of those timesheets, or of the same customer whose
    /// rental period overlaps the range (not cancelled). Invoices are bounded; <c>InvoicesComplete</c> is false if
    /// the bound was reached.
    /// </summary>
    Task<OrderSourcesSnapshot> GetOrderSourcesAsync(OrderTermsSnapshot order, DateTime fromUtc, DateTime toUtc, CancellationToken ct);

    /// <summary>
    /// P04 (EL-W04-04): collections for the given invoices (only when <paramref name="amounts"/>) and the order's
    /// attributable costs (only when <paramref name="costs"/>). Nothing outside the caller's scope is read.
    /// </summary>
    Task<OrderEconomicsSnapshot> GetOrderEconomicsAsync(
        OrderTermsSnapshot order, IReadOnlyCollection<Guid> invoiceIds, bool amounts, bool costs, CancellationToken ct);
}
