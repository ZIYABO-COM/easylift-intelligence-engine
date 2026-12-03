using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Domain.Enums;
using EasyLift.Infrastructure.Intelligence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P01 step 3: the full preview path (read-only store on easylift_intel_test + the real private evaluator).
/// Needs: EASYLIFT_INTEL_READER_CS, EASYLIFT_EVALUATOR_URL (e.g. http://127.0.0.1:8090) and
/// EVALUATOR_SERVICE_TOKEN (the same token the evaluator was started with).
/// The clock is fixed at 3 Dec 2026 so results do not change over time.
/// </summary>
public sealed class PreviewServiceTests : IDisposable
{
    private static readonly Guid Qt0001 = Guid.Parse("40000000-0000-4000-8000-000000000001");
    private static readonly Guid Qt0003 = Guid.Parse("40000000-0000-4000-8000-000000000003");
    private static readonly Guid Qt0004 = Guid.Parse("40000000-0000-4000-8000-000000000004");
    private static readonly Guid Qt0005 = Guid.Parse("40000000-0000-4000-8000-000000000005");
    private static readonly PreviewAccess FullAccess = new(true, true, true);

    private const string Scenario = "\"scenario\":{\"startDate\":\"2027-01-10\",\"endDateExclusive\":\"2027-01-20\"}";

    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    public PreviewServiceTests()
    {
        (_provider, _scope) = Create(Environment.GetEnvironmentVariable("EASYLIFT_EVALUATOR_URL"));
    }

    private static (ServiceProvider, IServiceScope) Create(string? evaluatorUrl, string? token = null)
    {
        var cs = Environment.GetEnvironmentVariable("EASYLIFT_INTEL_READER_CS");
        if (string.IsNullOrWhiteSpace(cs) || !cs.Contains("easylift_intel_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Set EASYLIFT_INTEL_READER_CS to the reader connection string for easylift_intel_test.");
        if (string.IsNullOrWhiteSpace(evaluatorUrl))
            throw new InvalidOperationException("Set EASYLIFT_EVALUATOR_URL (for example http://127.0.0.1:8090).");

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:IntelligenceReader"] = cs,
            ["Intelligence:EvaluatorBaseUrl"] = evaluatorUrl,
            ["Intelligence:EvaluatorToken"] = token ?? Environment.GetEnvironmentVariable("EVALUATOR_SERVICE_TOKEN"),
            ["Intelligence:EvaluatorTimeoutSeconds"] = "5"
        }).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(new FixedClock(new DateTimeOffset(2026, 12, 3, 6, 0, 0, TimeSpan.Zero)));
        services.AddIntelligence(config, "PostgreSQL");
        var provider = services.BuildServiceProvider();
        return (provider, provider.CreateScope());
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    private Task<PreviewOutcome> Preview(Guid id, string body, PreviewAccess? access = null)
        => _scope.ServiceProvider.GetRequiredService<IQuotationPreviewService>()
            .PreviewAsync(id, body, access ?? FullAccess, CancellationToken.None);

    private static string Body(int revision, bool withScenario = true)
        => "{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":" + revision
           + (withScenario ? "," + Scenario : "") + "}";

    private static string Code(PreviewOutcome o) => Assert.IsType<ProblemDto>(o.Body).Code;

    // ── EL-T13 scope (service level; 401/403 are checked over HTTP) ──

    [Fact]
    public async Task Permitted_quote_returns_200_with_a_conditional_owned_plan()
    {
        var o = await Preview(Qt0001, Body(0));

        Assert.Equal(200, o.StatusCode);
        var r = Assert.IsType<AssessmentResultDto>(o.Body);
        Assert.Equal(Qt0001, r.QuotationId);
        Assert.Equal(0, r.QuotationRevision);
        Assert.Equal("assessed", r.AssessmentState);
        var plan = Assert.Single(r.Plans);
        Assert.Equal("conditional", plan.State);                     // TST-CR-01 verified + a same-category unit to confirm
        Assert.All(plan.Coverage, c => Assert.True(c.VerifiedUnits >= 1));
        Assert.All(plan.Coverage, c => Assert.True(c.VerifiedUnits + c.ConditionalUnits <= c.RequiredUnits));
        Assert.Single(r.Requirements);                               // the charge line is not a requirement
    }

