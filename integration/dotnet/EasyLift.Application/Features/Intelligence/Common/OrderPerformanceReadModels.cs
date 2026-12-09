using EasyLift.Domain.Enums;

namespace EasyLift.Application.Features.Intelligence.Common;

// P04 (EL-W04-02): read-only snapshots for the order-performance assessment. Not EF entities; never saved.

/// <summary>The current terms of one rental order (EL-D08 fallback: current known terms, no term history exists).</summary>
public sealed record OrderTermsSnapshot(
    Guid Id,
    string OrderNumber,
    Guid CustomerId,
    RentalOrderStatus Status,
    RateBasis RateBasis,
    DateTime? RentalStartDateUtc,
    DateTime? RentalEndDateUtc,
    DateTime CreatedDateUtc,
    DateTime? UpdatedDateUtc,
    IReadOnlyList<OrderTermLineSnapshot> Lines)
{
    /// <summary>The order stamp for 409 handling: last change time, else creation time (contract §2).</summary>
    public DateTime StampUtc => DateTime.SpecifyKind(UpdatedDateUtc ?? CreatedDateUtc, DateTimeKind.Utc);
}

/// <summary>One order line. Rate and tax are read for the line-copy proof (contract §3a); they leave .NET only in field scope.</summary>
public sealed record OrderTermLineSnapshot(
    Guid Id,
    int SortOrder,
    Guid? EquipmentId,
    decimal Quantity,
    decimal UnitRate,
    decimal TaxPercent,
    string Description);

// ── P04 (EL-W04-03): reconciliation sources, granted columns only ──

/// <summary>A mobilization of one of the order's units (linked to this order, another order, or none).</summary>
public sealed record OrderDeploymentSnapshot(
    Guid Id, Guid EquipmentId, Guid? RentalOrderId, DateTime MobilizationDateUtc, DateTime? DemobilizationDateUtc);

/// <summary>A timesheet of one of those mobilizations (period and status only — no hours, rates or notes).</summary>
public sealed record OrderWorkSnapshot(Guid Id, Guid MobilizationId, int PeriodMonth, int PeriodYear, TimesheetStatus Status);

/// <summary>One invoice line, typed values only (for the §3a line-copy proof). Description / plate text is never read.</summary>
public sealed record OrderInvoiceLineSnapshot(int SortOrder, decimal Quantity, decimal UnitRate, decimal TaxPercent);

/// <summary>An invoice that may cover the order: of this order, of one of its timesheets, or of the same customer in the window.</summary>
public sealed record OrderInvoiceSnapshot(
    Guid Id, Guid CustomerId, InvoiceStatus Status, InvoiceSourceType SourceType, Guid? SourceId,
    DateTime? RentalStartDateUtc, DateTime? RentalEndDateUtc, decimal GrandTotal,
    IReadOnlyList<OrderInvoiceLineSnapshot> Lines);

public sealed record OrderSourcesSnapshot(
    IReadOnlyList<OrderDeploymentSnapshot> Deployments,
    IReadOnlyList<OrderWorkSnapshot> Work,
    IReadOnlyList<OrderInvoiceSnapshot> Invoices,
    bool InvoicesComplete);

// ── P04 (EL-W04-04): economics, read ONLY when the caller's field scope allows it (contract section 7) ──

/// <summary>A sub-rental linked to this order (LinkedRentalOrderId).</summary>
public sealed record OrderSubRentalSnapshot(Guid Id);

/// <summary>A vendor bill of one of those sub-rentals. Status is the ERP text (Draft | Confirmed | PartiallyPaid | Paid | ...).</summary>
public sealed record OrderVendorBillSnapshot(Guid Id, Guid SubRentalOrderId, decimal Amount, string Status);

/// <summary>
/// Collections are aggregated PER INVOICE in the database before anything is joined (EL-M14), so a payment and a
/// credit on the same invoice are never multiplied. Empty when amounts are not in scope; cost lists empty when costs
/// are not in scope.
/// </summary>
public sealed record OrderEconomicsSnapshot(
    IReadOnlyDictionary<Guid, decimal> PaidByInvoice,
    IReadOnlyDictionary<Guid, decimal> CreditsAppliedByInvoice,
    IReadOnlyList<OrderSubRentalSnapshot> SubRentals,
    IReadOnlyList<OrderVendorBillSnapshot> VendorBills,
    IReadOnlyList<Guid> OwnedUnits)
{
    public static readonly OrderEconomicsSnapshot None = new(
        new Dictionary<Guid, decimal>(), new Dictionary<Guid, decimal>(),
        Array.Empty<OrderSubRentalSnapshot>(), Array.Empty<OrderVendorBillSnapshot>(), Array.Empty<Guid>());
}
