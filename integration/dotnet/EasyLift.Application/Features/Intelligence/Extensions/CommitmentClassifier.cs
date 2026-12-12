using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Domain.Enums;

namespace EasyLift.Application.Features.Intelligence.Extensions;

/// <summary>One other commitment of a unit, with its hold class (contract §3.4). Interval ends are exclusive; null = open.</summary>
public sealed record ExtensionCommitment(
    Guid SourceId,                 // order line Id or mobilization Id
    Guid EquipmentId,
    string Kind,                   // rental_order | mobilization
    string HoldClass,              // confirmed | provisional | release_unverified
    DateOnly? Start,
    DateOnly? EndExclusive,
    Guid? OrderId,                 // the other order (rental_order kind, or a mobilization linked to one)
    string? OrderNumber);

/// <summary>
/// P05 (EL-W05-03, contract §3.4 rev 1.1): turns the P01 commitment reads into hold classes. The commitment window is
/// the accepted P01 window, unchanged: start day inclusive; the end day (RentalEndDate, else PlannedReturnDate, else
/// DemobilizationDate) is the handover day, free from that day. Lines and mobilizations of the order being extended
/// are not commitments.
/// A Returned / FinalBilling order is released ONLY on release evidence (EL-W05-02 review §4): the unit is Available;
/// or a mobilization of the unit linked to that order is Demobilized / ReturnedToSupplier on or before the additional
/// window start; or a mobilization of the unit linked to THIS order started on or after that order's end. An expired
/// period alone is never release evidence.
/// </summary>
public static class CommitmentClassifier
{
    public static IReadOnlyList<ExtensionCommitment> Classify(
        Guid thisOrderId,
        DateOnly windowStart,
        DateOnly assessmentDate,
        IReadOnlyDictionary<Guid, EquipmentSnapshot> units,
        IReadOnlyList<OrderCommitmentSnapshot> orderCommitments,
        IReadOnlyList<MobilizationSnapshot> openMobilizations,
        IReadOnlyList<MobilizationSnapshot> completedMobilizations,
        IReadOnlyList<MobilizationSnapshot> thisOrderMobilizations)
    {
        var result = new List<ExtensionCommitment>();

        foreach (var c in orderCommitments.Where(c => c.OrderId != thisOrderId)
                     .OrderBy(c => c.OrderNumber, StringComparer.Ordinal).ThenBy(c => c.OrderLineId))
        {
            DateOnly? start = c.RentalStartDateUtc is DateTime s ? OwnedFleetProjectionBuilder.BusinessDate(s) : null;
            var endUtc = c.RentalEndDateUtc ?? c.PlannedReturnDateUtc;
            DateOnly? end = endUtc is DateTime e ? OwnedFleetProjectionBuilder.BusinessDate(e) : null;

            string? hold;
            DateOnly? holdEnd = end;
            switch (c.OrderStatus)
            {
                case RentalOrderStatus.Draft:
                    hold = "provisional";
                    break;
                case RentalOrderStatus.Returned or RentalOrderStatus.FinalBilling:
                    if (IsReleased(c, end, windowStart, units, completedMobilizations, thisOrderMobilizations)) continue;
                    (hold, holdEnd) = ("release_unverified", null);
                    break;
                case RentalOrderStatus.Closed or RentalOrderStatus.Cancelled:
                    continue;                                   // not read by P01; ignored if present
                default:
                    (hold, holdEnd) = Active(start, end, windowStart, assessmentDate);
                    break;
            }
            if (start is not null && holdEnd is not null && start.Value >= holdEnd.Value) continue;   // empty window
            result.Add(new ExtensionCommitment(c.OrderLineId, c.EquipmentId, "rental_order", hold, start, holdEnd,
                c.OrderId, c.OrderNumber));
        }

        foreach (var m in openMobilizations.Where(m => m.RentalOrderId != thisOrderId && m.Status == MobilizationStatus.Mobilized)
                     .OrderBy(m => m.MobilizationDateUtc).ThenBy(m => m.Id))
        {
            DateOnly start = OwnedFleetProjectionBuilder.BusinessDate(m.MobilizationDateUtc);
            DateOnly? end = m.DemobilizationDateUtc is DateTime d ? OwnedFleetProjectionBuilder.BusinessDate(d) : null;
            var (hold, holdEnd) = Active(start, end, windowStart, assessmentDate);
            if (holdEnd is not null && start >= holdEnd.Value) continue;
            var orderNumber = m.RentalOrderId is Guid oid
                ? orderCommitments.FirstOrDefault(c => c.OrderId == oid)?.OrderNumber
                : null;
            result.Add(new ExtensionCommitment(m.Id, m.EquipmentId, "mobilization", hold, start, holdEnd, m.RentalOrderId, orderNumber));
        }
        return result;
    }

    /// <summary>
    /// Confirmed-type commitment: a known end not yet passed holds [start, end). With no end, or an end already passed
    /// without a return, it holds from its start until a verified return: when it starts on or after the additional
    /// window it is a confirmed conflict from its start; when it started before, its release is not evidenced.
    /// </summary>
    private static (string Hold, DateOnly? End) Active(DateOnly? start, DateOnly? end, DateOnly windowStart, DateOnly assessmentDate)
    {
        if (end is not null && end.Value >= assessmentDate) return ("confirmed", end);
        if (start is not null && start.Value >= windowStart) return ("confirmed", null);
        return ("release_unverified", null);
    }

    private static bool IsReleased(
        OrderCommitmentSnapshot c, DateOnly? end, DateOnly windowStart,
        IReadOnlyDictionary<Guid, EquipmentSnapshot> units,
        IReadOnlyList<MobilizationSnapshot> completedMobilizations,
        IReadOnlyList<MobilizationSnapshot> thisOrderMobilizations)
    {
        // 1. P01 rule, unchanged: the unit is Available.
        if (units.TryGetValue(c.EquipmentId, out var unit) && unit.Status == EquipmentStatus.Available) return true;

        // 2. Completed return: that order's mobilization of the unit is closed on or before the additional window start.
        if (completedMobilizations.Any(m => m.EquipmentId == c.EquipmentId && m.RentalOrderId == c.OrderId
                                            && m.Status is MobilizationStatus.Demobilized or MobilizationStatus.ReturnedToSupplier
                                            && m.DemobilizationDateUtc is DateTime d
                                            && OwnedFleetProjectionBuilder.BusinessDate(d) <= windowStart))
            return true;

        // 3. Subsequent handover: the unit was deployed to THIS order on or after that order's recorded end.
        return end is not null
               && thisOrderMobilizations.Any(m => m.EquipmentId == c.EquipmentId
                                                  && OwnedFleetProjectionBuilder.BusinessDate(m.MobilizationDateUtc) >= end.Value);
    }
}