    [Fact]
    public async Task Unknown_quote_returns_404()
    {
        var o = await Preview(Guid.NewGuid(), Body(0));
        Assert.Equal(404, o.StatusCode);
        Assert.Equal("not_found", Code(o));
    }

    [Fact]
    public async Task Out_of_scope_quote_gets_the_same_404_as_a_missing_one()
    {
        var noQuoteAccess = new PreviewAccess(false, true, true);
        var outOfScope = await Preview(Qt0001, Body(0), noQuoteAccess);
        var missing = await Preview(Guid.NewGuid(), Body(0));

        Assert.Equal(404, outOfScope.StatusCode);
        var a = Assert.IsType<ProblemDto>(outOfScope.Body);
        var b = Assert.IsType<ProblemDto>(missing.Body);
        Assert.Equal(b.Code, a.Code);
        Assert.Equal(b.Message, a.Message);                          // nothing reveals that the quote exists
    }

    // ── EL-T05 revision ──

    [Fact]
    public async Task Stale_expected_revision_returns_409()
    {
        var o = await Preview(Qt0001, Body(1));
        Assert.Equal(409, o.StatusCode);
        Assert.Equal("revision_conflict", Code(o));
    }

    [Fact]
    public async Task Historical_revision_stays_pinned()
    {
        var o = await Preview(Qt0003, Body(0));
        Assert.Equal(200, o.StatusCode);
        var r = Assert.IsType<AssessmentResultDto>(o.Body);
        Assert.Equal(Qt0003, r.QuotationId);
        Assert.Equal(0, r.QuotationRevision);
    }

    // ── EL-T06 insufficient evidence ──

    [Fact]
    public async Task Quote_without_selected_equipment_is_insufficient_evidence()
    {
        var o = await Preview(Qt0005, Body(0));
        Assert.Equal(200, o.StatusCode);
        var r = Assert.IsType<AssessmentResultDto>(o.Body);
        Assert.Equal("insufficient_evidence", r.AssessmentState);
        Assert.Null(Assert.Single(r.Requirements).RequiredUnits);
        Assert.Contains(r.Plans.Single().Reasons, x => x.Code == "requirement_unresolved");
    }

    [Fact]
    public async Task Without_dates_valid_until_is_not_used_as_the_rental_period()
    {
        var o = await Preview(Qt0001, Body(0, withScenario: false));
        Assert.Equal(200, o.StatusCode);
        var r = Assert.IsType<AssessmentResultDto>(o.Body);
        Assert.Equal("insufficient_evidence", r.AssessmentState);
        Assert.Null(r.ServiceWindow);
        Assert.Contains(r.Plans.Single().Reasons, x => x.Code == "dates_unverified");
    }

    [Fact]
    public async Task Revision_that_lost_its_unit_shows_a_hint_only()
    {
        var o = await Preview(Qt0004, Body(1));
        var r = Assert.IsType<AssessmentResultDto>(o.Body);
        Assert.Null(Assert.Single(r.Requirements).RequiredUnits);    // never auto-filled
        Assert.Contains(r.Evidence, e => e.EvidenceId == "e-hint-1" && e.Label.Contains("TST-CR-01"));
    }

