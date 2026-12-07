using System.Net;
using System.Reflection;
using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Infrastructure.Intelligence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P03 EL-W03-02 (EL-K02): release engineering cases that were not yet proved as automated tests.
///  - EL-T19: every rejected request (400) and every out-of-scope request (404) makes NO database read and NO evaluator call.
///  - EL-T18: the call to the private evaluator carries only the service token: no user token, no cookie,
///            no database credentials in the headers or the payload; exactly one private call per accepted request.
///  - EL-T20: evaluator deadline -> 503 (no partial answer); recovery -> a fresh request gives the same decision.
///  - Cancellation: a caller who cancels gets a cancellation, not a 503 and not a result.
/// EL-T19 tests need no database. EL-T18 / EL-T20 tests read easylift_intel_test as the reader
/// (EASYLIFT_INTEL_READER_CS) and the recovery test also calls the real evaluator
/// (EASYLIFT_EVALUATOR_URL, EVALUATOR_SERVICE_TOKEN).
/// </summary>
public sealed class ReleaseK02Tests
{
    private static readonly Guid Qt0001 = Guid.Parse("40000000-0000-4000-8000-000000000001");
    private static readonly PreviewAccess FullAccess = new(true, true, true);
    private const string ValidBody =
        "{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":0," +
        "\"scenario\":{\"startDate\":\"2027-01-10\",\"endDateExclusive\":\"2027-01-20\"}}";
    private const string TestServiceToken = "svc-token-used-only-in-this-test";

    // ── helpers ────────────────────────────────────────────────────────────────

    private static (ServiceProvider Provider, IServiceScope Scope) Create(bool realDatabase, Action<IServiceCollection>? overrides, ILoggerProvider? logs = null)
    {
        var cs = realDatabase
            ? Environment.GetEnvironmentVariable("EASYLIFT_INTEL_READER_CS")
            : "Host=127.0.0.1;Port=1;Database=easylift_intel_test;Username=easylift_intel_reader;Password=unused";
        if (string.IsNullOrWhiteSpace(cs) || !cs.Contains("easylift_intel_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Set EASYLIFT_INTEL_READER_CS to the reader connection string for easylift_intel_test.");

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:IntelligenceReader"] = cs,
            ["Intelligence:EvaluatorBaseUrl"] = "http://127.0.0.1:9",
            ["Intelligence:EvaluatorToken"] = TestServiceToken,
            ["Intelligence:EvaluatorTimeoutSeconds"] = "5"
        }).Build();

