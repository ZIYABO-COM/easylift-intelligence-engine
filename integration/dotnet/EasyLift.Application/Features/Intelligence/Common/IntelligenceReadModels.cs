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