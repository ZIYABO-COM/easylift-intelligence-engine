using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Domain.Enums;

namespace EasyLift.Application.Features.Intelligence.Orders;

// P04 (EL-W04-02): the effective obligation of one rental order — WHAT is expected to be delivered and billed, for
// WHICH unit and WHICH period — built from the order's current known terms (EL-D08 fallback). Pure and deterministic:
// no database, no clock (the assessment date is passed in). Coverage (deployment, work, invoices) is Step 3.

/// <summary>Order status as seen by the assessment (contract §4 statusClass). Never shown as an ERP state.</summary>
public enum OrderStatusClass { NotStarted, Billable, Closed, Cancelled }

/// <summary>Where the assessment window came from.</summary>
public enum WindowSource { Request, OrderPeriod }

/// <summary>One calendar-month segment of an obligation. <see cref="PreState"/> null = still to reconcile (Step 3).</summary>
public sealed record SegmentPlan(DateOnly Start, DateOnly EndExclusive, string? PreState, IReadOnlyList<string> Reasons, string NextCheck);

/// <summary>One obligation = one order line; segments only for lines with a selected unit and a supported basis.</summary>
public sealed record ObligationPlan(
    Guid LineId, int SortOrder, Guid? UnitId, decimal Quantity, decimal UnitRate, decimal TaxPercent, string Label,
    IReadOnlyList<SegmentPlan> Segments);

public sealed record EffectiveObligation(
    Guid OrderId, string OrderNumber, Guid CustomerId, DateTime StampUtc, RateBasis RateBasis, OrderStatusClass StatusClass,
    DateOnly WindowStart, DateOnly WindowEndExclusive, WindowSource WindowSource,
    IReadOnlyList<ObligationPlan> Obligations, IReadOnlyList<string> Limitations)
{
    /// <summary>
    /// False when the order has no rental start date (contract §3, <c>order_period_unknown</c>). Then every segment is
    /// already decided here (one day at the assessment date, <c>not_assessable</c>) and the evaluator is not called:
    /// there is no period to reconcile.
    /// </summary>
    public bool PeriodKnown { get; init; } = true;
}

/// <summary>The outcome of building: either an obligation, or a request error (400) with a safe message.</summary>
public sealed record EffectiveObligationOutcome(EffectiveObligation? Obligation, string? InvalidRequest);

public static class EffectiveObligationBuilder
{
    public const string RuleVersion = "EL-ORDER-1.0";
    public const int MaxWindowDays = 366;

    // Contract §3: rate bases assessable under the current fallback (others need EL-D07).
    private static readonly HashSet<RateBasis> Supported = new() { RateBasis.Daily, RateBasis.Weekly, RateBasis.Monthly };

    public static OrderStatusClass Classify(RentalOrderStatus s) => s switch
    {
        RentalOrderStatus.Active or RentalOrderStatus.ReturnDue or RentalOrderStatus.Returned or RentalOrderStatus.FinalBilling
            => OrderStatusClass.Billable,
        RentalOrderStatus.Closed => OrderStatusClass.Closed,
        RentalOrderStatus.Cancelled => OrderStatusClass.Cancelled,
        _ => OrderStatusClass.NotStarted   // Draft, Confirmed, EquipmentReserved, Dispatched: billing not yet expected
    };

    /// <summary>Wire name of a rate basis in the contract (lower case).</summary>
    public static string RateBasisName(RateBasis b) => b.ToString().ToLowerInvariant();

