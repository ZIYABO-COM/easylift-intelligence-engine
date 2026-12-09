using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Orders;
using EasyLift.Domain.Enums;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P04 EL-W04-02: effective obligation (pure, no database). Hand-checked expectations from
/// docs/P04/P04_Order_Performance_Contract_v1.md §2 – §3 and §9 (assessment date 15 Feb 2027).
/// </summary>
public sealed class EffectiveObligationTests
{
    private static readonly DateOnly Feb15 = new(2027, 2, 15);
    private static readonly Guid Unit = Guid.Parse("42000000-0000-4000-8000-000000000001");

    private static DateTime Utc(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);

    private static OrderTermsSnapshot Order(
        RentalOrderStatus status = RentalOrderStatus.Active, RateBasis basis = RateBasis.Monthly,
        DateTime? start = null, DateTime? end = null, DateTime? updated = null, params OrderTermLineSnapshot[] lines)
        => new(Guid.Parse("43000000-0000-4000-8000-000000000001"), "TP4-RO-01",
               Guid.Parse("41000000-0000-4000-8000-000000000001"), status, basis,
               start ?? Utc(2027, 1, 1), end ?? Utc(2027, 1, 31), Utc(2026, 12, 20), updated,
               lines.Length > 0 ? lines : new[] { Line(1, Unit) });

    private static OrderTermLineSnapshot Line(int sort, Guid? unit)
        => new(Guid.NewGuid(), sort, unit, 1m, 30000m, 5m, "TP4 monthly unit line");

    private static EffectiveObligation Ok(EffectiveObligationOutcome o)
    {
        Assert.Null(o.InvalidRequest);
        return Assert.IsType<EffectiveObligation>(o.Obligation);
    }

    [Fact]
    public void January_order_assessed_in_February_has_one_ended_segment_to_reconcile()
    {
        var ob = Ok(EffectiveObligationBuilder.Build(Order(), null, null, Feb15));

        Assert.Equal(new DateOnly(2027, 1, 1), ob.WindowStart);
        Assert.Equal(new DateOnly(2027, 2, 1), ob.WindowEndExclusive);        // inclusive end 31 Jan -> exclusive 1 Feb
        Assert.Equal(WindowSource.OrderPeriod, ob.WindowSource);
        Assert.Equal(OrderStatusClass.Billable, ob.StatusClass);
        var seg = Assert.Single(Assert.Single(ob.Obligations).Segments);
        Assert.Equal((new DateOnly(2027, 1, 1), new DateOnly(2027, 2, 1)), (seg.Start, seg.EndExclusive));
        Assert.Null(seg.PreState);                                              // Step 3 decides coverage
        Assert.Contains("historical_terms_unavailable", ob.Limitations);
        Assert.Contains("billing_schedule_unconfirmed", ob.Limitations);
        Assert.Contains("quantification_withheld", ob.Limitations);
    }

    [Fact]
    public void Segment_not_ended_is_period_open_and_never_implies_a_due_date()
    {
        var ob = Ok(EffectiveObligationBuilder.Build(Order(start: Utc(2027, 2, 1), end: Utc(2027, 2, 28)), null, null, Feb15));
        var seg = Assert.Single(Assert.Single(ob.Obligations).Segments);
        Assert.Equal("period_open", seg.PreState);
        Assert.Equal(new[] { "period_not_ended" }, seg.Reasons);
        Assert.Equal("await_period_end", seg.NextCheck);
        Assert.Contains("billing_schedule_unconfirmed", ob.Limitations);
    }

    [Fact]
    public void Segment_ending_exactly_on_the_assessment_date_is_ended()
    {
        var ob = Ok(EffectiveObligationBuilder.Build(Order(), null, null, new DateOnly(2027, 2, 1)));
        Assert.Null(Assert.Single(Assert.Single(ob.Obligations).Segments).PreState);
    }

