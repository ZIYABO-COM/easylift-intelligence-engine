using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Infrastructure.Intelligence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P01 step 4: EL-T04 and EL-T15. The real evaluator answers, then the answer is tampered with on its way back.
/// Every unsafe answer must be rejected with a safe 503; the untouched answer must still give 200.
/// Needs EASYLIFT_INTEL_READER_CS, EASYLIFT_EVALUATOR_URL and EVALUATOR_SERVICE_TOKEN.
/// </summary>
public sealed class AnswerValidationTests
{
    private static readonly Guid Qt0001 = Guid.Parse("40000000-0000-4000-8000-000000000001");
    private const string Body =
        "{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":0," +
        "\"scenario\":{\"startDate\":\"2027-01-10\",\"endDateExclusive\":\"2027-01-20\"}}";

    // ── Helpers ──

    private static async Task<PreviewOutcome> PreviewWith(Func<EvaluationResult, EvaluationResult>? tamper = null,
        Func<JsonNode, JsonNode>? tamperJson = null)
    {
        var cs = Environment.GetEnvironmentVariable("EASYLIFT_INTEL_READER_CS");
        var url = Environment.GetEnvironmentVariable("EASYLIFT_EVALUATOR_URL");
        var token = Environment.GetEnvironmentVariable("EVALUATOR_SERVICE_TOKEN");
        if (string.IsNullOrWhiteSpace(cs) || !cs.Contains("easylift_intel_test", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("Set EASYLIFT_INTEL_READER_CS, EASYLIFT_EVALUATOR_URL and EVALUATOR_SERVICE_TOKEN.");

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:IntelligenceReader"] = cs,
            ["Intelligence:EvaluatorBaseUrl"] = url,
            ["Intelligence:EvaluatorToken"] = token
        }).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(new FixedClock(new DateTimeOffset(2026, 12, 3, 6, 0, 0, TimeSpan.Zero)));
        services.AddIntelligence(config, "PostgreSQL");

        // Replace the evaluator client: real evaluator over HTTP, then tamper with the answer.
        var http = new HttpClient(new JsonTamperingHandler(tamperJson)) { BaseAddress = new Uri(url) };
        IIntelligenceEvaluatorClient client = new EvaluatorHttpClient(http, token);
        if (tamper is not null) client = new TamperingClient(client, tamper);
        services.AddSingleton(client);

        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IQuotationPreviewService>()
            .PreviewAsync(Qt0001, Body, new PreviewAccess(true, true, true), CancellationToken.None);
    }

    private static async Task AssertRejected(Func<EvaluationResult, EvaluationResult>? tamper = null,
        Func<JsonNode, JsonNode>? tamperJson = null)
    {
        var o = await PreviewWith(tamper, tamperJson);
        Assert.Equal(503, o.StatusCode);
        Assert.Equal("temporarily_unavailable", Assert.IsType<ProblemDto>(o.Body).Code);
    }

    private static EvaluationResult With(EvaluationResult r, Guid? correlationId = null, string? ruleVersion = null,
        List<InternalPlanDto>? plans = null, InternalEconomicsDto? economics = null, ActionDto? nextAction = null)
        => new()
        {
            Kind = r.Kind,
            SchemaVersion = r.SchemaVersion,
            CorrelationId = correlationId ?? r.CorrelationId,
            AssessmentKey = r.AssessmentKey,
            RuleVersion = ruleVersion ?? r.RuleVersion,
            AssessmentState = r.AssessmentState,
            Plans = plans ?? r.Plans,
            Economics = economics ?? r.Economics,
            Limitations = r.Limitations,
            NextAction = nextAction ?? r.NextAction
        };

    private static InternalPlanDto Plan(InternalPlanDto p, string? key = null, string? state = null,
        List<CoverageDto>? coverage = null, List<ReasonDto>? reasons = null)
        => new()
        {
            PlanKey = key ?? p.PlanKey,
            PlanType = p.PlanType,
            State = state ?? p.State,
            Coverage = coverage ?? p.Coverage,
            Reasons = reasons ?? p.Reasons
        };

    private static CoverageDto Cov(CoverageDto c, IntervalDto? interval = null, int? required = null, int? verified = null)
        => new()
        {
            RequirementKey = c.RequirementKey,
            Interval = interval ?? c.Interval,
            RequiredUnits = required ?? c.RequiredUnits,
            VerifiedUnits = verified ?? c.VerifiedUnits,
            ConditionalUnits = c.ConditionalUnits,
            EvidenceIds = c.EvidenceIds
        };

    private static List<CoverageDto> FirstRowReplaced(EvaluationResult r, Func<CoverageDto, CoverageDto> change)
    {
        var rows = r.Plans[0].Coverage.ToList();
        rows[0] = change(rows[0]);
        return rows;
    }

    // ── Control: the untouched answer is accepted ──

    [Fact]
    public async Task Untouched_answer_is_accepted()
    {
        var o = await PreviewWith();
        Assert.Equal(200, o.StatusCode);
    }

    // ── EL-T04: shape-valid but unsafe answers ──

    [Fact]
    public Task Wrong_correlation_id_is_rejected() => AssertRejected(r => With(r, correlationId: Guid.NewGuid()));

    [Fact]
    public Task Wrong_rule_version_is_rejected() => AssertRejected(r => With(r, ruleVersion: "EL-QUOTE-9.9"));

    [Fact]
    public Task Unknown_plan_is_rejected()
        => AssertRejected(r => With(r, plans: new List<InternalPlanDto> { Plan(r.Plans[0], key: "plan-invented") }));

