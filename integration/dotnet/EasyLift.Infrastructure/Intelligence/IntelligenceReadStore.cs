using System.Data;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EasyLift.Infrastructure.Intelligence;

/// <summary>
/// Reads the data for the Intelligence preview, using ONLY the read-only
/// IntelligenceReadDbContext. Never uses EasyLiftDbContext. Never saves.
/// </summary>
public sealed class IntelligenceReadStore : IIntelligenceReadStore, IIntelligenceSupplyReadStore, IIntelligenceFinanceReadStore, IIntelligenceOrderReadStore
{
    private readonly IntelligenceReadDbContext _db;

    public IntelligenceReadStore(IntelligenceReadDbContext db) => _db = db;

    public async Task<T> InSnapshotAsync<T>(Func<CancellationToken, Task<T>> reads, CancellationToken ct)
    {
        var isolation = _db.Database.IsNpgsql() ? IsolationLevel.RepeatableRead : IsolationLevel.Snapshot;
        await using var transaction = await _db.Database.BeginTransactionAsync(isolation, ct);
        var result = await reads(ct);
        await transaction.RollbackAsync(ct);   // read-only: nothing to commit
        return result;
    }

    public async Task<QuotationSnapshot?> GetQuotationAsync(Guid quotationId, CancellationToken ct)
    {
        var q = await _db.Quotations
            .Where(x => x.Id == quotationId && !x.IsDeleted)
            .FirstOrDefaultAsync(ct);
        if (q is null) return null;

        var lines = await _db.QuotationLines
            .Where(l => l.QuotationId == quotationId && !l.IsDeleted)
            .OrderBy(l => l.SortOrder).ThenBy(l => l.Id)
            .ToListAsync(ct);

        return new QuotationSnapshot(
            q.Id, q.QuotationNumber, q.RevisionNumber, q.Status, q.QuotationType,
            q.OriginalQuotationId, q.CustomerId,
            lines.Select(l => new QuotationLineSnapshot(
                l.Id, l.SortOrder, l.EquipmentId, l.Quantity, l.ChargeType, l.Description)
            {
                WithDriver = l.WithDriver,
                WithCicpa = l.WithCICPA
            }).ToList());
    }

    public async Task<IReadOnlyList<EquipmentSnapshot>> GetEquipmentAsync(
        IReadOnlyCollection<Guid> equipmentIds, CancellationToken ct)
    {
        if (equipmentIds.Count == 0) return Array.Empty<EquipmentSnapshot>();
        var ids = equipmentIds.Distinct().ToList();

        var rows = await _db.Equipment
            .Where(e => ids.Contains(e.Id) && !e.IsDeleted)
            .OrderBy(e => e.EquipmentCode)
            .ToListAsync(ct);
        return rows.Select(ToSnapshot).ToList();
    }

    public async Task<IReadOnlyList<EquipmentSnapshot>> GetOwnedUnitsInCategoriesAsync(
        IReadOnlyCollection<Guid> categoryIds, CancellationToken ct)
    {
        if (categoryIds.Count == 0) return Array.Empty<EquipmentSnapshot>();
        var ids = categoryIds.Distinct().ToList();

        var rows = await _db.Equipment
            .Where(e => e.CategoryId != null && ids.Contains(e.CategoryId.Value)
                        && e.SourceType == VehicleSourceType.Own
                        && !e.IsDeleted)
            .OrderBy(e => e.EquipmentCode)
            .ToListAsync(ct);
        return rows.Select(ToSnapshot).ToList();
    }

    public async Task<IReadOnlyList<OrderCommitmentSnapshot>> GetOrderCommitmentsAsync(
        IReadOnlyCollection<Guid> equipmentIds, CancellationToken ct)
    {
        if (equipmentIds.Count == 0) return Array.Empty<OrderCommitmentSnapshot>();
        var ids = equipmentIds.Distinct().ToList();

        var rows = await (
            from l in _db.RentalOrderLines
            join o in _db.RentalOrders on l.RentalOrderId equals o.Id
            where l.EquipmentId != null && ids.Contains(l.EquipmentId.Value)
                  && !l.IsDeleted && !o.IsDeleted
                  && o.Status != RentalOrderStatus.Cancelled
                  && o.Status != RentalOrderStatus.Closed
            orderby o.OrderNumber, l.Id
            select new
            {
                LineId = l.Id,
                OrderId = o.Id,
                o.OrderNumber,
                o.Status,
                EquipmentId = l.EquipmentId!.Value,
                o.RentalStartDate,
                o.RentalEndDate,
                o.PlannedReturnDate
            }).ToListAsync(ct);

        return rows.Select(r => new OrderCommitmentSnapshot(
            r.LineId, r.OrderId, r.OrderNumber, r.Status, r.EquipmentId,
            AsUtc(r.RentalStartDate), AsUtc(r.RentalEndDate), AsUtc(r.PlannedReturnDate))).ToList();
    }