    [Theory]
    [InlineData(RateBasis.Trip)]
    [InlineData(RateBasis.Fixed)]
    [InlineData(RateBasis.Hourly)]
    [InlineData(RateBasis.Custom)]
    public void Unsupported_rate_basis_is_not_assessable(RateBasis basis)
    {
        var ob = Ok(EffectiveObligationBuilder.Build(Order(basis: basis), null, null, Feb15));
        var seg = Assert.Single(Assert.Single(ob.Obligations).Segments);
        Assert.Equal("not_assessable", seg.PreState);
        Assert.Equal(new[] { "rate_basis_unsupported" }, seg.Reasons);
        Assert.Contains("rate_basis_unsupported", ob.Limitations);
    }

    [Theory]
    [InlineData(RateBasis.Daily)]
    [InlineData(RateBasis.Weekly)]
    [InlineData(RateBasis.Monthly)]
    public void Daily_weekly_monthly_are_assessable(RateBasis basis)
    {
        var ob = Ok(EffectiveObligationBuilder.Build(Order(basis: basis), null, null, Feb15));
        Assert.Null(Assert.Single(Assert.Single(ob.Obligations).Segments).PreState);
        Assert.DoesNotContain("rate_basis_unsupported", ob.Limitations);
    }

    [Theory]
    [InlineData(RentalOrderStatus.Draft)]
    [InlineData(RentalOrderStatus.Confirmed)]
    [InlineData(RentalOrderStatus.Cancelled)]
    public void Order_not_in_a_billable_state_is_not_assessable(RentalOrderStatus status)
    {
        var seg = Assert.Single(Assert.Single(Ok(EffectiveObligationBuilder.Build(Order(status: status), null, null, Feb15)).Obligations).Segments);
        Assert.Equal("not_assessable", seg.PreState);
        Assert.Equal(new[] { "order_not_billable" }, seg.Reasons);
    }

    [Theory]
    [InlineData(RentalOrderStatus.Active)]
    [InlineData(RentalOrderStatus.ReturnDue)]
    [InlineData(RentalOrderStatus.Returned)]
    [InlineData(RentalOrderStatus.FinalBilling)]
    [InlineData(RentalOrderStatus.Closed)]
    public void Billable_and_closed_orders_are_assessed(RentalOrderStatus status)
        => Assert.Null(Assert.Single(Assert.Single(Ok(EffectiveObligationBuilder.Build(Order(status: status), null, null, Feb15)).Obligations).Segments).PreState);

    [Fact]
    public void Line_without_a_selected_unit_is_not_assessable_with_a_next_check()
    {
        var ob = Ok(EffectiveObligationBuilder.Build(Order(lines: new[] { Line(1, Unit), Line(2, null) }), null, null, Feb15));
        Assert.Equal(2, ob.Obligations.Count);
        var seg = Assert.Single(ob.Obligations[1].Segments);
        Assert.Equal("not_assessable", seg.PreState);
        Assert.Equal(new[] { "unit_not_selected" }, seg.Reasons);
        Assert.Equal("select_unit_on_order", seg.NextCheck);
    }

