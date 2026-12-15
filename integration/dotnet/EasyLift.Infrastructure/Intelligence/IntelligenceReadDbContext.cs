using EasyLift.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EasyLift.Infrastructure.Intelligence;

/// <summary>
/// A small, separate, READ-ONLY EF Core context for the Intelligence preview (P01).
/// - Maps only the columns the preview needs, from 7 tables.
/// - Uses its own connection string (ConnectionStrings:IntelligenceReader),
///   which logs in as the read-only database user.
/// - No change tracking, and saving is blocked in code.
/// It shares nothing with EasyLiftDbContext and has no migrations.
/// </summary>
public sealed class IntelligenceReadDbContext : DbContext
{
    public IntelligenceReadDbContext(DbContextOptions<IntelligenceReadDbContext> options) : base(options)
    {
        ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
        ChangeTracker.AutoDetectChangesEnabled = false;
    }

    internal DbSet<QuotationRow> Quotations => Set<QuotationRow>();
    internal DbSet<QuotationLineRow> QuotationLines => Set<QuotationLineRow>();
    internal DbSet<EquipmentRow> Equipment => Set<EquipmentRow>();
    internal DbSet<RentalOrderRow> RentalOrders => Set<RentalOrderRow>();
    internal DbSet<RentalOrderLineRow> RentalOrderLines => Set<RentalOrderLineRow>();
    internal DbSet<MobilizationRow> Mobilizations => Set<MobilizationRow>();
    internal DbSet<SubRentalOrderRow> SubRentalOrders => Set<SubRentalOrderRow>();
    internal DbSet<OwnershipShareRow> OwnershipShares => Set<OwnershipShareRow>();
    internal DbSet<InvoiceRow> Invoices => Set<InvoiceRow>();
    internal DbSet<PaymentReceivedRow> PaymentsReceived => Set<PaymentReceivedRow>();
    internal DbSet<CreditNoteRow> CreditNotes => Set<CreditNoteRow>();
    internal DbSet<CompanySettingsRow> CompanySettings => Set<CompanySettingsRow>();
    internal DbSet<SubRentalRateRow> SubRentalRates => Set<SubRentalRateRow>();
    internal DbSet<OrderTermsRow> OrderTerms => Set<OrderTermsRow>();            // P04
    internal DbSet<OrderTermLineRow> OrderTermLines => Set<OrderTermLineRow>();  // P04
    internal DbSet<TimesheetRow> Timesheets => Set<TimesheetRow>();                // P04 Step 3
    internal DbSet<OrderInvoiceRow> OrderInvoices => Set<OrderInvoiceRow>();       // P04 Step 3
    internal DbSet<InvoiceLineRow> InvoiceLines => Set<InvoiceLineRow>();          // P04 Step 3
    internal DbSet<VendorBillRow> VendorBills => Set<VendorBillRow>();             // P04 Step 4
    internal DbSet<QueueQuotationRow> QueueQuotations => Set<QueueQuotationRow>();  // P06 Step 3

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<QuotationRow>(e => { e.ToTable("Quotations"); e.HasKey(x => x.Id); });
        modelBuilder.Entity<QuotationLineRow>(e =>
        {
            e.ToTable("QuotationLines");
            e.HasKey(x => x.Id);
            e.Property(x => x.Quantity).HasPrecision(18, 2);
        });
        modelBuilder.Entity<EquipmentRow>(e => { e.ToTable("Equipment"); e.HasKey(x => x.Id); });
        modelBuilder.Entity<RentalOrderRow>(e => { e.ToTable("RentalOrders"); e.HasKey(x => x.Id); });
        modelBuilder.Entity<RentalOrderLineRow>(e => { e.ToTable("RentalOrderLines"); e.HasKey(x => x.Id); });
        modelBuilder.Entity<MobilizationRow>(e => { e.ToTable("Mobilizations"); e.HasKey(x => x.Id); });
        // P02 (EL-W02-02): ONLY the granted columns are mapped, so EF never selects a column the reader may not read.
        modelBuilder.Entity<SubRentalOrderRow>(e =>
        {
            e.ToTable("SubRentalOrders");
            e.HasKey(x => x.Id);
            e.Property(x => x.Quantity).HasPrecision(18, 2);
        });
        modelBuilder.Entity<OwnershipShareRow>(e =>
        {
            e.ToTable("EquipmentOwnershipShares");
            e.HasKey(x => x.Id);
            e.Property(x => x.SharePercentage).HasPrecision(18, 4);
        });
        // P02 (EL-W02-04): finance, granted columns only (no numbers, names, notes, terms, bank data).
        modelBuilder.Entity<InvoiceRow>(e =>
        {
            e.ToTable("Invoices");
            e.HasKey(x => x.Id);
            e.Property(x => x.GrandTotal).HasPrecision(18, 2);
        });
        modelBuilder.Entity<PaymentReceivedRow>(e =>
        {
            e.ToTable("PaymentsReceived");
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(18, 2);
        });
        modelBuilder.Entity<CreditNoteRow>(e =>
        {
            e.ToTable("CreditNotes");
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(18, 2);
        });
        modelBuilder.Entity<CompanySettingsRow>(e => { e.ToTable("CompanySettings"); e.HasKey(x => x.Id); });
        // P02 (EL-W02-04): the supplier rate columns are a SEPARATE, keyless read of SubRentalOrders, so the normal
        // sub-rental read never selects money; this one runs only for callers allowed to see costs.
        modelBuilder.Entity<SubRentalRateRow>(e =>
        {
            e.HasNoKey();
            e.ToView("SubRentalOrders");
            e.Property(x => x.UnitRate).HasPrecision(18, 2);
            e.Property(x => x.TaxPercent).HasPrecision(18, 2);
        });
        // P04 (EL-W04-02): order terms are SEPARATE keyless reads of RentalOrders / RentalOrderLines, so the P01 / P02
        // order reads (RentalOrderRow, RentalOrderLineRow) select exactly the same columns as before.
        modelBuilder.Entity<OrderTermsRow>(e => { e.HasNoKey(); e.ToView("RentalOrders"); });
        modelBuilder.Entity<OrderTermLineRow>(e =>
        {
            e.HasNoKey();
            e.ToView("RentalOrderLines");
            e.Property(x => x.Quantity).HasPrecision(18, 2);
            e.Property(x => x.UnitRate).HasPrecision(18, 2);
            e.Property(x => x.TaxPercent).HasPrecision(18, 2);
        });
        // P04 (EL-W04-03): reconciliation sources. Invoices are read through a SEPARATE keyless row, so the P02
        // exposure read (InvoiceRow) selects exactly the same columns as before.
        modelBuilder.Entity<TimesheetRow>(e => { e.HasNoKey(); e.ToView("Timesheets"); });
        modelBuilder.Entity<OrderInvoiceRow>(e =>
        {
            e.HasNoKey();
            e.ToView("Invoices");
            e.Property(x => x.GrandTotal).HasPrecision(18, 2);
        });
        modelBuilder.Entity<InvoiceLineRow>(e =>
        {
            e.HasNoKey();
            e.ToView("InvoiceLines");
            e.Property(x => x.Quantity).HasPrecision(18, 2);
            e.Property(x => x.UnitRate).HasPrecision(18, 2);
            e.Property(x => x.TaxPercent).HasPrecision(18, 2);
        });
        // P04 (EL-W04-04): vendor bills, granted columns only (no bill number, supplier, dates or notes).
        modelBuilder.Entity<VendorBillRow>(e =>
        {
            e.HasNoKey();
            e.ToView("VendorBills");
            e.Property(x => x.Amount).HasPrecision(18, 2);
        });
        // P06 (EL-W06-03): queue candidate read of Quotations as a SEPARATE keyless row (adds ValidUntil), so the P01 / P02
        // quotation read (QuotationRow) selects exactly the same columns as before.
        modelBuilder.Entity<QueueQuotationRow>(e => { e.HasNoKey(); e.ToView("Quotations"); });
    }

    // Saving is never allowed in this context (the database user cannot write either).
    public override int SaveChanges(bool acceptAllChangesOnSuccess) => throw ReadOnly();

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        => throw ReadOnly();

    private static InvalidOperationException ReadOnly()
        => new("IntelligenceReadDbContext is read-only. Saving is not allowed.");
}