    public async Task<IReadOnlyList<MobilizationSnapshot>> GetOpenMobilizationsAsync(
        IReadOnlyCollection<Guid> equipmentIds, CancellationToken ct)
    {
        if (equipmentIds.Count == 0) return Array.Empty<MobilizationSnapshot>();
        var ids = equipmentIds.Distinct().ToList();

        var rows = await _db.Mobilizations
            .Where(m => ids.Contains(m.EquipmentId)
                        && m.Status == MobilizationStatus.Mobilized
                        && !m.IsDeleted)
            .OrderBy(m => m.MobilizationDate).ThenBy(m => m.Id)
            .ToListAsync(ct);

        return rows.Select(m => new MobilizationSnapshot(
            m.Id, m.EquipmentId, m.RentalOrderId,
            AsUtc(m.MobilizationDate), AsUtc(m.DemobilizationDate), m.Status)).ToList();
    }

    // ── P02 (EL-W02-02) ──────────────────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<EquipmentSnapshot>> GetFleetUnitsInCategoriesAsync(
        IReadOnlyCollection<Guid> categoryIds, CancellationToken ct)
    {
        if (categoryIds.Count == 0) return Array.Empty<EquipmentSnapshot>();
        var ids = categoryIds.Distinct().ToList();

        var rows = await _db.Equipment
            .Where(e => e.CategoryId != null && ids.Contains(e.CategoryId.Value) && e.IsActive && !e.IsDeleted)
            .OrderBy(e => e.EquipmentCode).ThenBy(e => e.Id)
            .ToListAsync(ct);
        return rows.Select(ToSnapshot).ToList();
    }

    public async Task<IReadOnlyList<SubRentalSnapshot>> GetSubRentalsForQuotationAsync(Guid quotationId, CancellationToken ct)
    {
        var orderIds = await _db.RentalOrders
            .Where(o => o.QuotationId == quotationId && !o.IsDeleted)
            .Select(o => o.Id)
            .ToListAsync(ct);

        var rows = await _db.SubRentalOrders
            .Where(s => !s.IsDeleted
                        && (s.LinkedQuotationId == quotationId
                            || (s.LinkedRentalOrderId != null && orderIds.Contains(s.LinkedRentalOrderId.Value))))
            .OrderBy(s => s.SubRentalOrderNumber).ThenBy(s => s.Id)
            .ToListAsync(ct);

        // One record, one entry — even if a future query path reaches it twice (EL-T08).
        return rows
            .GroupBy(s => s.Id).Select(g => g.First())
            .Select(s => new SubRentalSnapshot(
                s.Id, s.SubRentalOrderNumber, s.SupplierId, s.Status,
                AsUtc(s.RentalStartDate), AsUtc(s.RentalEndDate), AsUtc(s.ExpectedReturnDate), AsUtc(s.ActualReturnDate),
                s.LinkedQuotationId, s.LinkedSalesOrderId, s.LinkedRentalOrderId,
                s.EquipmentCategoryId, s.PlateNumber, s.DriverIncluded, s.Quantity))
            .ToList();
    }

    public async Task<IReadOnlyList<OwnershipShareSnapshot>> GetOwnershipSharesAsync(
        IReadOnlyCollection<Guid> equipmentIds, CancellationToken ct)
    {
        if (equipmentIds.Count == 0) return Array.Empty<OwnershipShareSnapshot>();
        var ids = equipmentIds.Distinct().ToList();

        var rows = await _db.OwnershipShares
            .Where(s => ids.Contains(s.EquipmentId) && !s.IsDeleted)
            .OrderBy(s => s.EquipmentId).ThenBy(s => s.PartyType).ThenBy(s => s.Id)
            .ToListAsync(ct);
        return rows.Select(s => new OwnershipShareSnapshot(s.EquipmentId, s.PartyType, s.SharePercentage)).ToList();
    }

    // ── P02 (EL-W02-04) ──────────────────────────────────────────────────────────────────────

    /// <summary>Same selection as the ERP Customer Statement (GetCustomerOutstandingQuery), plus unallocated receipts.</summary>
    public async Task<CustomerReceivables> GetCustomerReceivablesAsync(Guid customerId, CancellationToken ct)
    {
        var invoices = await _db.Invoices
            .Where(i => i.CustomerId == customerId && !i.IsDeleted && i.Status == InvoiceStatus.Confirmed)
            .OrderBy(i => i.InvoiceDate).ThenBy(i => i.Id)
            .ToListAsync(ct);
        var invoiceIds = invoices.Select(i => i.Id).ToList();

        // Receipts linked to these invoices (any payer, as the ERP query) + this customer's unallocated receipts.
        var payments = await _db.PaymentsReceived
            .Where(p => !p.IsDeleted
                        && ((p.InvoiceId != null && invoiceIds.Contains(p.InvoiceId.Value))
                            || (p.InvoiceId == null && p.CustomerId == customerId)))
            .OrderBy(p => p.Id)
            .ToListAsync(ct);

        // Credit notes linked to these invoices, or of this customer (unapplied / unlinked are shown separately).
        var credits = await _db.CreditNotes
            .Where(c => !c.IsDeleted
                        && ((c.InvoiceId != null && invoiceIds.Contains(c.InvoiceId.Value)) || c.CustomerId == customerId))
            .OrderBy(c => c.Id)
            .ToListAsync(ct);

        var currency = await _db.CompanySettings
            .Where(s => !s.IsDeleted)
            .OrderBy(s => s.Id)
            .Select(s => s.Currency)
            .FirstOrDefaultAsync(ct);

        return new CustomerReceivables(
            customerId,
            invoices.Select(i => new InvoiceSnapshot(i.Id, i.Status, AsUtc(i.InvoiceDate), AsUtc(i.DueDate), i.GrandTotal)).ToList(),
            payments.Select(p => new PaymentSnapshot(p.Id, p.CustomerId, p.InvoiceId, p.Amount)).ToList(),
            credits.Select(c => new CreditNoteSnapshot(c.Id, c.InvoiceId, c.Amount, c.Status, c.IsApplied)).ToList(),
            currency);
    }

    public async Task<IReadOnlyList<SubRentalRateSnapshot>> GetSubRentalRatesAsync(
        IReadOnlyCollection<Guid> subRentalIds, CancellationToken ct)
    {
        if (subRentalIds.Count == 0) return Array.Empty<SubRentalRateSnapshot>();
        var ids = subRentalIds.Distinct().ToList();
        var rows = await _db.SubRentalRates.Where(r => ids.Contains(r.Id)).ToListAsync(ct);
        return rows.OrderBy(r => r.Id).Select(r => new SubRentalRateSnapshot(r.Id, r.RateBasis, r.UnitRate, r.TaxPercent)).ToList();
    }

    // P04 (EL-W04-02)
    public async Task<OrderTermsSnapshot?> GetOrderTermsAsync(Guid orderId, CancellationToken ct)
    {
        var o = await _db.OrderTerms.Where(x => x.Id == orderId && !x.IsDeleted).FirstOrDefaultAsync(ct);
        if (o is null) return null;
        var lines = await _db.OrderTermLines
            .Where(l => l.RentalOrderId == orderId && !l.IsDeleted)
            .ToListAsync(ct);
        return new OrderTermsSnapshot(
            o.Id, o.OrderNumber, o.CustomerId, o.Status, o.RateBasis, o.RentalStartDate, o.RentalEndDate,
            o.CreatedDate, o.UpdatedDate,
            lines.OrderBy(l => l.SortOrder).ThenBy(l => l.Id)
                 .Select(l => new OrderTermLineSnapshot(l.Id, l.SortOrder, l.EquipmentId, l.Quantity, l.UnitRate, l.TaxPercent, l.Description))
                 .ToList());
    }

    public Task<string?> GetCompanyCurrencyAsync(CancellationToken ct)
        => _db.CompanySettings.Where(s => !s.IsDeleted).OrderBy(s => s.Id).Select(s => s.Currency).FirstOrDefaultAsync(ct);

    private static EquipmentSnapshot ToSnapshot(EquipmentRow e) => new(
        e.Id, e.EquipmentCode, e.Name, e.CategoryId, e.SourceType, e.Status, e.IsActive)
    {
        SourceSupplierId = e.SourceSupplierId,
        PlateNumber = e.PlateNumber
    };

    // PostgreSQL already returns UTC. SQL Server returns "Unspecified": EasyLift stores UTC, so mark it as UTC.
    private static DateTime AsUtc(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);

    private static DateTime? AsUtc(DateTime? d) => d is null ? null : AsUtc(d.Value);
}
