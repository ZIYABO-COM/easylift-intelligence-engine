namespace EasyLift.Application.Features.Intelligence.Common;

/// <summary>
/// P02 (EL-W02-02): READ-ONLY access to investor and supplier source facts. A separate interface so the
/// accepted P01 read store contract stays unchanged. The same IntelligenceReadStore instance implements both,
/// so these reads run inside the same snapshot transaction (IIntelligenceReadStore.InSnapshotAsync).
/// Uses only the columns granted to easylift_intel_reader (docs: integration/db/postgres/06_reader_grants_p02_step2.sql).
/// </summary>
public interface IIntelligenceSupplyReadStore
{
    /// <summary>All active, non-deleted units of ANY source type in these categories (owned, investor, supplier record, sponsor ...).</summary>
    Task<IReadOnlyList<EquipmentSnapshot>> GetFleetUnitsInCategoriesAsync(IReadOnlyCollection<Guid> categoryIds, CancellationToken ct);

    /// <summary>
    /// Sub-rental orders linked to this quotation, or to a rental order created from it. Each sub-rental appears ONCE,
    /// even when it is reachable through both paths. Sales-order links are not followed (rental capacity only).
    /// </summary>
    Task<IReadOnlyList<SubRentalSnapshot>> GetSubRentalsForQuotationAsync(Guid quotationId, CancellationToken ct);

    /// <summary>Ownership shares of these units (party type and percentage only).</summary>
    Task<IReadOnlyList<OwnershipShareSnapshot>> GetOwnershipSharesAsync(IReadOnlyCollection<Guid> equipmentIds, CancellationToken ct);

    /// <summary>P02 (EL-W02-04): rate basis, unit rate and tax percent of these sub-rentals. Called only for callers
    /// allowed to see costs (authorization before the read).</summary>
    Task<IReadOnlyList<SubRentalRateSnapshot>> GetSubRentalRatesAsync(IReadOnlyCollection<Guid> subRentalIds, CancellationToken ct);
}