// ── Read rows: only the columns the preview needs. Not the ERP entities. ──

internal sealed class QuotationRow
{
    public Guid Id { get; set; }
    public string QuotationNumber { get; set; } = string.Empty;
    public int RevisionNumber { get; set; }
    public QuotationStatus Status { get; set; }
    public QuotationType QuotationType { get; set; }
    public Guid? OriginalQuotationId { get; set; }
    public Guid CustomerId { get; set; }
    public bool IsDeleted { get; set; }
}

internal sealed class QuotationLineRow
{
    public Guid Id { get; set; }
    public Guid QuotationId { get; set; }
    public int SortOrder { get; set; }
    public Guid? EquipmentId { get; set; }
    public decimal Quantity { get; set; }
    public string? ChargeType { get; set; }
    public string Description { get; set; } = string.Empty;
    public bool IsDeleted { get; set; }
    public bool? WithDriver { get; set; }   // P02
    public bool? WithCICPA { get; set; }    // P02 (column name as in EasyLift)
}

internal sealed class EquipmentRow
{
    public Guid Id { get; set; }
    public string EquipmentCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid? CategoryId { get; set; }
    public VehicleSourceType SourceType { get; set; }
    public EquipmentStatus Status { get; set; }
    public bool IsActive { get; set; }
    public bool IsDeleted { get; set; }
    public Guid? SourceSupplierId { get; set; }   // P02
    public string? PlateNumber { get; set; }      // P02
}

