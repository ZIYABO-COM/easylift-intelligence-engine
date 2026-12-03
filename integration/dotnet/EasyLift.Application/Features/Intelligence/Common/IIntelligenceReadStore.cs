namespace EasyLift.Application.Features.Intelligence.Common;

/// <summary>
/// Narrow, READ-ONLY data access for the Intelligence preview (P01).
/// There is no Save method on purpose.
/// Implemented in Infrastructure with a separate connection that logs in
/// as the read-only database user (easylift_intel_reader).
/// </summary>
public interface IIntelligenceReadStore
{
    /// <summary>
    /// Runs all reads of one preview inside ONE read-only snapshot transaction, so every fact comes from the
    /// same moment in time (review item R2-F). PostgreSQL: REPEATABLE READ. SQL Server: SNAPSHOT (needs
    /// ALLOW_SNAPSHOT_ISOLATION ON; see the SQL Server scripts).
    /// </summary>
    Task<T> InSnapshotAsync<T>(Func<CancellationToken, Task<T>> reads, CancellationToken ct);

    /// <summary>The quotation with this Id and its lines, or null if it does not exist or is deleted.</summary>
    Task<QuotationSnapshot?> GetQuotationAsync(Guid quotationId, CancellationToken ct);

    /// <summary>The units with these Ids (any source), so the preview can say "not owned".</summary>
    Task<IReadOnlyList<EquipmentSnapshot>> GetEquipmentAsync(IReadOnlyCollection<Guid> equipmentIds, CancellationToken ct);

    /// <summary>Owned units (SourceType = Own) in these categories: the candidates for "still required" units.</summary>
    Task<IReadOnlyList<EquipmentSnapshot>> GetOwnedUnitsInCategoriesAsync(IReadOnlyCollection<Guid> categoryIds, CancellationToken ct);

    /// <summary>Rental order lines that hold these units (orders not Cancelled and not Closed).</summary>
    Task<IReadOnlyList<OrderCommitmentSnapshot>> GetOrderCommitmentsAsync(IReadOnlyCollection<Guid> equipmentIds, CancellationToken ct);

    /// <summary>Open mobilizations (Status = Mobilized) of these units.</summary>
    Task<IReadOnlyList<MobilizationSnapshot>> GetOpenMobilizationsAsync(IReadOnlyCollection<Guid> equipmentIds, CancellationToken ct);
}