    // ── Invalid requests -> 400 ──

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":0,\"extra\":1}")]
    [InlineData("{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"2.0\",\"expectedRevision\":0}")]
    [InlineData("{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\"}")]
    [InlineData("{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":\"0\"}")]
    [InlineData("{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":0,\"scenario\":{\"startDate\":\"2027-01-20\",\"endDateExclusive\":\"2027-01-10\"}}")]
    [InlineData("{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":0,\"scenario\":{\"startDate\":\"10/01/2027\",\"endDateExclusive\":\"2027-01-20\"}}")]
    [InlineData("{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":0,\"scenario\":{\"startDate\":\"2027-01-01\",\"endDateExclusive\":\"2028-06-01\"}}")]
    public async Task Invalid_request_returns_400(string body)
    {
        var o = await Preview(Qt0001, body);
        Assert.Equal(400, o.StatusCode);
        Assert.Equal("invalid_request", Code(o));
    }

    // ── Evaluator problems -> safe 503 ──

    [Fact]
    public async Task Evaluator_down_returns_503()
    {
        var (provider, scope) = Create("http://127.0.0.1:1");
        using (provider)
        using (scope)
        {
            var o = await scope.ServiceProvider.GetRequiredService<IQuotationPreviewService>()
                .PreviewAsync(Qt0001, Body(0), FullAccess, CancellationToken.None);
            Assert.Equal(503, o.StatusCode);
            Assert.Equal("temporarily_unavailable", Code(o));
        }
    }

    [Fact]
    public async Task Wrong_service_token_returns_503()
    {
        var (provider, scope) = Create(Environment.GetEnvironmentVariable("EASYLIFT_EVALUATOR_URL"), token: "wrong-token");
        using (provider)
        using (scope)
        {
            var o = await scope.ServiceProvider.GetRequiredService<IQuotationPreviewService>()
                .PreviewAsync(Qt0001, Body(0), FullAccess, CancellationToken.None);
            Assert.Equal(503, o.StatusCode);
        }
    }

    // ── Output safety and no side effects ──

    [Fact]
    public async Task Public_answer_is_valid_json_with_required_nulls_and_safe_links()
    {
        var o = await Preview(Qt0001, Body(0), new PreviewAccess(true, false, false));
        var json = JsonSerializer.Serialize(o.Body, IntelligenceJson.Options);
        using var doc = JsonDocument.Parse(json);

        Assert.Equal("assessment_result", doc.RootElement.GetProperty("kind").GetString());
        Assert.True(doc.RootElement.TryGetProperty("nextAction", out _));
        Assert.DoesNotContain("TST-RO-", json);                       // no order numbers without rental order access
        foreach (var e in doc.RootElement.GetProperty("evidence").EnumerateArray())
            if (e.TryGetProperty("href", out var href))
                Assert.StartsWith("/quotations/", href.GetString());
    }

    [Fact]
    public async Task Preview_changes_nothing()
    {
        var store = _scope.ServiceProvider.GetRequiredService<IIntelligenceReadStore>();
        var before = await store.GetQuotationAsync(Qt0001, CancellationToken.None);

        for (var i = 0; i < 3; i++) await Preview(Qt0001, Body(0));
        await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => CreateAndPreview()));

        var after = await store.GetQuotationAsync(Qt0001, CancellationToken.None);
        Assert.Equal(before!.Status, after!.Status);
        Assert.Equal(before.RevisionNumber, after.RevisionNumber);
        Assert.Equal(before.Lines.Count, after.Lines.Count);
        Assert.Equal(QuotationStatus.Approved, after.Status);
    }

    private static async Task CreateAndPreview()
    {
        var (provider, scope) = Create(Environment.GetEnvironmentVariable("EASYLIFT_EVALUATOR_URL"));
        using (provider)
        using (scope)
        {
            var o = await scope.ServiceProvider.GetRequiredService<IQuotationPreviewService>()
                .PreviewAsync(Qt0001, Body(0), FullAccess, CancellationToken.None);
            Assert.Equal(200, o.StatusCode);
        }
    }

    private sealed class FixedClock : TimeProvider
    {
        private readonly DateTimeOffset _now;
        public FixedClock(DateTimeOffset now) => _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
    }
}