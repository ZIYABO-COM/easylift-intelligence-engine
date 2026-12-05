using EasyLift.Domain.Enums;

namespace EasyLift.Application.Features.Intelligence.Common;

// Read-only "snapshots" for the Intelligence preview (P01).
// They hold only the fields the preview needs.
// They are NOT EF entities, and they are never saved.

/// <summary>One quotation revision, with its lines.</summary>
public sealed record QuotationSnapshot(
    Guid Id,
    string QuotationNumber,
    int RevisionNumber,
    QuotationStatus Status,
    QuotationType QuotationType,
    Guid? OriginalQuotationId,
    Guid CustomerId,
    IReadOnlyList<QuotationLineSnapshot> Lines);

/// <summary>One quotation line. Charge lines (ChargeType set) are not equipment.</summary>
public sealed record QuotationLineSnapshot(
    Guid Id,
    int SortOrder,
    Guid? EquipmentId,
    decimal Quantity,
    string? ChargeType,
    string Description)
{
    public bool IsChargeLine => !string.IsNullOrWhiteSpace(ChargeType);

    // P02 (EL-W02-03) — optional, so the P01 constructor stays unchanged. Null = not set on the line.
    /// <summary>The line asks for a driver / operator.</summary>
    public bool? WithDriver { get; init; }
    /// <summary>The line asks for CICPA site access.</summary>
    public bool? WithCicpa { get; init; }
}

/// <summary>One equipment unit (crane, vehicle ...).</summary>
public sealed record EquipmentSnapshot(
    Guid Id,
    string EquipmentCode,
    string Name,
    Guid? CategoryId,
    VehicleSourceType SourceType,
    EquipmentStatus Status,
    bool IsActive)
{
    public bool IsOwned => SourceType == VehicleSourceType.Own;

    // ── P02 (EL-W02-02) — optional, so the P01 constructor stays unchanged ──
    /// <summary>Only for SourceType = Supplier: the supplier the vehicle belongs to.</summary>
    public Guid? SourceSupplierId { get; init; }
    /// <summary>Plate number, used only to recognise the same physical supplier vehicle.</summary>
    public string? PlateNumber { get; init; }

    public bool IsInvestor => SourceType == VehicleSourceType.Investor;
    public bool IsSupplierRecord => SourceType == VehicleSourceType.Supplier;
    /// <summary>Sponsor, C/O Sponsor, Muroor: no approved mapping yet (EL-D04) — visible, never counted.</summary>
    public bool IsUnsupportedClass => SourceType is VehicleSourceType.Sponsor or VehicleSourceType.COSponsor or VehicleSourceType.Muroor;
}

/// <summary>One rental order line that holds a unit (not Cancelled, not Closed).</summary>
public sealed record OrderCommitmentSnapshot(
    Guid OrderLineId,
    Guid OrderId,
    string OrderNumber,
    RentalOrderStatus OrderStatus,
    Guid EquipmentId,
    DateTime? RentalStartDateUtc,
    DateTime? RentalEndDateUtc,
    DateTime? PlannedReturnDateUtc);

/// <summary>One open mobilization (Status = Mobilized).</summary>
public sealed record MobilizationSnapshot(
    Guid Id,
    Guid EquipmentId,
    Guid? RentalOrderId,
    DateTime MobilizationDateUtc,
    DateTime? DemobilizationDateUtc,
    MobilizationStatus Status);

// ── P02 (EL-W02-02) ─────────────────────────────────────────────────────────────────────────────

/// <summary>One supplier sub-rental order (only the columns the reader may read: no money, no customer, no notes).</summary>
public sealed record SubRentalSnapshot(
    Guid Id,
    string SubRentalOrderNumber,
    Guid SupplierId,
    SubRentalOrderStatus Status,
    DateTime RentalStartDateUtc,
    DateTime? RentalEndDateUtc,
    DateTime? ExpectedReturnDateUtc,
    DateTime? ActualReturnDateUtc,
    Guid? LinkedQuotationId,
    Guid? LinkedSalesOrderId,
    Guid? LinkedRentalOrderId,
    Guid? EquipmentCategoryId,
    string? PlateNumber,
    bool DriverIncluded,
    decimal Quantity);

/// <summary>One ownership share of an investor unit (the party NAME is not read: identity stays hidden).</summary>
public sealed record OwnershipShareSnapshot(
    Guid EquipmentId,
    OwnershipSharePartyType PartyType,
    decimal SharePercentage);

// ── P02 (EL-W02-04): customer receivables for exposure (only the granted columns; no numbers, names or notes) ──

public sealed record InvoiceSnapshot(Guid Id, InvoiceStatus Status, DateTime InvoiceDateUtc, DateTime? DueDateUtc, decimal GrandTotal);

public sealed record PaymentSnapshot(Guid Id, Guid CustomerId, Guid? InvoiceId, decimal Amount);

public sealed record CreditNoteSnapshot(Guid Id, Guid? InvoiceId, decimal Amount, CreditNoteStatus Status, bool IsApplied);

/// <summary>
/// The receivables of ONE customer, read in the preview snapshot: confirmed invoices, the receipts linked to them or
/// to the customer, the credit notes of the customer, and the company currency (null = no setting found).
/// </summary>
public sealed record CustomerReceivables(
    Guid CustomerId,
    IReadOnlyList<InvoiceSnapshot> Invoices,
    IReadOnlyList<PaymentSnapshot> Payments,
    IReadOnlyList<CreditNoteSnapshot> CreditNotes,
    string? CompanyCurrency);

// ── P02 (EL-W02-04): supplier rate of a sub-rental (read only for callers allowed to see costs) ──

public sealed record SubRentalRateSnapshot(Guid Id, RateBasis RateBasis, decimal UnitRate, decimal TaxPercent);