internal sealed class RentalOrderRow
{
    public Guid Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public RentalOrderStatus Status { get; set; }
    public DateTime? RentalStartDate { get; set; }
    public DateTime? RentalEndDate { get; set; }
    public DateTime? PlannedReturnDate { get; set; }
    public bool IsDeleted { get; set; }
    public Guid? QuotationId { get; set; }        // P02: order created from a quotation
}

internal sealed class RentalOrderLineRow
{
    public Guid Id { get; set; }
    public Guid RentalOrderId { get; set; }
    public Guid? EquipmentId { get; set; }
    public bool IsDeleted { get; set; }
}

internal sealed class MobilizationRow
{
    public Guid Id { get; set; }
    public Guid EquipmentId { get; set; }
    public Guid? RentalOrderId { get; set; }
    public DateTime MobilizationDate { get; set; }
    public DateTime? DemobilizationDate { get; set; }
    public MobilizationStatus Status { get; set; }
    public bool IsDeleted { get; set; }
}

// ── P02 (EL-W02-02): granted columns only (no UnitRate, TaxPercent, GrandTotal, RateBasis, customer, notes) ──

internal sealed class SubRentalOrderRow
{
    public Guid Id { get; set; }
    public string SubRentalOrderNumber { get; set; } = string.Empty;
    public Guid SupplierId { get; set; }
    public SubRentalOrderStatus Status { get; set; }
    public DateTime RentalStartDate { get; set; }
    public DateTime? RentalEndDate { get; set; }
    public DateTime? ExpectedReturnDate { get; set; }
    public DateTime? ActualReturnDate { get; set; }
    public Guid? LinkedQuotationId { get; set; }
    public Guid? LinkedSalesOrderId { get; set; }
    public Guid? LinkedRentalOrderId { get; set; }
    public Guid? EquipmentCategoryId { get; set; }
    public string? PlateNumber { get; set; }
    public bool DriverIncluded { get; set; }
    public decimal Quantity { get; set; }
    public bool IsDeleted { get; set; }
}

internal sealed class OwnershipShareRow
{
    public Guid Id { get; set; }
    public Guid EquipmentId { get; set; }
    public OwnershipSharePartyType PartyType { get; set; }
    public decimal SharePercentage { get; set; }
    public bool IsDeleted { get; set; }
}

// ── P02 (EL-W02-04): finance rows, granted columns only ──

