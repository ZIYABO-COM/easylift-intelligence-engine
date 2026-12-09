using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Orders;
using EasyLift.Domain.Enums;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P04 EL-W04-03 (pure, no database): the order_performance_input built by .NET (opaque keys, §3a line copies,
/// field scope removed before evaluation) and the .NET check of the evaluator's answer (contract §5, G-P04-07).
/// </summary>
public sealed class OrderInputAndValidatorTests
{
    private static readonly DateOnly Feb15 = new(2027, 2, 15);
    private static readonly Guid OrderId = Guid.Parse("43000000-0000-4000-8000-000000000001");
    private static readonly Guid Customer = Guid.Parse("41000000-0000-4000-8000-000000000001");
    private static readonly Guid Unit1 = Guid.Parse("42000000-0000-4000-8000-000000000001");
    private static readonly Guid Unit2 = Guid.Parse("42000000-0000-4000-8000-000000000088");
    private static readonly Guid Mob1 = Guid.Parse("45000000-0000-4000-8000-000000000001");
    private static readonly Guid Sheet1 = Guid.Parse("46000000-0000-4000-8000-000000000001");
    private static readonly Guid Corr = Guid.Parse("7d3c6f0e-2b1a-4c8e-9f10-5a6b7c8d9e01");

    private static DateTime Utc(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);

    private static OrderTermsSnapshot Order(params OrderTermLineSnapshot[] lines)
        => new(OrderId, "TP4-RO-01", Customer, RentalOrderStatus.Active, RateBasis.Monthly,
               Utc(2027, 1, 1), Utc(2027, 1, 31), Utc(2026, 12, 20), null,
               lines.Length > 0 ? lines : new[] { Line(1, Unit1) });

    private static OrderTermLineSnapshot Line(int sort, Guid? unit, decimal rate = 30000m)
        => new(Guid.NewGuid(), sort, unit, 1m, rate, 5m, "TP4 monthly unit line");

    private static OrderInvoiceSnapshot Invoice(
        InvoiceSourceType type = InvoiceSourceType.RentalOrder, Guid? source = null, InvoiceStatus status = InvoiceStatus.Confirmed,
        Guid? customer = null, params OrderInvoiceLineSnapshot[] lines)
        => new(Guid.NewGuid(), customer ?? Customer, status, type, source ?? OrderId, Utc(2027, 1, 1), Utc(2027, 1, 31), 31500m,
               lines.Length > 0 ? lines : new[] { Copy(1) });

    private static OrderInvoiceLineSnapshot Copy(int sort, decimal rate = 30000m) => new(sort, 1m, rate, 5m);

    private static OrderSourcesSnapshot Sources(params OrderInvoiceSnapshot[] invoices)
        => new(new[] { new OrderDeploymentSnapshot(Mob1, Unit1, OrderId, Utc(2027, 1, 1), Utc(2027, 2, 1)) },
               new[] { new OrderWorkSnapshot(Sheet1, Mob1, 1, 2027, TimesheetStatus.Approved) },
               invoices, true);

    private static (EffectiveObligation Ob, OrderInputBuild Build) Make(OrderTermsSnapshot order, OrderSourcesSnapshot src, OrderFieldScope? scope = null)
    {
        var ob = EffectiveObligationBuilder.Build(order, null, null, Feb15).Obligation!;
        return (ob, OrderInputBuilder.Build(ob, src, scope ?? OrderFieldScope.Narrow, Corr, Utc(2027, 2, 15).AddHours(6), Feb15));
    }

    // ── input ──

    [Fact]
    public void S09_input_has_opaque_keys_and_one_line_copy()
    {
        var (_, b) = Make(Order(), Sources(Invoice()));
        var i = b.Input;
        Assert.Equal("billable", i.Order.StatusClass);
        Assert.Equal("monthly", i.Order.RateBasis);
        var dep = Assert.Single(i.Deployments);
        Assert.True(dep.OrderLinked);
        Assert.Equal(("2027-01-01", "2027-02-01"), (dep.StartDate, dep.EndDateExclusive));
        Assert.Equal("approved", Assert.Single(i.Work).Status);
        var inv = Assert.Single(i.Invoices);
        Assert.Equal(("rental_order", "this_order", true, "confirmed"), (inv.PathType, inv.SourceMatch, inv.CustomerMatch, inv.Status));
        Assert.Equal(("2027-01-01", "2027-02-01"), (inv.Period!.StartDate, inv.Period.EndDateExclusive));
        Assert.Equal(new[] { "obl-1" }, inv.ObligationCopies);
        Assert.Equal(OrderId, b.Keys.Evidence["ev-1"].Id);
    }

    [Fact]
    public void Input_json_carries_no_ids_names_or_amounts_in_narrow_scope()
    {
        var (_, b) = Make(Order(), Sources(Invoice()));
        var json = JsonSerializer.Serialize(b.Input, IntelligenceJson.Options);
        Assert.DoesNotContain(OrderId.ToString(), json);
        Assert.DoesNotContain(Unit1.ToString(), json);
        Assert.DoesNotContain("TP4", json);
        Assert.DoesNotContain("30000", json);
        Assert.DoesNotContain("31500", json);
        Assert.Null(b.Input.Obligations[0].UnitRate);
        Assert.Null(b.Input.Invoices[0].Total);
    }

    [Fact]
    public void Amounts_are_sent_only_in_amount_scope()
    {
        var (_, b) = Make(Order(), Sources(Invoice()), new OrderFieldScope(true, false, "AED"));
        Assert.Equal(("30000.00", "AED", "exclusive"), (b.Input.Obligations[0].UnitRate!.Amount, b.Input.Obligations[0].UnitRate!.Currency, b.Input.Obligations[0].UnitRate!.TaxBasis));
        Assert.Equal(("31500.00", "inclusive"), (b.Input.Invoices[0].Total!.Amount, b.Input.Invoices[0].Total!.TaxBasis));
    }

    [Fact]
    public void S09_N6_edited_rate_gives_no_copy()
        => Assert.Empty(Make(Order(), Sources(Invoice(lines: new[] { Copy(1, 29000m) }))).Build.Input.Invoices[0].ObligationCopies);

    [Fact]
    public void S09_N7_only_the_copied_line_is_listed()
    {
        var (_, b) = Make(Order(Line(1, Unit1), Line(2, Unit2)), Sources(Invoice(lines: new[] { Copy(1) })));
        Assert.Equal(new[] { "obl-1" }, b.Input.Invoices[0].ObligationCopies);
    }

    [Fact]
    public void S09_N8_two_identical_copies_give_no_copy()
        => Assert.Empty(Make(Order(), Sources(Invoice(lines: new[] { Copy(1), Copy(1) }))).Build.Input.Invoices[0].ObligationCopies);

    [Fact]
    public void Invoice_of_another_order_and_direct_invoice_do_not_match_the_order()
    {
        var (_, b) = Make(Order(), Sources(
            Invoice(source: Guid.Parse("43000000-0000-4000-8000-000000000099")),
            Invoice(InvoiceSourceType.Direct, source: Guid.Empty)));
        Assert.Equal(("rental_order", "none"), (b.Input.Invoices[0].PathType, b.Input.Invoices[0].SourceMatch));
        Assert.Equal(("other", "none"), (b.Input.Invoices[1].PathType, b.Input.Invoices[1].SourceMatch));
    }

    [Fact]
    public void Timesheet_invoice_matches_its_work_and_never_carries_copies()
    {
        var (_, b) = Make(Order(), Sources(Invoice(InvoiceSourceType.Timesheet, Sheet1)));
        var inv = Assert.Single(b.Input.Invoices);
        Assert.Equal(("timesheet", "work:work-1"), (inv.PathType, inv.SourceMatch));
        Assert.Empty(inv.ObligationCopies);
    }

    [Fact]
    public void Other_customer_and_unlinked_deployment_are_flagged()
    {
        var order = Order();
        var src = new OrderSourcesSnapshot(
            new[] { new OrderDeploymentSnapshot(Mob1, Unit1, null, Utc(2027, 1, 1), Utc(2027, 2, 1)) },
            Array.Empty<OrderWorkSnapshot>(),
            new[] { Invoice(customer: Guid.Parse("41000000-0000-4000-8000-000000000002")) }, true);
        var (_, b) = Make(order, src);
        Assert.False(b.Input.Deployments[0].OrderLinked);
        Assert.False(b.Input.Invoices[0].CustomerMatch);
    }

    [Fact]
    public void Work_outside_the_window_and_its_timesheet_invoice_are_left_out()
    {
        var src = new OrderSourcesSnapshot(
            new[] { new OrderDeploymentSnapshot(Mob1, Unit1, OrderId, Utc(2026, 11, 1), null) },
            new[] { new OrderWorkSnapshot(Sheet1, Mob1, 11, 2026, TimesheetStatus.Approved) },
            new[] { Invoice(InvoiceSourceType.Timesheet, Sheet1) }, true);
        var (_, b) = Make(Order(), src);
        Assert.Empty(b.Input.Work);
        Assert.Empty(b.Input.Invoices);
        Assert.Null(b.Input.Deployments[0].EndDateExclusive);
    }

    [Fact]
    public void Bounded_invoice_read_is_reported_as_failed()
    {
        var src = Sources(Invoice()) with { InvoicesComplete = false };
        Assert.Equal("failed", Make(Order(), src).Build.Input.Completeness.Invoices);
    }

    [Fact]
    public void Same_facts_give_the_same_input()
    {
        var order = Order();
        var src = Sources(Invoice());
        Assert.Equal(JsonSerializer.Serialize(Make(order, src).Build.Input, IntelligenceJson.Options),
                     JsonSerializer.Serialize(Make(order, src).Build.Input, IntelligenceJson.Options));
    }

    [Fact]
    public void Order_without_start_date_is_not_assessable_with_order_period_unknown()
    {
        var order = new OrderTermsSnapshot(OrderId, "TP4-NOSTART", Customer, RentalOrderStatus.Active, RateBasis.Monthly,
            null, null, Utc(2026, 12, 20), null, new[] { Line(1, Unit1), Line(2, null) });
        var ob = EffectiveObligationBuilder.Build(order, null, null, Feb15).Obligation!;
        Assert.False(ob.PeriodKnown);
        var a = Assert.Single(ob.Obligations[0].Segments);
        Assert.Equal(("not_assessable", "order_period_unknown"), (a.PreState, a.Reasons.Single()));
        Assert.Equal((Feb15, Feb15.AddDays(1)), (a.Start, a.EndExclusive));
        Assert.Equal("unit_not_selected", Assert.Single(ob.Obligations[1].Segments).Reasons.Single());
    }

    // ── validator ──

    private static OrderPerformanceEvaluation Answer(OrderPerformanceInput input, string state, params string[] reasons)
        => new()
        {
            Kind = "order_performance_evaluation", SchemaVersion = "1.0", RuleVersion = "EL-ORDER-1.0",
            CorrelationId = input.CorrelationId,
            Segments = input.Obligations.SelectMany(o => o.Segments.Select(s => new SegmentResultDto
            {
                ObligationKey = o.ObligationKey,
                Period = new DateWindowDto { StartDate = s.StartDate, EndDateExclusive = s.EndDateExclusive },
                State = state, ReasonCodes = reasons.ToList(), EvidenceKeys = new() { "ev-2" }, NextCheck = "none"
            })).ToList(),
            Quantification = new QuantificationDto { Withheld = true, Reason = "basis_not_approved", Gaps = new() },
            Limitations = new() { "historical_terms_unavailable", "billing_schedule_unconfirmed", "alternate_coverage_fallback", "quantification_withheld" }
        };

    [Fact]
    public void Valid_covered_alternate_answer_passes()
    {
        var (ob, b) = Make(Order(), Sources(Invoice()));
        Assert.Empty(OrderEvaluationValidator.Validate(b.Input, Answer(b.Input, "covered_alternate"), ob));
    }

    [Fact]
    public void Covered_alternate_without_a_line_copy_is_rejected()
    {
        var (ob, b) = Make(Order(), Sources(Invoice(lines: new[] { Copy(1, 29000m) })));
        Assert.Contains(OrderEvaluationValidator.Validate(b.Input, Answer(b.Input, "covered_alternate"), ob), e => e.Contains("line copy"));
    }

    [Fact]
    public void Covered_alternate_without_the_fallback_limitation_is_rejected()
    {
        var (ob, b) = Make(Order(), Sources(Invoice()));
        var answer = Answer(b.Input, "covered_alternate");
        answer.Limitations.Remove("alternate_coverage_fallback");
        Assert.Contains(OrderEvaluationValidator.Validate(b.Input, answer, ob), e => e.Contains("alternate_coverage_fallback"));
    }

    [Fact]
    public void Verified_gap_with_a_matching_invoice_is_rejected()
    {
        var (ob, b) = Make(Order(), Sources(Invoice(status: InvoiceStatus.Draft)));
        Assert.Contains(OrderEvaluationValidator.Validate(b.Input, Answer(b.Input, "verified_gap"), ob), e => e.Contains("matching invoice"));
    }

    [Fact]
    public void Verified_gap_without_invoices_and_with_a_linked_deployment_passes()
    {
        var (ob, b) = Make(Order(), Sources());
        Assert.Empty(OrderEvaluationValidator.Validate(b.Input, Answer(b.Input, "verified_gap"), ob));
    }

    [Fact]
    public void Period_open_for_an_ended_segment_is_rejected()
    {
        var (ob, b) = Make(Order(), Sources());
        Assert.Contains(OrderEvaluationValidator.Validate(b.Input, Answer(b.Input, "period_open", "period_not_ended"), ob),
            e => e.Contains("period_open"));
    }

    [Fact]
    public void Answer_must_agree_with_states_decided_from_the_order_terms()
    {
        var order = Order() with { RateBasis = RateBasis.Trip };
        var (ob, b) = Make(order, Sources(Invoice()));
        Assert.Contains(OrderEvaluationValidator.Validate(b.Input, Answer(b.Input, "covered_alternate"), ob), e => e.Contains("order terms"));
    }

    [Fact]
    public void Wrong_correlation_extra_segment_unknown_evidence_and_amounts_are_rejected()
    {
        var (ob, b) = Make(Order(), Sources(Invoice()));
        var answer = Answer(b.Input, "covered_alternate");
        var errors = OrderEvaluationValidator.Validate(b.Input, new OrderPerformanceEvaluation
        {
            Kind = answer.Kind, SchemaVersion = answer.SchemaVersion, RuleVersion = answer.RuleVersion,
            CorrelationId = Guid.NewGuid().ToString(), Segments = answer.Segments, Limitations = answer.Limitations,
            Quantification = new QuantificationDto
            {
                Withheld = false, Reason = null,
                Gaps = new() { new GapAmountDto { ObligationKey = "obl-1", Period = answer.Segments[0].Period,
                    Amount = new MoneyDto { Amount = "1.00", Currency = "AED", TaxBasis = "exclusive" } } }
            }
        }, ob);
        Assert.Contains("correlationId", errors);
        Assert.Contains(errors, e => e.Contains("quantification policy"));

        answer.Segments[0].EvidenceKeys.Add("ev-999");
        Assert.Contains(OrderEvaluationValidator.Validate(b.Input, answer, ob), e => e.Contains("unknown evidence"));
        answer.Segments.Add(answer.Segments[0]);
        Assert.Contains("segment count", OrderEvaluationValidator.Validate(b.Input, answer, ob));
    }

    [Fact]
    public void Reconciliation_without_a_reason_is_rejected()
    {
        var (ob, b) = Make(Order(), Sources(Invoice()));
        Assert.Contains(OrderEvaluationValidator.Validate(b.Input, Answer(b.Input, "reconciliation_required"), ob), e => e.Contains("without a reason"));
    }
}
