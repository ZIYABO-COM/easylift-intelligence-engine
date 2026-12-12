namespace EasyLift.Application.Features.Intelligence.Common;

/// <summary>
/// P05 (EL-W05-03): the three extra read-only reads of the order-extension preview. Everything else is read with the
/// accepted P01 / P02 / P04 reads (order terms, units, order commitments, open mobilizations, owned units in a
/// category). Implemented by the same read store, so all reads of one request share one snapshot
/// (IIntelligenceReadStore.InSnapshotAsync). Only columns already granted to easylift_intel_reader are used. No Save.
/// </summary>
public interface IIntelligenceExtensionReadStore
{
    /// <summary>PlannedReturnDate of the order (UTC), the fallback when RentalEndDate is empty (contract §3.1).</summary>
    Task<DateTime?> GetPlannedReturnDateAsync(Guid orderId, CancellationToken ct);

    /// <summary>
    /// Completed mobilizations (status Demobilized or ReturnedToSupplier, not deleted) of these units that are linked to
    /// one of these orders — the "completed return" release evidence of contract §3.4.
    /// </summary>
    Task<IReadOnlyList<MobilizationSnapshot>> GetCompletedMobilizationsAsync(
        IReadOnlyCollection<Guid> equipmentIds, IReadOnlyCollection<Guid> orderIds, CancellationToken ct);

    /// <summary>
    /// Every mobilization (any status, not deleted) of these units linked to THIS order — the "subsequent handover"
    /// release evidence of contract §3.4. Excluded from the commitments.
    /// </summary>
    Task<IReadOnlyList<MobilizationSnapshot>> GetOrderMobilizationsAsync(
        Guid orderId, IReadOnlyCollection<Guid> equipmentIds, CancellationToken ct);

    /// <summary>Sub-rentals linked to this rental order (LinkedRentalOrderId), not deleted — supplier cover (contract §3.5).</summary>
    Task<IReadOnlyList<SubRentalSnapshot>> GetSubRentalsForRentalOrderAsync(Guid orderId, CancellationToken ct);
}
