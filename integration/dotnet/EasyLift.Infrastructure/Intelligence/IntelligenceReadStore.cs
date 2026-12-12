using System.Data;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EasyLift.Infrastructure.Intelligence;

/// <summary>
/// Reads the data for the Intelligence preview, using ONLY the read-only
/// IntelligenceReadDbContext. Never uses EasyLiftDbContext. Never saves.
/// </summary>
public sealed class IntelligenceReadStore : IIntelligenceReadStore, IIntelligenceSupplyReadStore, IIntelligenceFinanceReadStore, IIntelligenceOrderReadStore,
    IIntelligenceExtensionReadStore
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

    // P04 (EL-W04-03). Bounded: at most MaxOrderInvoices invoices; more = incomplete (the request fails with 503).
    public const int MaxOrderInvoices = 500;

    public async Task<OrderSourcesSnapshot> GetOrderSourcesAsync(OrderTermsSnapshot order, DateTime fromUtc, DateTime toUtc, CancellationToken ct)
    {
        var units = order.Lines.Where(l => l.EquipmentId is not null).Select(l => l.EquipmentId!.Value).Distinct().ToList();

        var mobilizations = units.Count == 0
            ? new List<MobilizationRow>()
            : await _db.Mobilizations
                .Where(m => units.Contains(m.EquipmentId) && !m.IsDeleted
                            && m.MobilizationDate < toUtc
                            && (m.DemobilizationDate == null || m.DemobilizationDate > fromUtc))
                .ToListAsync(ct);
        var mobIds = mobilizations.Select(m => m.Id).ToList();

        var timesheets = mobIds.Count == 0
            ? new List<TimesheetRow>()
            : await _db.Timesheets.Where(t => mobIds.Contains(t.MobilizationId) && !t.IsDeleted).ToListAsync(ct);
        var sheetIds = timesheets.Select(t => (Guid?)t.Id).ToList();

        var orderId = order.Id;
        var customerId = order.CustomerId;
        var invoices = await _db.OrderInvoices
            .Where(i => !i.IsDeleted && (
                (i.SourceType == InvoiceSourceType.RentalOrder && i.SourceId == orderId)
                || (i.SourceType == InvoiceSourceType.Timesheet && sheetIds.Contains(i.SourceId))
                || (i.CustomerId == customerId && i.Status != InvoiceStatus.Cancelled
                    && i.SourceType != InvoiceSourceType.Timesheet
                    && i.RentalStartDate != null && i.RentalStartDate < toUtc
                    && (i.RentalEndDate == null || i.RentalEndDate >= fromUtc))))
            .OrderBy(i => i.Id)
            .Take(MaxOrderInvoices + 1)
            .ToListAsync(ct);
        var complete = invoices.Count <= MaxOrderInvoices;
        if (!complete) invoices = invoices.Take(MaxOrderInvoices).ToList();

        var invoiceIds = invoices.Select(i => i.Id).ToList();
        var lines = invoiceIds.Count == 0
            ? new List<InvoiceLineRow>()
            : await _db.InvoiceLines.Where(l => invoiceIds.Contains(l.InvoiceId) && !l.IsDeleted).ToListAsync(ct);
        var linesByInvoice = lines.ToLookup(l => l.InvoiceId);

        return new OrderSourcesSnapshot(
            mobilizations.OrderBy(m => m.Id)
                .Select(m => new OrderDeploymentSnapshot(m.Id, m.EquipmentId, m.RentalOrderId, m.MobilizationDate, m.DemobilizationDate))
                .ToList(),
            timesheets.OrderBy(t => t.Id)
                .Select(t => new OrderWorkSnapshot(t.Id, t.MobilizationId, t.PeriodMonth, t.PeriodYear, t.Status))
                .ToList(),
            invoices.Select(i => new OrderInvoiceSnapshot(
                    i.Id, i.CustomerId, i.Status, i.SourceType, i.SourceId, i.RentalStartDate, i.RentalEndDate, i.GrandTotal,
                    linesByInvoice[i.Id].OrderBy(l => l.SortOrder).ThenBy(l => l.Id)
                        .Select(l => new OrderInvoiceLineSnapshot(l.SortOrder, l.Quantity, l.UnitRate, l.TaxPercent)).ToList()))
                .ToList(),
            complete);
    }

    // P04 (EL-W04-04)
    public async Task<OrderEconomicsSnapshot> GetOrderEconomicsAsync(
        OrderTermsSnapshot order, IReadOnlyCollection<Guid> invoiceIds, bool amounts, bool costs, CancellationToken ct)
    {
        IReadOnlyDictionary<Guid, decimal> paid = new Dictionary<Guid, decimal>();
        IReadOnlyDictionary<Guid, decimal> credits = new Dictionary<Guid, decimal>();
        if (amounts && invoiceIds.Count > 0)
        {
            var ids = invoiceIds.Distinct().Select(i => (Guid?)i).ToList();
            // Aggregated per invoice IN the database, each source separately (EL-M14: never join payments to credits).
            paid = (await _db.PaymentsReceived
                    .Where(p => !p.IsDeleted && ids.Contains(p.InvoiceId))
                    .GroupBy(p => p.InvoiceId!.Value)
                    .Select(g => new { Invoice = g.Key, Total = g.Sum(p => p.Amount) })
                    .ToListAsync(ct))
                .ToDictionary(x => x.Invoice, x => x.Total);
            credits = (await _db.CreditNotes
                    .Where(c => !c.IsDeleted && c.Status == CreditNoteStatus.Confirmed && c.IsApplied && ids.Contains(c.InvoiceId))
                    .GroupBy(c => c.InvoiceId!.Value)
                    .Select(g => new { Invoice = g.Key, Total = g.Sum(c => c.Amount) })
                    .ToListAsync(ct))
                .ToDictionary(x => x.Invoice, x => x.Total);
        }

        if (!costs)
            return new OrderEconomicsSnapshot(paid, credits, Array.Empty<OrderSubRentalSnapshot>(), Array.Empty<OrderVendorBillSnapshot>(), Array.Empty<Guid>());

        var orderId = order.Id;
        var subRentals = await _db.SubRentalOrders
            .Where(r => r.LinkedRentalOrderId == orderId && !r.IsDeleted)
            .OrderBy(r => r.Id)
            .Select(r => r.Id)
            .ToListAsync(ct);
        var srIds = subRentals.Select(i => (Guid?)i).ToList();
        var bills = srIds.Count == 0
            ? new List<VendorBillRow>()
            : await _db.VendorBills.Where(b => !b.IsDeleted && srIds.Contains(b.SubRentalOrderId)).OrderBy(b => b.Id).ToListAsync(ct);
        var units = order.Lines.Where(l => l.EquipmentId is not null).Select(l => l.EquipmentId!.Value).Distinct().ToList();
        var owned = units.Count == 0
            ? new List<Guid>()
            : await _db.Equipment.Where(e => units.Contains(e.Id) && e.SourceType == VehicleSourceType.Own).Select(e => e.Id).ToListAsync(ct);

        return new OrderEconomicsSnapshot(
            paid, credits,
            subRentals.Select(id => new OrderSubRentalSnapshot(id)).ToList(),
            bills.Select(b => new OrderVendorBillSnapshot(b.Id, b.SubRentalOrderId!.Value, b.Amount, b.Status)).ToList(),
            owned.OrderBy(i => i).ToList());
    }

    // ── P05 (EL-W05-03): order extension. Columns already granted to the reader (P01 / P02); nothing is written. ──

    public async Task<DateTime?> GetPlannedReturnDateAsync(Guid orderId, CancellationToken ct)
    {
        var planned = await _db.RentalOrders
            .Where(o => o.Id == orderId && !o.IsDeleted)
            .Select(o => o.PlannedReturnDate)
            .FirstOrDefaultAsync(ct);
        return AsUtc(planned);
    }

    public async Task<IReadOnlyList<MobilizationSnapshot>> GetCompletedMobilizationsAsync(
        IReadOnlyCollection<Guid> equipmentIds, IReadOnlyCollection<Guid> orderIds, CancellationToken ct)
    {
        if (equipmentIds.Count == 0 || orderIds.Count == 0) return Array.Empty<MobilizationSnapshot>();
        var units = equipmentIds.Distinct().ToList();
        var orders = orderIds.Distinct().Select(i => (Guid?)i).ToList();

        var rows = await _db.Mobilizations
            .Where(m => units.Contains(m.EquipmentId) && orders.Contains(m.RentalOrderId) && !m.IsDeleted
                        && (m.Status == MobilizationStatus.Demobilized || m.Status == MobilizationStatus.ReturnedToSupplier))
            .OrderBy(m => m.MobilizationDate).ThenBy(m => m.Id)
            .ToListAsync(ct);
        return rows.Select(m => new MobilizationSnapshot(
            m.Id, m.EquipmentId, m.RentalOrderId, AsUtc(m.MobilizationDate), AsUtc(m.DemobilizationDate), m.Status)).ToList();
    }

    public async Task<IReadOnlyList<MobilizationSnapshot>> GetOrderMobilizationsAsync(
        Guid orderId, IReadOnlyCollection<Guid> equipmentIds, CancellationToken ct)
    {
        if (equipmentIds.Count == 0) return Array.Empty<MobilizationSnapshot>();
        var units = equipmentIds.Distinct().ToList();

        var rows = await _db.Mobilizations
            .Where(m => m.RentalOrderId == orderId && units.Contains(m.EquipmentId) && !m.IsDeleted)
            .OrderBy(m => m.MobilizationDate).ThenBy(m => m.Id)
            .ToListAsync(ct);
        return rows.Select(m => new MobilizationSnapshot(
            m.Id, m.EquipmentId, m.RentalOrderId, AsUtc(m.MobilizationDate), AsUtc(m.DemobilizationDate), m.Status)).ToList();
    }

    public async Task<IReadOnlyList<SubRentalSnapshot>> GetSubRentalsForRentalOrderAsync(Guid orderId, CancellationToken ct)
    {
        var rows = await _db.SubRentalOrders
            .Where(s => s.LinkedRentalOrderId == orderId && !s.IsDeleted)
            .OrderBy(s => s.SubRentalOrderNumber).ThenBy(s => s.Id)
            .ToListAsync(ct);
        return rows.Select(s => new SubRentalSnapshot(
                s.Id, s.SubRentalOrderNumber, s.SupplierId, s.Status,
                AsUtc(s.RentalStartDate), AsUtc(s.RentalEndDate), AsUtc(s.ExpectedReturnDate), AsUtc(s.ActualReturnDate),
                s.LinkedQuotationId, s.LinkedSalesOrderId, s.LinkedRentalOrderId,
                s.EquipmentCategoryId, s.PlateNumber, s.DriverIncluded, s.Quantity))
            .ToList();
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
