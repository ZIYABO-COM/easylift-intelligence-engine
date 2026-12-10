using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Orders;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Domain.Enums;
using EasyLift.Infrastructure.Intelligence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P04 EL-W04-05: the order-performance preview service end to end (P04 fixtures, read-only reader, private evaluator),
/// with the clock fixed at 15 Feb 2027 10:00 UAE so the contract oracles apply. Status codes per contract section 8.
/// Needs EASYLIFT_INTEL_READER_CS, EASYLIFT_EVALUATOR_URL and EVALUATOR_SERVICE_TOKEN.
/// </summary>
public sealed class OrderPerformanceServiceTests
{
    private static readonly DateTimeOffset Now = new(2027, 2, 15, 6, 0, 0, TimeSpan.Zero);
    private const string Body = """{"kind":"order_performance_request","schemaVersion":"1.0"}""";
    private static readonly OrderPerformanceAccess Narrow = new(true, false, false, false, false, false);
    private static readonly OrderPerformanceAccess Links = new(true, true, true, true, false, false);
    private static readonly OrderPerformanceAccess Broad = new(true, true, true, true, true, true);

    private static Guid Order(int n) => Guid.Parse($"43000000-0000-4000-8000-{n:D12}");

    private static ServiceProvider Services(string? evaluatorUrl = null)
    {
        var reader = Environment.GetEnvironmentVariable("EASYLIFT_INTEL_READER_CS");
        if (string.IsNullOrWhiteSpace(reader) || !reader.Contains("easylift_intel_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Set EASYLIFT_INTEL_READER_CS to the reader connection string for easylift_intel_test.");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:IntelligenceReader"] = reader,
            ["Intelligence:EvaluatorBaseUrl"] = evaluatorUrl ?? Environment.GetEnvironmentVariable("EASYLIFT_EVALUATOR_URL"),
            ["Intelligence:EvaluatorToken"] = Environment.GetEnvironmentVariable("EVALUATOR_SERVICE_TOKEN"),
            ["Intelligence:EvaluatorTimeoutSeconds"] = "5"
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(new FixedClock(Now));
        services.AddIntelligence(config, "PostgreSQL");
        return services.BuildServiceProvider();
    }

    private static async Task<PreviewOutcome> Preview(Guid id, OrderPerformanceAccess access, string body = Body, string? evaluatorUrl = null)
    {
        using var provider = Services(evaluatorUrl);
        using var scope = provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IOrderPerformancePreviewService>()
            .PreviewAsync(id, body, access, CancellationToken.None);
    }

    private static OrderPerformanceResultDto Ok(PreviewOutcome o)
    {
        Assert.Equal(200, o.StatusCode);
        return Assert.IsType<OrderPerformanceResultDto>(o.Body);
    }

    private static void Problem(PreviewOutcome o, int status, string code)
    {
        Assert.Equal(status, o.StatusCode);
        Assert.Equal(code, Assert.IsType<ProblemDto>(o.Body).Code);
    }

    [Fact]
    public async Task S09_order_is_covered_alternate_with_no_amounts_and_no_invoice_link_for_a_narrow_caller()
    {
        var r = Ok(await Preview(Order(1), Narrow));
        Assert.Equal(("TP4-RO-01", "order_period", "current_known_terms", "monthly"),
                     (r.Order.OrderNumber, r.Order.WindowSource, r.Order.TermsBasis, r.Order.RateBasis));
        var seg = Assert.Single(Assert.Single(r.Obligations).Segments);
        Assert.Equal("covered_alternate", seg.State);
        Assert.Equal(1, r.BillingSummary.Counts.CoveredAlternate);
        Assert.Null(r.Collections);
        Assert.Null(r.Costs);
        Assert.Null(r.Obligations[0].UnitRate);
        Assert.Contains("alternate_coverage_fallback", r.Limitations);
        Assert.All(r.Evidence.Where(e => e.Kind == "invoice"), e => Assert.Null(e.Href));
        Assert.All(r.Evidence.Where(e => e.Kind is "order" or "order_line"), e => Assert.Equal($"/rental-orders/{Order(1)}", e.Href));
    }

    // ── EL-W04-06 (P04 review: EL-P01 / EL-P02 / EL-P05): no invoice disclosure without Finance.Invoices.View ──

    [Theory]
    [InlineData(1)]    // covered_alternate (own order invoice)
    [InlineData(2)]    // partial_match through an invoice of another order of the same customer (unlinked list)
    [InlineData(6)]    // overlapping_coverage (overlapping list)
    [InlineData(14)]   // covered_confirmed (timesheet invoice)
    public async Task Caller_without_invoice_view_learns_nothing_about_individual_invoices(int n)
    {
        var narrow = Ok(await Preview(Order(n), Narrow));
        var withInvoices = Ok(await Preview(Order(n), Links));

        // nothing that identifies an invoice: no entry, no ID in any segment, no list, no collections
        Assert.DoesNotContain(narrow.Evidence, e => e.Kind == "invoice");
        Assert.Empty(narrow.BillingSummary.UnlinkedInvoiceIds);
        Assert.Empty(narrow.BillingSummary.OverlappingInvoiceIds);
        Assert.Null(narrow.Collections);
        var known = narrow.Evidence.Select(e => e.Id).ToHashSet();
        Assert.All(narrow.Obligations.SelectMany(o => o.Segments).SelectMany(s => s.EvidenceIds), id => Assert.Contains(id, known));
        // public evidence IDs have no gaps, so hidden invoices cannot be counted from the numbering
        Assert.Equal(Enumerable.Range(1, narrow.Evidence.Count).Select(i => $"E{i}"), narrow.Evidence.Select(e => e.Id));
        var json = JsonSerializer.Serialize(narrow, IntelligenceJson.Options);
        Assert.DoesNotContain("\"kind\":\"invoice\"", json);
        Assert.DoesNotContain("/invoices/", json);

        // ... while the assessment itself is the same (states, reasons, next checks, counts)
        Assert.Equal(withInvoices.Obligations.SelectMany(o => o.Segments).Select(s => (s.State, string.Join(",", s.Reasons), s.NextCheck)),
                     narrow.Obligations.SelectMany(o => o.Segments).Select(s => (s.State, string.Join(",", s.Reasons), s.NextCheck)));
        Assert.Equal(JsonSerializer.Serialize(withInvoices.BillingSummary.Counts, IntelligenceJson.Options),
                     JsonSerializer.Serialize(narrow.BillingSummary.Counts, IntelligenceJson.Options));
    }

    [Fact]
    public async Task Caller_with_invoice_view_still_sees_unlinked_and_overlapping_invoices()
    {
        var unlinked = Ok(await Preview(Order(2), Links));
        Assert.NotEmpty(unlinked.BillingSummary.UnlinkedInvoiceIds);
        Assert.All(unlinked.BillingSummary.UnlinkedInvoiceIds, id => Assert.Equal("invoice", unlinked.Evidence.Single(e => e.Id == id).Kind));
        var overlap = Ok(await Preview(Order(6), Links));
        Assert.Equal(2, overlap.BillingSummary.OverlappingInvoiceIds.Count);
    }

    [Fact]
    public async Task Links_follow_the_callers_view_permissions()
    {
        var r = Ok(await Preview(Order(1), Links));
        Assert.Contains(r.Evidence, e => e.Href == "/invoices/47000000-0000-4000-8000-000000000001");
        Assert.Contains(r.Evidence, e => e.Href == "/timesheets/46000000-0000-4000-8000-000000000001");
        Assert.All(r.Evidence.Where(e => e.Kind == "deployment"), e => Assert.Null(e.Href));
        Assert.All(r.Evidence.Where(e => e.Href is not null),
            e => Assert.Matches("^/(rental-orders|invoices|timesheets|sub-rental-orders)/[0-9a-fA-F-]{36}$", e.Href!));
    }

    [Fact]
    public async Task Broad_caller_sees_collections_and_costs_and_the_same_coverage()
    {
        var narrow = Ok(await Preview(Order(1), Narrow));
        var broad = Ok(await Preview(Order(1), Broad));
        Assert.Equal(narrow.Obligations.SelectMany(o => o.Segments).Select(s => s.State),
                     broad.Obligations.SelectMany(o => o.Segments).Select(s => s.State));
        var c = Assert.Single(broad.Collections!);
        Assert.Equal(("31500.00", "11500.00", "500.00"), (c.Invoiced.Amount, c.Paid.Amount, c.CreditsApplied.Amount));
        Assert.Equal("30000.00", broad.Obligations[0].UnitRate!.Amount);

        var costs = Ok(await Preview(Order(17), Broad)).Costs!;
        Assert.Equal("4000.00", Assert.Single(costs.KnownAttributable).Amount.Amount);
        Assert.Contains(costs.MissingComponents, m => m.Component == "sub_rental_without_bill");
    }

    [Fact]
    public async Task Verified_gap_and_period_open_through_the_service()
    {
        Assert.Equal("verified_gap", Ok(await Preview(Order(11), Narrow)).Obligations[0].Segments[0].State);
        Assert.Equal("period_open", Ok(await Preview(Order(15), Narrow)).Obligations[0].Segments[0].State);
    }

    [Fact]
    public async Task Missing_order_and_caller_without_order_view_are_404()
    {
        Problem(await Preview(Guid.Parse("43000000-0000-4000-8000-0000000000ff"), Narrow), 404, "not_found");
        Problem(await Preview(Order(1), Narrow with { CanViewRentalOrders = false }), 404, "not_found");
    }

    [Fact]
    public async Task Stamp_mismatch_is_409_and_the_returned_stamp_is_accepted()
    {
        Problem(await Preview(Order(1), Narrow,
            """{"kind":"order_performance_request","schemaVersion":"1.0","expectedStamp":"2000-01-01T00:00:00Z"}"""), 409, "revision_conflict");
        var stamp = Ok(await Preview(Order(1), Narrow)).Order.Stamp;
        Ok(await Preview(Order(1), Narrow,
            $$"""{"kind":"order_performance_request","schemaVersion":"1.0","expectedStamp":"{{stamp}}"}"""));
    }

    [Theory]
    [InlineData("""{"kind":"quotation_assessment_request","schemaVersion":"1.0"}""")]
    [InlineData("""{"kind":"order_performance_request","schemaVersion":"2.0"}""")]
    [InlineData("""{"kind":"order_performance_request","schemaVersion":"1.0","customerName":"x"}""")]
    [InlineData("""{"kind":"order_performance_request","schemaVersion":"1.0","expectedStamp":"yesterday"}""")]
    [InlineData("""{"kind":"order_performance_request","schemaVersion":"1.0","window":{"startDate":"2026-12-01","endDateExclusive":"2027-01-10"}}""")]
    [InlineData("""{"kind":"order_performance_request","schemaVersion":"1.0","window":{"startDate":"2027-01-20","endDateExclusive":"2027-01-10"}}""")]
    [InlineData("")]
    public async Task Bad_requests_are_400(string body)
        => Problem(await Preview(Order(1), Narrow, body), 400, "invalid_request");

    [Fact]
    public async Task Request_window_inside_the_order_is_used()
    {
        var r = Ok(await Preview(Order(1), Narrow,
            """{"kind":"order_performance_request","schemaVersion":"1.0","window":{"startDate":"2027-01-10","endDateExclusive":"2027-01-20"}}"""));
        Assert.Equal("request", r.Order.WindowSource);
        Assert.Equal("2027-01-10", r.Obligations[0].Segments[0].Period.StartDate);
    }

    [Fact]
    public async Task Evaluator_down_is_503_with_no_partial_result()
        => Problem(await Preview(Order(1), Narrow, evaluatorUrl: "http://127.0.0.1:9"), 503, "temporarily_unavailable");

    [Fact]
    public void Order_without_a_period_is_answered_from_the_order_terms_and_passes_validation()
    {
        var order = new EasyLift.Application.Features.Intelligence.Common.OrderTermsSnapshot(
            Order(1), "TP4-NOSTART", Guid.NewGuid(), RentalOrderStatus.Active, RateBasis.Monthly, null, null,
            new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc), null,
            new[] { new EasyLift.Application.Features.Intelligence.Common.OrderTermLineSnapshot(Guid.NewGuid(), 1, Guid.NewGuid(), 1m, 30000m, 5m, "line") });
        var day = new DateOnly(2027, 2, 15);
        var ob = EffectiveObligationBuilder.Build(order, null, null, day).Obligation!;
        var src = new EasyLift.Application.Features.Intelligence.Common.OrderSourcesSnapshot(
            Array.Empty<EasyLift.Application.Features.Intelligence.Common.OrderDeploymentSnapshot>(),
            Array.Empty<EasyLift.Application.Features.Intelligence.Common.OrderWorkSnapshot>(),
            Array.Empty<EasyLift.Application.Features.Intelligence.Common.OrderInvoiceSnapshot>(), true);
        var build = OrderInputBuilder.Build(ob, src, OrderFieldScope.Narrow, Guid.NewGuid(), Now.UtcDateTime, day);
        var ev = OrderPerformanceResultMapper.FromOrderTerms(build.Input, ob);
        Assert.Empty(OrderEvaluationValidator.Validate(build.Input, ev, ob));
        var r = OrderPerformanceResultMapper.Map(ob, build, ev, Narrow, OrderFieldScope.Narrow, Now.UtcDateTime);
        var seg = Assert.Single(r.Obligations[0].Segments);
        Assert.Equal(("not_assessable", "order_period_unknown"), (seg.State, seg.Reasons.Single()));
        Assert.Equal(1, r.BillingSummary.Counts.NotAssessable);
    }

    [Fact]
    public async Task Result_json_uses_the_contract_names()
    {
        var json = JsonSerializer.Serialize(Ok(await Preview(Order(1), Narrow)), IntelligenceJson.Options);
        Assert.Contains("\"kind\":\"order_performance_result\"", json);
        Assert.Contains("\"covered_alternate\":1", json);
        Assert.Contains("\"termsBasis\":\"current_known_terms\"", json);
        Assert.Contains("\"timezone\":\"Asia/Dubai\"", json);
        Assert.DoesNotContain("ev-", json);   // opaque evaluator keys never leave .NET
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