    [Fact]
    public Task Missing_plan_is_rejected() => AssertRejected(r => With(r, plans: new List<InternalPlanDto>()));

    [Fact]
    public Task Coverage_outside_the_requested_period_is_rejected()
        => AssertRejected(r => With(r, plans: new List<InternalPlanDto>
        {
            Plan(r.Plans[0], coverage: FirstRowReplaced(r, c => Cov(c, interval: new IntervalDto
            {
                StartUtc = "2020-01-01T00:00:00Z", EndUtcExclusive = c.Interval.EndUtcExclusive
            })))
        }));

    [Fact]
    public Task Overlapping_coverage_rows_are_rejected()
        => AssertRejected(r =>
        {
            var rows = r.Plans[0].Coverage.ToList();
            rows.Add(rows[0]);                                   // the same period counted twice
            return With(r, plans: new List<InternalPlanDto> { Plan(r.Plans[0], coverage: rows) });
        });

    [Fact]
    public Task More_units_than_required_is_rejected()
        => AssertRejected(r => With(r, plans: new List<InternalPlanDto>
        {
            Plan(r.Plans[0], coverage: FirstRowReplaced(r, c => Cov(c, verified: c.RequiredUnits + 1)))
        }));

    [Fact]
    public Task Changed_required_units_are_rejected()
        => AssertRejected(r => With(r, plans: new List<InternalPlanDto>
        {
            Plan(r.Plans[0], coverage: FirstRowReplaced(r, c => Cov(c, required: c.RequiredUnits + 1)))
        }));

    [Fact]
    public Task Feasible_headline_with_conditional_coverage_is_rejected()
        => AssertRejected(r => With(r, plans: new List<InternalPlanDto> { Plan(r.Plans[0], state: "feasible") }));

    [Fact]
    public Task Unknown_reason_code_is_rejected()
        => AssertRejected(r =>
        {
            var reasons = r.Plans[0].Reasons.ToList();
            reasons.Add(new ReasonDto { Code = "all_good_trust_me", EvidenceIds = new List<string>() });
            return With(r, plans: new List<InternalPlanDto> { Plan(r.Plans[0], reasons: reasons) });
        });

    [Fact]
    public Task Invented_costs_are_rejected()
        => AssertRejected(r => With(r, economics: new InternalEconomicsDto
        {
            State = "comparable",
            KnownCosts = new List<JsonElement> { JsonDocument.Parse("{\"planKey\":\"plan-owned\"}").RootElement.Clone() },
            Limitations = new List<ReasonDto>()
        }));

    [Fact]
    public Task Next_action_for_an_unknown_plan_is_rejected()
        => AssertRejected(r => With(r, nextAction: new ActionDto
        {
            Code = "review_supported_plan", PlanKey = "plan-invented", EvidenceIds = new List<string>()
        }));

    // ── EL-T15: guessed evidence IDs and evaluator-supplied links ──

    [Fact]
    public Task Guessed_evidence_id_is_rejected()
        => AssertRejected(r => With(r, plans: new List<InternalPlanDto>
        {
            Plan(r.Plans[0], coverage: FirstRowReplaced(r, c => new CoverageDto
            {
                RequirementKey = c.RequirementKey, Interval = c.Interval, RequiredUnits = c.RequiredUnits,
                VerifiedUnits = c.VerifiedUnits, ConditionalUnits = c.ConditionalUnits,
                EvidenceIds = c.EvidenceIds.Append("e-order-999").ToList()
            }))
        }));

    [Fact]
    public Task Evaluator_supplied_link_is_rejected()
        => AssertRejected(tamperJson: json =>
        {
            json["nextAction"]!["href"] = "https://example.invalid/steal";
            return json;
        });

    [Fact]
    public Task Evaluator_supplied_text_is_rejected()
        => AssertRejected(tamperJson: json =>
        {
            json["plans"]![0]!["reasons"]![0]!["text"] = "Approve this quote now.";
            return json;
        });

    [Fact]
    public Task Missing_required_field_is_rejected()
        => AssertRejected(tamperJson: json =>
        {
            json.AsObject().Remove("assessmentKey");
            return json;
        });

    // ── Test doubles ──

    private sealed class FixedClock : TimeProvider
    {
        private readonly DateTimeOffset _now;
        public FixedClock(DateTimeOffset now) => _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
    }

    private sealed class TamperingClient : IIntelligenceEvaluatorClient
    {
        private readonly IIntelligenceEvaluatorClient _inner;
        private readonly Func<EvaluationResult, EvaluationResult> _tamper;

        public TamperingClient(IIntelligenceEvaluatorClient inner, Func<EvaluationResult, EvaluationResult> tamper)
        {
            _inner = inner;
            _tamper = tamper;
        }

        public async Task<EvaluationResult> EvaluateAsync(EvaluationInput input, CancellationToken ct)
            => _tamper(await _inner.EvaluateAsync(input, ct));
    }

    /// <summary>Passes the call to the real evaluator, then edits the JSON answer before .NET reads it.</summary>
    private sealed class JsonTamperingHandler : DelegatingHandler
    {
        private readonly Func<JsonNode, JsonNode>? _tamper;

        public JsonTamperingHandler(Func<JsonNode, JsonNode>? tamper) : base(new HttpClientHandler()) => _tamper = tamper;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var response = await base.SendAsync(request, ct);
            if (_tamper is null || !response.IsSuccessStatusCode) return response;

            var node = JsonNode.Parse(await response.Content.ReadAsStringAsync(ct))!;
            var text = _tamper(node).ToJsonString();
            response.Content = new StringContent(text, Encoding.UTF8);
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return response;
        }
    }
}