internal sealed class InvoiceRow
{
    public Guid Id { get; set; }
    public Guid CustomerId { get; set; }
    public InvoiceStatus Status { get; set; }
    public DateTime InvoiceDate { get; set; }
    public DateTime? DueDate { get; set; }
    public decimal GrandTotal { get; set; }
    public bool IsDeleted { get; set; }
}

internal sealed class PaymentReceivedRow
{
    public Guid Id { get; set; }
    public Guid CustomerId { get; set; }
    public Guid? InvoiceId { get; set; }
    public decimal Amount { get; set; }
    public bool IsDeleted { get; set; }
}

internal sealed class CreditNoteRow
{
    public Guid Id { get; set; }
    public Guid CustomerId { get; set; }
    public Guid? InvoiceId { get; set; }
    public decimal Amount { get; set; }
    public CreditNoteStatus Status { get; set; }
    public bool IsApplied { get; set; }
    public bool IsDeleted { get; set; }
}

internal sealed class CompanySettingsRow
{
    public Guid Id { get; set; }
    public string? Currency { get; set; }
    public bool IsDeleted { get; set; }
}

internal sealed class SubRentalRateRow
{
    public Guid Id { get; set; }
    public RateBasis RateBasis { get; set; }
    public decimal UnitRate { get; set; }
    public decimal TaxPercent { get; set; }
}

// ── P04 (EL-W04-02): order terms, granted columns only (no notes, terms text, totals or site) ──

internal sealed class OrderTermsRow
{
    public Guid Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public Guid CustomerId { get; set; }
    public RentalOrderStatus Status { get; set; }
    public RateBasis RateBasis { get; set; }
    public DateTime? RentalStartDate { get; set; }
    public DateTime? RentalEndDate { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime? UpdatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

internal sealed class OrderTermLineRow
{
    public Guid Id { get; set; }
    public Guid RentalOrderId { get; set; }
    public int SortOrder { get; set; }
    public Guid? EquipmentId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitRate { get; set; }
    public decimal TaxPercent { get; set; }
    public string Description { get; set; } = string.Empty;
    public bool IsDeleted { get; set; }
}

// ── P04 (EL-W04-03): reconciliation sources, granted columns only ──

internal sealed class TimesheetRow
{
    public Guid Id { get; set; }
    public Guid MobilizationId { get; set; }
    public int PeriodMonth { get; set; }
    public int PeriodYear { get; set; }
    public TimesheetStatus Status { get; set; }
    public bool IsDeleted { get; set; }
}

internal sealed class OrderInvoiceRow
{
    public Guid Id { get; set; }
    public Guid CustomerId { get; set; }
    public InvoiceStatus Status { get; set; }
    public InvoiceSourceType SourceType { get; set; }
    public Guid? SourceId { get; set; }
    public DateTime? RentalStartDate { get; set; }
    public DateTime? RentalEndDate { get; set; }
    public decimal GrandTotal { get; set; }
    public bool IsDeleted { get; set; }
}

internal sealed class InvoiceLineRow
{
    public Guid Id { get; set; }
    public Guid InvoiceId { get; set; }
    public int SortOrder { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitRate { get; set; }
    public decimal TaxPercent { get; set; }
    public bool IsDeleted { get; set; }
}

// ── P04 (EL-W04-04) ──

internal sealed class VendorBillRow
{
    public Guid Id { get; set; }
    public Guid? SubRentalOrderId { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = string.Empty;
    public bool IsDeleted { get; set; }
}

// ── P06 (EL-W06-03): portfolio-queue candidate row (keys, status, chain link, Valid Until; no customer, no amounts) ──

internal sealed class QueueQuotationRow
{
    public Guid Id { get; set; }
    public string QuotationNumber { get; set; } = string.Empty;
    public int RevisionNumber { get; set; }
    public QuotationStatus Status { get; set; }
    public QuotationType QuotationType { get; set; }
    public Guid? OriginalQuotationId { get; set; }
    public DateTime? ValidUntil { get; set; }
    public bool IsDeleted { get; set; }
}