        var services = new ServiceCollection();
        services.AddLogging(b => { if (logs is not null) b.AddProvider(logs); });
        services.AddSingleton<TimeProvider>(new FixedClock(new DateTimeOffset(2026, 12, 3, 6, 0, 0, TimeSpan.Zero)));
        services.AddIntelligence(config, "PostgreSQL");
        overrides?.Invoke(services);                       // later registrations win
        var provider = services.BuildServiceProvider();
        return (provider, provider.CreateScope());
    }

    private static Task<PreviewOutcome> Preview(IServiceScope scope, string body, PreviewAccess access, CancellationToken ct = default)
        => scope.ServiceProvider.GetRequiredService<IQuotationPreviewService>().PreviewAsync(Qt0001, body, access, ct);

    private static IIntelligenceEvaluatorClient Client(HttpMessageHandler handler, string baseUrl, string token, int timeoutSeconds = 5)
        => new EvaluatorHttpClient(new HttpClient(handler) { BaseAddress = new Uri(baseUrl), Timeout = TimeSpan.FromSeconds(timeoutSeconds) }, token);

    // ── EL-T19: rejected requests do not reach the database or the evaluator ──

    public static TheoryData<string, string> RejectedBodies => new()
    {
        { "empty body", "" },
        { "not JSON", "not json" },
        { "wrong kind", "{\"kind\":\"something_else\",\"schemaVersion\":\"1.0\",\"expectedRevision\":0}" },
        { "unsupported schema version", "{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"2.0\",\"expectedRevision\":0}" },
        { "negative revision", "{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":-1}" },
        { "bad date format", "{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":0,\"scenario\":{\"startDate\":\"10/01/2027\",\"endDateExclusive\":\"2027-01-20\"}}" },
        { "end before start", "{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":0,\"scenario\":{\"startDate\":\"2027-01-20\",\"endDateExclusive\":\"2027-01-10\"}}" },
        { "window longer than 366 days", "{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":0,\"scenario\":{\"startDate\":\"2027-01-01\",\"endDateExclusive\":\"2028-01-03\"}}" },
        { "date outside the supported range", "{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":0,\"scenario\":{\"startDate\":\"1999-12-01\",\"endDateExclusive\":\"1999-12-10\"}}" },
    };

    [Theory]
    [MemberData(nameof(RejectedBodies))]
    public async Task EL_T19_rejected_request_gives_400_without_any_read_or_evaluator_call(string name, string body)
    {
        var counter = new CallCounter();
        var (provider, scope) = Create(realDatabase: false, s => ReplaceDownstreamWithTraps(s, counter));
        using (provider)
        using (scope)
        {
            var o = await Preview(scope, body, FullAccess);

            Assert.True(o.StatusCode == 400, $"{name}: expected 400, got {o.StatusCode}");
            Assert.Equal("invalid_request", Assert.IsType<ProblemDto>(o.Body).Code);
            Assert.Equal(0, counter.Count);                           // no read, no private call
        }
    }

    [Fact]
    public async Task EL_T19_out_of_scope_request_gives_404_without_any_read_or_evaluator_call()
    {
        var counter = new CallCounter();
        var (provider, scope) = Create(realDatabase: false, s => ReplaceDownstreamWithTraps(s, counter));
        using (provider)
        using (scope)
        {
            var o = await Preview(scope, ValidBody, new PreviewAccess(false, true, true));

            Assert.Equal(404, o.StatusCode);
            Assert.Equal(0, counter.Count);
        }
    }

    // ── EL-T18: what the private call carries ──

    [Fact]
    public async Task EL_T18_private_call_carries_only_the_service_token_and_no_credentials()
    {
        var capture = new ScriptedHandler { Mode = HandlerMode.Answer503 };
        var (provider, scope) = Create(realDatabase: true,
            s => s.AddSingleton(Client(capture, "http://127.0.0.1:9", TestServiceToken)));
        using (provider)
        using (scope)
        {
            var o = await Preview(scope, ValidBody, FullAccess);
            Assert.Equal(503, o.StatusCode);                              // the stand-in evaluator answered 503
        }

        var call = Assert.Single(capture.Calls);                           // exactly ONE private call per accepted request
        Assert.Equal(HttpMethod.Post, call.Method);
        Assert.Equal("/internal/v1/quotation-assessments:evaluate", call.Path);
        Assert.Equal(TestServiceToken, call.ServiceToken);
        Assert.False(call.HasAuthorization, "the user's bearer token must never be forwarded");
        Assert.False(call.HasCookie, "no browser cookie may be forwarded");

        var readerCs = Environment.GetEnvironmentVariable("EASYLIFT_INTEL_READER_CS")!;
        var readerPassword = readerCs.Split(';')
            .Select(p => p.Split('=', 2))
            .Where(kv => kv.Length == 2 && kv[0].Trim().Equals("Password", StringComparison.OrdinalIgnoreCase))
            .Select(kv => kv[1]).FirstOrDefault();

        foreach (var forbidden in new[] { "Bearer", "Password=", "Host=", "Username=", "easylift_intel_reader", TestServiceToken })
            Assert.DoesNotContain(forbidden, call.Body, StringComparison.OrdinalIgnoreCase);
        if (!string.IsNullOrEmpty(readerPassword) && readerPassword.Length >= 4)
            Assert.DoesNotContain(readerPassword, call.Body, StringComparison.Ordinal);
    }

    // ── EL-T20: deadline and recovery ──

    [Fact]
    public async Task EL_T20_evaluator_past_its_deadline_gives_503_quickly_and_no_partial_answer()
    {
        var slow = new ScriptedHandler { Mode = HandlerMode.Hang };
        var (provider, scope) = Create(realDatabase: true,
            s => s.AddSingleton(Client(slow, "http://127.0.0.1:9", TestServiceToken, timeoutSeconds: 1)));
        using (provider)
        using (scope)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var o = await Preview(scope, ValidBody, FullAccess);
            watch.Stop();

            Assert.Equal(503, o.StatusCode);
            Assert.Equal("temporarily_unavailable", Assert.IsType<ProblemDto>(o.Body).Code);   // no plans, no partial result
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"deadline not applied: {watch.Elapsed}");
        }
    }

    [Fact]
    public async Task EL_T20_after_the_evaluator_recovers_a_fresh_request_gives_the_same_decision()
    {
        var url = Environment.GetEnvironmentVariable("EASYLIFT_EVALUATOR_URL");
        var token = Environment.GetEnvironmentVariable("EVALUATOR_SERVICE_TOKEN");
        Assert.False(string.IsNullOrWhiteSpace(url), "Set EASYLIFT_EVALUATOR_URL");
        Assert.False(string.IsNullOrWhiteSpace(token), "Set EVALUATOR_SERVICE_TOKEN");

        var handler = new ScriptedHandler { Mode = HandlerMode.Forward, InnerHandler = new HttpClientHandler() };
        var (provider, scope) = Create(realDatabase: true, s => s.AddSingleton(Client(handler, url!, token!)));
        using (provider)
        using (scope)
        {
            var before = await Preview(scope, ValidBody, FullAccess);              // healthy
            handler.Mode = HandlerMode.ConnectionFailure;
            var during = await Preview(scope, ValidBody, FullAccess);              // outage
            handler.Mode = HandlerMode.Forward;
            var after = await Preview(scope, ValidBody, FullAccess);               // recovered

            Assert.Equal(200, before.StatusCode);
            Assert.Equal(503, during.StatusCode);
            Assert.Equal(200, after.StatusCode);
            var b = Assert.IsType<AssessmentResultDto>(before.Body);
            var a = Assert.IsType<AssessmentResultDto>(after.Body);
            Assert.Equal(b.AssessmentState, a.AssessmentState);
            Assert.Equal(JsonSerializer.Serialize(b.Plans), JsonSerializer.Serialize(a.Plans));   // same decision after recovery
        }
    }

    // ── Cancellation (EL-T20 / EL-T21 engineering part) ──

    [Fact]
    public async Task Cancelled_request_is_cancelled_not_turned_into_503()
    {
        var slow = new ScriptedHandler { Mode = HandlerMode.Hang };
        var (provider, scope) = Create(realDatabase: true,
            s => s.AddSingleton(Client(slow, "http://127.0.0.1:9", TestServiceToken, timeoutSeconds: 30)));
        using (provider)
        using (scope)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Preview(scope, ValidBody, FullAccess, cts.Token));
        }
    }

    // ── EL-T25 / F-P03-01: every outcome is logged once with its correlation ID, and nothing else ──

    [Fact]
    public async Task EL_T25_every_outcome_is_logged_with_its_correlation_id_and_no_request_content()
    {
        var logs = new CapturingLoggerProvider();
        var counter = new CallCounter();
        var (provider, scope) = Create(realDatabase: false, s => ReplaceDownstreamWithTraps(s, counter), logs);
        using (provider)
        using (scope)
        {
            var bad = await Preview(scope, "{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"2.0\",\"expectedRevision\":0}", FullAccess);
            var hidden = await Preview(scope, ValidBody, new PreviewAccess(false, true, true));
            var failed = await Preview(scope, ValidBody, FullAccess);     // first downstream call hits a trap -> 503

            foreach (var (outcome, status, code) in new[] { (bad, 400, "invalid_request"), (hidden, 404, "not_found"), (failed, 503, "temporarily_unavailable") })
            {
                Assert.Equal(status, outcome.StatusCode);
                var id = Assert.IsType<ProblemDto>(outcome.Body).CorrelationId.ToString();
                var line = Assert.Single(logs.Lines, l => l.Level == LogLevel.Information && l.Text.Contains(id));
                Assert.Contains($"status {status}", line.Text);
                Assert.Contains($"outcome {code}", line.Text);
            }
        }

        foreach (var l in logs.Lines)
        {
            Assert.DoesNotContain("quotation_assessment_request", l.Text);     // no request body
            Assert.DoesNotContain("2027-01-10", l.Text);                       // no scenario content
            Assert.DoesNotContain(TestServiceToken, l.Text);                   // no token
        }
    }

    [Fact]
    public async Task EL_T25_success_is_logged_with_its_correlation_id()
    {
        var url = Environment.GetEnvironmentVariable("EASYLIFT_EVALUATOR_URL");
        var token = Environment.GetEnvironmentVariable("EVALUATOR_SERVICE_TOKEN");
        Assert.False(string.IsNullOrWhiteSpace(url), "Set EASYLIFT_EVALUATOR_URL");
        Assert.False(string.IsNullOrWhiteSpace(token), "Set EVALUATOR_SERVICE_TOKEN");

        var logs = new CapturingLoggerProvider();
        var (provider, scope) = Create(realDatabase: true,
            s => s.AddSingleton(Client(new HttpClientHandler(), url!, token!)), logs);
        using (provider)
        using (scope)
        {
            var ok = await Preview(scope, ValidBody, FullAccess);
            Assert.Equal(200, ok.StatusCode);
            var r = Assert.IsType<AssessmentResultDto>(ok.Body);
            var line = Assert.Single(logs.Lines, l => l.Level == LogLevel.Information && l.Text.Contains(r.CorrelationId.ToString()));
            Assert.Contains("status 200", line.Text);
            Assert.Contains($"outcome {r.AssessmentState}", line.Text);
            Assert.DoesNotContain(token!, line.Text);
        }
    }

    // ── test doubles ───────────────────────────────────────────────────────────

    private static void ReplaceDownstreamWithTraps(IServiceCollection s, CallCounter counter)
    {
        s.AddScoped(_ => TrapProxy<IIntelligenceReadStore>.Create(counter));
        s.AddScoped(_ => TrapProxy<IIntelligenceSupplyReadStore>.Create(counter));
        s.AddScoped(_ => TrapProxy<IIntelligenceFinanceReadStore>.Create(counter));
        s.AddSingleton(_ => TrapProxy<IIntelligenceEvaluatorClient>.Create(counter));
    }

    public sealed class CallCounter
    {
        private int _count;
        public int Count => _count;
        public void Hit() => Interlocked.Increment(ref _count);
    }

    /// <summary>Any call on the interface is counted and then fails, so a test sees every downstream access.</summary>
    public class TrapProxy<T> : DispatchProxy where T : class
    {
        private CallCounter _counter = null!;

        public static T Create(CallCounter counter)
        {
            var proxy = DispatchProxy.Create<T, TrapProxy<T>>();
            ((TrapProxy<T>)(object)proxy)._counter = counter;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            _counter.Hit();
            throw new InvalidOperationException($"{typeof(T).Name}.{targetMethod?.Name} must not be called for this request.");
        }
    }

    private enum HandlerMode { Answer503, Hang, ConnectionFailure, Forward }

    private sealed record CapturedCall(HttpMethod Method, string Path, string? ServiceToken, bool HasAuthorization, bool HasCookie, string Body);

    private sealed class ScriptedHandler : DelegatingHandler
    {
        public volatile HandlerMode ModeValue;
        public HandlerMode Mode { get => ModeValue; set => ModeValue = value; }
        public List<CapturedCall> Calls { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
            lock (Calls)
                Calls.Add(new CapturedCall(request.Method, request.RequestUri!.AbsolutePath,
                    request.Headers.TryGetValues("X-Service-Token", out var t) ? t.FirstOrDefault() : null,
                    request.Headers.Authorization is not null, request.Headers.Contains("Cookie"), body));

            switch (Mode)
            {
                case HandlerMode.Answer503:
                    return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                case HandlerMode.Hang:
                    await Task.Delay(TimeSpan.FromSeconds(60), ct);
                    return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                case HandlerMode.ConnectionFailure:
                    throw new HttpRequestException("simulated connection failure");
                default:
                    return await base.SendAsync(request, ct);
            }
        }
    }

    private sealed record LogLine(LogLevel Level, string Text);

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        private readonly List<LogLine> _lines = new();
        public IReadOnlyList<LogLine> Lines { get { lock (_lines) return _lines.ToList(); } }
        public ILogger CreateLogger(string categoryName) => new Capture(this);
        public void Dispose() { }

        private sealed class Capture(CapturingLoggerProvider owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                lock (owner._lines) owner._lines.Add(new LogLine(logLevel, formatter(state, exception)));
            }
        }
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
