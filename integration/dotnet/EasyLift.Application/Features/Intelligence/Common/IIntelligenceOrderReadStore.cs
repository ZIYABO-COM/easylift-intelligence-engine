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
}