    [Fact]
    public void Window_across_months_is_split_into_calendar_months_and_clipped()
    {
        var ob = Ok(EffectiveObligationBuilder.Build(
            Order(start: Utc(2026, 11, 15), end: Utc(2027, 1, 20)), null, null, Feb15));
        var segs = Assert.Single(ob.Obligations).Segments.Select(s => (s.Start, s.EndExclusive)).ToList();
        Assert.Equal(new[]
        {
            (new DateOnly(2026, 11, 15), new DateOnly(2026, 12, 1)),
            (new DateOnly(2026, 12, 1), new DateOnly(2027, 1, 1)),
            (new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 21)),
        }, segs);
    }

    [Fact]
    public void Open_ended_order_stops_at_the_end_of_the_assessment_month()
    {
        var ob = Ok(EffectiveObligationBuilder.Build(
            new OrderTermsSnapshot(Guid.NewGuid(), "TP4-OPEN", Guid.NewGuid(), RentalOrderStatus.Active, RateBasis.Monthly,
                Utc(2027, 1, 1), null, Utc(2026, 12, 1), null, new[] { Line(1, Unit) }), null, null, Feb15));
        Assert.Equal(new DateOnly(2027, 3, 1), ob.WindowEndExclusive);
        var segs = Assert.Single(ob.Obligations).Segments;
        Assert.Null(segs[0].PreState);                    // January ended
        Assert.Equal("period_open", segs[1].PreState);   // February still running
    }

    [Fact]
    public void Future_order_shows_its_first_month_as_period_open()
    {
        var ob = Ok(EffectiveObligationBuilder.Build(Order(), null, null, new DateOnly(2026, 12, 9)));
        Assert.Equal((new DateOnly(2027, 1, 1), new DateOnly(2027, 2, 1)), (ob.WindowStart, ob.WindowEndExclusive));
        Assert.Equal("period_open", Assert.Single(Assert.Single(ob.Obligations).Segments).PreState);
    }

    [Fact]
    public void Long_order_is_limited_to_the_last_twelve_calendar_months()
    {
        var ob = Ok(EffectiveObligationBuilder.Build(
            Order(start: Utc(2024, 3, 10), end: Utc(2027, 1, 31)), null, null, Feb15));
        Assert.Equal(new DateOnly(2026, 2, 1), ob.WindowStart);
        Assert.Equal(new DateOnly(2027, 2, 1), ob.WindowEndExclusive);
        Assert.Equal(12, Assert.Single(ob.Obligations).Segments.Count);
    }

    [Fact]
    public void Request_window_inside_the_order_is_used()
    {
        var ob = Ok(EffectiveObligationBuilder.Build(Order(), new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 20), Feb15));
        Assert.Equal(WindowSource.Request, ob.WindowSource);
        var seg = Assert.Single(Assert.Single(ob.Obligations).Segments);
        Assert.Equal((new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 20)), (seg.Start, seg.EndExclusive));
    }

    [Theory]
    [InlineData("2026-12-20", "2027-01-10", "start inside")]      // starts before the order
    [InlineData("2027-01-10", "2027-02-05", "end inside")]        // ends after the order
    [InlineData("2027-01-20", "2027-01-10", "before")]            // end before start
    [InlineData("2027-01-10", "2027-01-10", "before")]            // empty
    public void Bad_request_window_is_a_400(string start, string end, string expected)
    {
        var o = EffectiveObligationBuilder.Build(Order(), DateOnly.Parse(start), DateOnly.Parse(end), Feb15);
        Assert.Null(o.Obligation);
        Assert.Contains(expected, o.InvalidRequest);
    }

    [Fact]
    public void Window_longer_than_366_days_is_a_400()
    {
        var o = EffectiveObligationBuilder.Build(
            Order(start: Utc(2025, 1, 1), end: Utc(2027, 1, 31)), new DateOnly(2025, 1, 1), new DateOnly(2026, 1, 3), Feb15);
        Assert.Contains("366", o.InvalidRequest);
    }

    [Fact]
    public void Stamp_is_the_last_change_else_the_creation_time()
    {
        Assert.Equal(Utc(2026, 12, 20), Order().StampUtc);
        Assert.Equal(Utc(2027, 1, 3), Order(updated: Utc(2027, 1, 3)).StampUtc);
    }

    [Fact]
    public void Same_input_gives_the_same_obligation()
    {
        var order = Order(lines: new[] { Line(1, Unit), Line(2, Guid.NewGuid()) });
        var a = Ok(EffectiveObligationBuilder.Build(order, null, null, Feb15));
        var b = Ok(EffectiveObligationBuilder.Build(order, null, null, Feb15));
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(a), System.Text.Json.JsonSerializer.Serialize(b));
    }
}
