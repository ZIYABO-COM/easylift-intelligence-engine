using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Orders;
using EasyLift.Infrastructure.Intelligence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P04 EL-W04-03: EL-T28 / EL-T29 end to end on the P04 fixtures (19_test_fixtures_p04_order_performance.sql):
/// read as the read-only reader -> effective obligation -> order_performance_input -> private evaluator ->
/// .NET validation. Expected states are the hand-checked oracles of contract section 9 (assessment date 15 Feb 2027).
/// Needs EASYLIFT_INTEL_READER_CS, EASYLIFT_EVALUATOR_URL and EVALUATOR_SERVICE_TOKEN (evaluator running).
/// </summary>
public sealed class OrderOracleTests : IDisposable
{
    private static readonly DateOnly Feb15 = new(2027, 2, 15);
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly IIntelligenceReadStore _p01;
    private readonly IIntelligenceOrderReadStore _orders;
    private readonly OrderEvaluatorHttpClient _evaluator;

    public OrderOracleTests()
    {
        var cs = Environment.GetEnvironmentVariable("EASYLIFT_INTEL_READER_CS");
        var url = Environment.GetEnvironmentVariable("EASYLIFT_EVALUATOR_URL");
        var token = Environment.GetEnvironmentVariable("EVALUATOR_SERVICE_TOKEN");
        if (string.IsNullOrWhiteSpace(cs) || string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("Set EASYLIFT_INTEL_READER_CS, EASYLIFT_EVALUATOR_URL and EVALUATOR_SERVICE_TOKEN.");
        if (!cs.Contains("easylift_intel_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("STOP: these tests may only run on easylift_intel_test.");
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:IntelligenceReader"] = cs })
            .Build();
        var services = new ServiceCollection();
        services.AddIntelligenceReadAccess(config, "PostgreSQL");
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
        _p01 = _scope.ServiceProvider.GetRequiredService<IIntelligenceReadStore>();
        _orders = _scope.ServiceProvider.GetRequiredService<IIntelligenceOrderReadStore>();
        _evaluator = new OrderEvaluatorHttpClient(new HttpClient { BaseAddress = new Uri(url), Timeout = TimeSpan.FromSeconds(5) }, token);
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    private static Guid Order(int n) => Guid.Parse($"43000000-0000-4000-8000-{n:D12}");

    /// <summary>The whole read -> evaluate -> validate path for one fixture order. Returns the validated segments.</summary>
    private async Task<(OrderInputBuild Build, OrderPerformanceEvaluation Answer)> Assess(int n)
    {
        var (order, sources, ob) = await _p01.InSnapshotAsync(async ct =>
        {
            var o = await _orders.GetOrderTermsAsync(Order(n), ct) ?? throw new InvalidOperationException($"fixture order {n} missing");
            var built = EffectiveObligationBuilder.Build(o, null, null, Feb15).Obligation!;
            var from = DateTime.SpecifyKind(built.WindowStart.AddDays(-1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            var to = DateTime.SpecifyKind(built.WindowEndExclusive.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            var s = await _orders.GetOrderSourcesAsync(o, from, to, ct);
            return (o, s, built);
        }, CancellationToken.None);

        var build = OrderInputBuilder.Build(ob, sources, OrderFieldScope.Narrow, Guid.NewGuid(),
            new DateTime(2027, 2, 15, 6, 0, 0, DateTimeKind.Utc), Feb15);
        var answer = await _evaluator.EvaluateAsync(build.Input, CancellationToken.None);
        Assert.Empty(OrderEvaluationValidator.Validate(build.Input, answer, ob));
        return (build, answer);
    }

    private async Task<SegmentResultDto> OnlySegment(int n) => Assert.Single((await Assess(n)).Answer.Segments);

    // ── EL-T28: S09 and negatives ──

    [Fact]
    public async Task S09_order_invoice_with_line_copy_is_covered_alternate_with_timesheet_and_invoice_evidence()
    {
        var (build, answer) = await Assess(1);
        var s = Assert.Single(answer.Segments);
        Assert.Equal("covered_alternate", s.State);
        Assert.Contains("alternate_coverage_fallback", answer.Limitations);
        var kinds = s.EvidenceKeys.Select(k => build.Keys.Evidence[k]).ToList();
        Assert.Contains(kinds, e => e.Kind == "timesheet" && e.Id == Guid.Parse("46000000-0000-4000-8000-000000000001"));
        Assert.Contains(kinds, e => e.Kind == "invoice" && e.Id == Guid.Parse("47000000-0000-4000-8000-000000000001"));
    }

    [Theory]
    [InlineData(2, "partial_match")]                 // S09-N1 invoice of another order
    [InlineData(3, "partial_match")]                 // S09-N2 other customer
    [InlineData(4, "partial_match")]                 // S09-N3 February period
    [InlineData(5, "partial_match")]                 // S09-N4 Direct invoice
    [InlineData(6, "overlapping_coverage")]          // S09-N5 two confirmed order invoices
    [InlineData(7, "obligation_not_demonstrated")]   // S09-N6 edited line rate
    [InlineData(9, "obligation_not_demonstrated")]   // S09-N8 two identical copies
    public async Task S09_negatives_are_never_covered(int n, string reason)
    {
        var s = await OnlySegment(n);
        Assert.Equal("reconciliation_required", s.State);
        Assert.Contains(reason, s.ReasonCodes);
    }

    [Fact]
    public async Task S09_N7_only_the_copied_unit_is_covered()
    {
        var segments = (await Assess(8)).Answer.Segments;
        Assert.Equal(2, segments.Count);
        Assert.Equal("covered_alternate", segments[0].State);
        Assert.Equal(("reconciliation_required", "obligation_not_demonstrated"), (segments[1].State, segments[1].ReasonCodes.Single()));
    }

    // ── EL-T29: S10 ──

    [Fact]
    public async Task S10a_draft_only_is_pending_draft()
        => Assert.Equal("pending_draft", (await OnlySegment(10)).State);

    [Fact]
    public async Task S10b_complete_facts_without_invoice_is_a_verified_gap_with_amount_withheld()
    {
        var (_, answer) = await Assess(11);
        Assert.Equal("verified_gap", Assert.Single(answer.Segments).State);
        Assert.True(answer.Quantification.Withheld);
        Assert.Equal("basis_not_approved", answer.Quantification.Reason);
        Assert.Empty(answer.Quantification.Gaps);
    }

    [Fact]
    public async Task S10b_N1_unlinked_mobilization_is_not_a_gap()
        => Assert.Equal(new[] { "deployment_link_missing" }, (await OnlySegment(12)).ReasonCodes);

    [Fact]
    public async Task S10b_N2_submitted_timesheet_is_not_a_gap()
        => Assert.Equal(new[] { "work_not_approved" }, (await OnlySegment(13)).ReasonCodes);

    // ── direct billing, period open, unsupported basis ──

    [Fact]
    public async Task Direct_timesheet_invoice_is_covered_confirmed()
        => Assert.Equal("covered_confirmed", (await OnlySegment(14)).State);

    [Fact]
    public async Task February_order_assessed_on_15_February_is_period_open()
    {
        var s = await OnlySegment(15);
        Assert.Equal(("period_open", "period_not_ended", "await_period_end"), (s.State, s.ReasonCodes.Single(), s.NextCheck));
    }

    [Fact]
    public async Task Trip_order_is_not_assessable()
    {
        var (_, answer) = await Assess(16);
        Assert.Equal(("not_assessable", "rate_basis_unsupported"), (answer.Segments.Single().State, answer.Segments.Single().ReasonCodes.Single()));
        Assert.Contains("rate_basis_unsupported", answer.Limitations);
    }

    [Fact]
    public async Task Every_answer_keeps_the_fixed_limitations()
    {
        foreach (var n in new[] { 1, 11, 15 })
        {
            var (_, answer) = await Assess(n);
            Assert.Contains("historical_terms_unavailable", answer.Limitations);
            Assert.Contains("billing_schedule_unconfirmed", answer.Limitations);
            Assert.Contains("quantification_withheld", answer.Limitations);
        }
    }
}
