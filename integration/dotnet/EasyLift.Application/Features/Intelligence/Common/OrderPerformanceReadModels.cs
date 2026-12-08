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
