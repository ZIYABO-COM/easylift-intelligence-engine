using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Domain.Enums;

namespace EasyLift.Application.Features.Intelligence.Extensions;

/// <summary>
/// The transient extension scenario of one request (contract §3.1 - §3.3). Nothing here is saved: the proposed day
/// lives only in this object and in the evaluator message.
/// </summary>
public sealed record ExtensionScenario(
    DateOnly ProposedLastDay,
    DateOnly? CurrentLastDay,
    string? CurrentLastDaySource,          // rental_end_date | planned_return_date | null
    DateOnly? WindowStart,
    DateOnly? WindowEndExclusive,
    DateOnly? OrderStart,
    string? NotAssessableReason,           // null = assessable
    string NotAssessableNextCheck)
{
    public bool IsAssessable => NotAssessableReason is null;
}

/// <summary>P05 (EL-W05-03): order status, current last day and additional window (contract §3.1 - §3.3).</summary>
public static class ExtensionScenarioBuilder
{
    public const int MaxExtensionDays = 366;

    /// <summary>Statuses whose current term may be extended (P05-A3 fallback).</summary>
    public static readonly IReadOnlySet<RentalOrderStatus> Extendable = new HashSet<RentalOrderStatus>
    {
        RentalOrderStatus.Confirmed, RentalOrderStatus.EquipmentReserved, RentalOrderStatus.Dispatched,
        RentalOrderStatus.Active, RentalOrderStatus.ReturnDue
    };

    public static ExtensionScenario Build(OrderTermsSnapshot order, DateTime? plannedReturnUtc, DateOnly proposedLastDay)
    {
        DateOnly? start = order.RentalStartDateUtc is DateTime s ? OwnedFleetProjectionBuilder.BusinessDate(s) : null;
        DateOnly? current = null;
        string? source = null;
        if (order.RentalEndDateUtc is DateTime e)
        {
            current = OwnedFleetProjectionBuilder.BusinessDate(e);
            source = "rental_end_date";
        }
        else if (plannedReturnUtc is DateTime p)
        {
            current = OwnedFleetProjectionBuilder.BusinessDate(p);
            source = "planned_return_date";
        }

        ExtensionScenario Stop(string reason, string next)
            => new(proposedLastDay, current, source, null, null, start, reason, next);

        switch (order.Status)
        {
            case RentalOrderStatus.Draft:
                return Stop("order_is_draft", "edit_draft_order");
            case RentalOrderStatus.Returned or RentalOrderStatus.FinalBilling or RentalOrderStatus.Closed:
                return Stop("order_ended", "review_order_status");
            case RentalOrderStatus.Cancelled:
                return Stop("order_cancelled", "review_order_status");
        }
        if (!Extendable.Contains(order.Status)) return Stop("order_ended", "review_order_status");
        if (current is null) return Stop("current_end_unknown", "review_order_status");
        if (proposedLastDay <= current.Value) return Stop("proposed_not_after_current_end", "none");
        if (proposedLastDay.DayNumber - current.Value.DayNumber > MaxExtensionDays) return Stop("extension_too_long", "none");

        return new ExtensionScenario(proposedLastDay, current, source,
            current.Value.AddDays(1), proposedLastDay.AddDays(1), start, null, "none");
    }
}