    /// <param name="requestStart">Optional request window start (UAE business date).</param>
    /// <param name="requestEndExclusive">Optional request window end, exclusive.</param>
    /// <param name="assessmentDate">Today as a UAE business date (from the injected clock).</param>
    public static EffectiveObligationOutcome Build(
        OrderTermsSnapshot order, DateOnly? requestStart, DateOnly? requestEndExclusive, DateOnly assessmentDate)
    {
        DateOnly? orderStart = order.RentalStartDateUtc is DateTime s ? OwnedFleetProjectionBuilder.BusinessDate(s) : null;
        // ERP order end dates are the last rental day (inclusive) → exclusive end = next day.
        DateOnly? orderEndExclusive = order.RentalEndDateUtc is DateTime e ? OwnedFleetProjectionBuilder.BusinessDate(e).AddDays(1) : null;

        var limitations = new List<string> { "historical_terms_unavailable", "billing_schedule_unconfirmed", "quantification_withheld" };
        var statusClass = Classify(order.Status);
        var basisSupported = Supported.Contains(order.RateBasis);
        if (!basisSupported) limitations.Add("rate_basis_unsupported");

        // ── window ──
        DateOnly windowStart, windowEnd;
        WindowSource source;
        if (requestStart is not null || requestEndExclusive is not null)
        {
            if (requestStart is not DateOnly rs || requestEndExclusive is not DateOnly re)
                return Invalid("window needs both startDate and endDateExclusive.");
            if (rs >= re) return Invalid("window startDate must be before endDateExclusive.");
            if (re.DayNumber - rs.DayNumber > MaxWindowDays) return Invalid($"window must be at most {MaxWindowDays} days.");
            if (orderStart is DateOnly os && rs < os) return Invalid("window must start inside the order period.");
            if (orderEndExclusive is DateOnly oe && re > oe) return Invalid("window must end inside the order period.");
            if (orderStart is null) return Invalid("the order has no rental start date, so no window can be checked against it.");
            (windowStart, windowEnd, source) = (rs, re, WindowSource.Request);
        }
        else if (orderStart is DateOnly os)
        {
            // Default: the order period; an open end stops at the end of the assessment month.
            var cap = FirstOfMonth(assessmentDate).AddMonths(1);
            // An order that starts after the assessment month still shows its first month (as period_open).
            var firstMonthEnd = FirstOfMonth(os).AddMonths(1);
            if (cap < firstMonthEnd) cap = firstMonthEnd;
            windowEnd = orderEndExclusive is DateOnly oe && oe < cap ? oe : cap;
            if (windowEnd <= os) windowEnd = os.AddDays(1);
            windowStart = os;
            // Long orders: the last 12 calendar months of the window (366-day limit).
            if (windowEnd.DayNumber - windowStart.DayNumber > MaxWindowDays)
            {
                var lastMonth = FirstOfMonth(windowEnd.AddDays(-1));
                windowStart = Max(os, lastMonth.AddMonths(-11));
            }
            source = WindowSource.OrderPeriod;
        }
        else
        {
            // Step 2b review: no start date on the order -> the period is unknown. Every line still gets ONE segment
            // (the assessment day) with state not_assessable and reason order_period_unknown, so the result says why
            // nothing was assessed instead of showing an empty obligation. Unit not selected keeps its own reason.
            var today = assessmentDate;
            var unknown = order.Lines.Select(l => new ObligationPlan(
                l.Id, l.SortOrder, l.EquipmentId, l.Quantity, l.UnitRate, l.TaxPercent, l.Description,
                new[]
                {
                    l.EquipmentId is null
                        ? new SegmentPlan(today, today.AddDays(1), "not_assessable", new[] { "unit_not_selected" }, "select_unit_on_order")
                        : new SegmentPlan(today, today.AddDays(1), "not_assessable", new[] { "order_period_unknown" }, "none")
                })).ToList();
            return new EffectiveObligationOutcome(new EffectiveObligation(
                order.Id, order.OrderNumber, order.CustomerId, order.StampUtc, order.RateBasis, statusClass,
                today, today.AddDays(1), WindowSource.OrderPeriod, unknown, limitations) { PeriodKnown = false }, null);
        }

        // ── obligations and segments ──
        var obligations = new List<ObligationPlan>();
        foreach (var line in order.Lines)
        {
            var segments = new List<SegmentPlan>();
            foreach (var (segStart, segEnd) in Months(windowStart, windowEnd))
                segments.Add(PreAssess(line, segEnd, statusClass, basisSupported, assessmentDate, segStart));
            obligations.Add(new ObligationPlan(
                line.Id, line.SortOrder, line.EquipmentId, line.Quantity, line.UnitRate, line.TaxPercent, line.Description, segments));
        }

        return new EffectiveObligationOutcome(new EffectiveObligation(
            order.Id, order.OrderNumber, order.CustomerId, order.StampUtc, order.RateBasis, statusClass,
            windowStart, windowEnd, source, obligations, limitations), null);
    }

    // Contract §3 states decided here, in the fixed order; null = to reconcile in Step 3.
    private static SegmentPlan PreAssess(
        OrderTermLineSnapshot line, DateOnly segEnd, OrderStatusClass status, bool basisSupported, DateOnly today, DateOnly segStart)
    {
        if (line.EquipmentId is null)
            return new SegmentPlan(segStart, segEnd, "not_assessable", new[] { "unit_not_selected" }, "select_unit_on_order");
        if (!basisSupported)
            return new SegmentPlan(segStart, segEnd, "not_assessable", new[] { "rate_basis_unsupported" }, "none");
        if (status is OrderStatusClass.NotStarted or OrderStatusClass.Cancelled)
            return new SegmentPlan(segStart, segEnd, "not_assessable", new[] { "order_not_billable" }, "none");
        // A segment is "ended" when the assessment date is on or after its exclusive end. This says only that the
        // calendar period has not ended — NOT that billing is due (no approved billing schedule exists, EL-D07).
        if (today < segEnd)
            return new SegmentPlan(segStart, segEnd, "period_open", new[] { "period_not_ended" }, "await_period_end");
        return new SegmentPlan(segStart, segEnd, null, Array.Empty<string>(), "none");
    }

    /// <summary>Calendar months inside [start, end), clipped to the window.</summary>
    public static IEnumerable<(DateOnly Start, DateOnly EndExclusive)> Months(DateOnly start, DateOnly endExclusive)
    {
        var cursor = start;
        while (cursor < endExclusive)
        {
            var next = FirstOfMonth(cursor).AddMonths(1);
            var end = next < endExclusive ? next : endExclusive;
            yield return (cursor, end);
            cursor = end;
        }
    }

    private static DateOnly FirstOfMonth(DateOnly d) => new(d.Year, d.Month, 1);
    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;
    private static EffectiveObligationOutcome Invalid(string message) => new(null, message);
}
