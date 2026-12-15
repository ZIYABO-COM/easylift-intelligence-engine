using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Orders;
using EasyLift.Application.Features.Intelligence.Queue;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Infrastructure.Intelligence;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static EasyLift.Intelligence.Tests.QueueTestData;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P06 EL-W06-03 / 04 / 05: the queue service end to end with in-memory candidates, CANNED P01 / P02 and P04 results
/// (service_level_canned_quotation, contract §2.3) and the REAL private evaluator (cross-language: .NET input -> Python
/// EL-QUEUE-1.0 -> .NET validation). Expected values = the hand-calculated oracle EL-S12_oracle_cases.json.
/// Needs EASYLIFT_EVALUATOR_URL and EVALUATOR_SERVICE_TOKEN (evaluator running). The live database / API version is
/// scripts/p06_api_checks.ps1.
/// </summary>
public sealed class PortfolioQueueServiceTests
{
    // ── fakes ──

    private sealed class Store : IIntelligenceReadStore, IIntelligenceQueueReadStore
    {
        public List<QueueQuotationCandidate> Quotes = new();
        public List<QueueOrderCandidate> Orders = new();
        public int QuoteReads, OrderReads, Snapshots;

        public async Task<T> InSnapshotAsync<T>(Func<CancellationToken, Task<T>> reads, CancellationToken ct) { Snapshots++; return await reads(ct); }
        public Task<QuotationSnapshot?> GetQuotationAsync(Guid quotationId, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<EquipmentSnapshot>> GetEquipmentAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<EquipmentSnapshot>> GetOwnedUnitsInCategoriesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<OrderCommitmentSnapshot>> GetOrderCommitmentsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<MobilizationSnapshot>> GetOpenMobilizationsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => throw new NotSupportedException();

        public Task<QueueCandidateRead<QueueQuotationCandidate>> GetQueueQuotationCandidatesAsync(DateTime validFromUtc, int bound, CancellationToken ct)
        {
            QuoteReads++;
            var open = Quotes.Where(q => q.ValidUntilUtc is null || q.ValidUntilUtc >= validFromUtc)
                .OrderBy(q => q.ValidUntilUtc is null).ThenBy(q => q.ValidUntilUtc).ThenBy(q => q.Number, StringComparer.Ordinal).ToList();
            return Task.FromResult(new QueueCandidateRead<QueueQuotationCandidate>(open.Count, open.Take(bound).ToList()));
        }

        public Task<QueueCandidateRead<QueueOrderCandidate>> GetQueueOrderCandidatesAsync(int bound, CancellationToken ct)
        {
            OrderReads++;
            var all = Orders.OrderBy(o => o.RentalStartUtc).ThenBy(o => o.Number, StringComparer.Ordinal).ToList();
            return Task.FromResult(new QueueCandidateRead<QueueOrderCandidate>(all.Count, all.Take(bound).ToList()));
        }
    }

    private sealed class Quotes : IQuotationPreviewService
    {
        public Dictionary<Guid, Func<PreviewOutcome>> Answers = new();
        public List<(Guid Id, string Body, PreviewAccess Access)> Calls = new();
        public Task<PreviewOutcome> PreviewAsync(Guid quotationId, string requestBody, PreviewAccess access, CancellationToken ct)
        {
            Calls.Add((quotationId, requestBody, access));
            return Task.FromResult(Answers.TryGetValue(quotationId, out var a) ? a() : UndatedResult(quotationId));
        }
    }

    private sealed class Orders : IOrderPerformancePreviewService
    {
        public Dictionary<Guid, Func<PreviewOutcome>> Answers = new();
        public List<(Guid Id, string Body, OrderPerformanceAccess Access)> Calls = new();
        public Task<PreviewOutcome> PreviewAsync(Guid orderId, string requestBody, OrderPerformanceAccess access, CancellationToken ct)
        {
            Calls.Add((orderId, requestBody, access));
            return Task.FromResult(Answers.TryGetValue(orderId, out var a) ? a() : O1Result(orderId));
        }
    }

    private sealed class Scripted : IQueueEvaluatorClient
    {
        public Func<PortfolioQueueInput, PortfolioQueueEvaluation> Answer = _ => throw new HttpRequestException("down");
        public Task<PortfolioQueueEvaluation> EvaluateAsync(PortfolioQueueInput input, CancellationToken ct) => Task.FromResult(Answer(input));
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(AssessedAt);
    }

    private static readonly QueuePageTokens Tokens = new(Enumerable.Range(7, 32).Select(i => (byte)i).ToArray());

    private static IQueueEvaluatorClient Live()
    {
        var url = Environment.GetEnvironmentVariable("EASYLIFT_EVALUATOR_URL");
        var token = Environment.GetEnvironmentVariable("EVALUATOR_SERVICE_TOKEN");
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("Set EASYLIFT_EVALUATOR_URL and EVALUATOR_SERVICE_TOKEN (evaluator running).");
        return new QueueEvaluatorHttpClient(new HttpClient { BaseAddress = new Uri(url), Timeout = TimeSpan.FromSeconds(5) }, token);
    }

    private sealed record Run(PreviewOutcome Outcome, Store Store, Quotes Quotes, Orders Orders);

    private static async Task<Run> Query(Store store, QueueAccess access, string body, Action<Quotes>? q = null, Action<Orders>? o = null,
        IQueueEvaluatorClient? evaluator = null)
    {
        var quotes = new Quotes();
        q?.Invoke(quotes);
        var orders = new Orders();
        o?.Invoke(orders);
        var svc = new PortfolioQueueService(store, store, quotes, orders, evaluator ?? Live(), Tokens, new Clock(),
            NullLogger<PortfolioQueueService>.Instance);
        return new Run(await svc.QueryAsync(body, access, CancellationToken.None), store, quotes, orders);
    }

    private static PortfolioQueueResultDto Result(PreviewOutcome o)
    {
        Assert.Equal(200, o.StatusCode);
        return Assert.IsType<PortfolioQueueResultDto>(o.Body);
    }

    private static string Json(object o) => JsonSerializer.Serialize(o, IntelligenceJson.Options);

    /// <summary>The JSON of a result without its per-request correlation ID.</summary>
    private static string Stable(PortfolioQueueResultDto r)
        => System.Text.RegularExpressions.Regex.Replace(Json(r), "\"correlationId\":\"[^\"]+\"", "");

    private static QueueResultGroupDto WithPosition(QueueResultGroupDto g, int position) => new()
    {
        Position = position, Anchor = g.Anchor, DecisionDate = g.DecisionDate, DecisionDateBasis = g.DecisionDateBasis, Findings = g.Findings
    };

    /// <summary>EL-S12 records: Q1 (canned dated), O1 (not actionable), O2 (verified gap).</summary>
    private static Store ElS12()
    {
        var s = new Store();
        s.Quotes.Add(Quote(1, Utc(2027, 1, 31)));
        s.Orders.Add(Order(1));
        s.Orders.Add(Order(2));
        return s;
    }

    private static void ElS12Answers(Quotes q) => q.Answers[QuoteId(1)] = () => Q1Result(QuoteId(1));
    private static void ElS12Answers(Orders o)
    {
        o.Answers[OrderId(1)] = () => O1Result(OrderId(1));
        o.Answers[OrderId(2)] = () => O2Result(OrderId(2));
    }

    // ── EL-S12 / EL-T31 ──

    [Fact]
    public async Task Q01_broad_caller_one_quote_group_with_two_findings_unrelated_order_omitted_order_first()
    {
        var r = await Query(ElS12(), Broad(), Request(), ElS12Answers, ElS12Answers);
        var res = Result(r.Outcome);
        Assert.Equal(new[] { "TP6-RO-02", "TP6-QT-01" }, res.Groups.Select(g => g.Anchor.Number));
        Assert.Equal(new[] { 1, 2 }, res.Groups.Select(g => g.Position));
        Assert.Equal($"/rental-orders/{OrderId(2)}", res.Groups[0].Anchor.Link);
        Assert.Equal($"/quotations/{QuoteId(1)}", res.Groups[1].Anchor.Link);
        Assert.Equal(("finance", "verified_gap"), (res.Groups[0].Findings.Single().ReviewerFunction, res.Groups[0].Findings.Single().Code));
        Assert.Equal(new[] { "operations", "procurement" }, res.Groups[1].Findings.Select(f => f.ReviewerFunction));
        Assert.Equal(("2027-01-25", "service_window_start"), (res.Groups[1].DecisionDate, res.Groups[1].DecisionDateBasis));
        Assert.Equal((1, "Sent"), (res.Groups[1].Anchor.Revision!.Value, res.Groups[1].Anchor.Status));
        Assert.Equal((2, 3, 1, 1, 1), (res.Counts.Groups, res.Counts.Findings, res.Counts.ByReviewerFunction.Operations,
            res.Counts.ByReviewerFunction.Procurement, res.Counts.ByReviewerFunction.Finance));
        Assert.Equal("complete", res.Completeness.State);
        Assert.Equal(new[] { "rules_unconfirmed" }, res.Limitations);
        Assert.Null(res.Page.NextPageToken);
        Assert.DoesNotContain("TP6-RO-01", Json(res));
        // the sources were called as the same caller, without a scenario, pinned to the revision / default window
        Assert.Equal("{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":1}", r.Quotes.Calls.Single().Body);
        Assert.Same(QuoteAccess, r.Quotes.Calls.Single().Access);
        Assert.All(r.Orders.Calls, c => Assert.Same(OrderAccess, c.Access));
    }

    [Fact]
    public async Task Q02_narrow_caller_sees_the_same_quote_group_and_nothing_from_orders()
    {
        var broad = Result((await Query(ElS12(), Broad(), Request(), ElS12Answers, ElS12Answers)).Outcome);
        var r = await Query(ElS12(), Narrow(), Request(), ElS12Answers, ElS12Answers);
        var res = Result(r.Outcome);
        Assert.Equal(0, r.Store.OrderReads);
        Assert.Empty(r.Orders.Calls);
        var group = Assert.Single(res.Groups);
        Assert.Equal(Json(WithPosition(broad.Groups[1], 1)), Json(group));
        Assert.Equal(new[] { "rental_order" }, res.Completeness.SourcesNotInScope);
        Assert.Equal(new[] { "rules_unconfirmed", "source_not_in_scope" }, res.Limitations);
        Assert.Equal((1, 2, 0), (res.Counts.Groups, res.Counts.Findings, res.Counts.ByReviewerFunction.Finance));
        var text = Json(res);
        foreach (var forbidden in new[] { "TP6-RO", "62000000", "verified_gap", "finance\":1" })
            Assert.DoesNotContain(forbidden, text);
    }

    [Fact]
    public async Task Q03_queue_permission_only_is_no_sources_in_scope_not_an_empty_queue()
    {
        var r = await Query(ElS12(), QueueOnly(), Request(), ElS12Answers, ElS12Answers);
        var res = Result(r.Outcome);
        Assert.Equal("no_sources_in_scope", res.Completeness.State);
        Assert.Empty(res.Groups);
        Assert.Equal((0, 0), (r.Store.QuoteReads, r.Store.OrderReads));
        Assert.Empty(r.Quotes.Calls);
    }

    [Fact]
    public async Task Q04_verified_empty_both_sources_in_scope_only_a_non_actionable_order()
    {
        var store = new Store();
        store.Orders.Add(Order(1));
        var res = Result((await Query(store, Broad(), Request(), null, ElS12Answers)).Outcome);
        Assert.Equal("complete", res.Completeness.State);
        Assert.Empty(res.Groups);
        Assert.Equal(0, res.Counts.Groups);
    }

    [Fact]
    public async Task Q05_Q06_real_undated_quotes_sales_finding_valid_until_basis_and_missing_date_last()
    {
        var store = new Store();
        store.Quotes.Add(Quote(5, Utc(2027, 1, 31)));
        store.Quotes.Add(Quote(6, null));
        store.Orders.Add(Order(2));
        var res = Result((await Query(store, Broad(), Request(), null, ElS12Answers)).Outcome);
        Assert.Equal(new[] { "TP6-RO-02", "TP6-QT-05", "TP6-QT-06" }, res.Groups.Select(g => g.Anchor.Number));
        Assert.Equal(("2027-01-31", "valid_until"), (res.Groups[1].DecisionDate, res.Groups[1].DecisionDateBasis));
        Assert.Equal(((string?)null, "none"), (res.Groups[2].DecisionDate, res.Groups[2].DecisionDateBasis));
        var f = res.Groups[1].Findings.Single();
        Assert.Equal(("dates_unverified", "confirm_requirements", "sales"), (f.Code, f.NextCheck, f.ReviewerFunction));
        Assert.Contains("quotation_dates_not_stored", res.Limitations);
    }

    [Fact]
    public async Task Q07_feasible_quote_is_not_actionable()
    {
        var store = new Store();
        store.Quotes.Add(Quote(7, Utc(2027, 1, 31)));
        var res = Result((await Query(store, Narrow(), Request(), q => q.Answers[QuoteId(7)] = () => FeasibleResult(QuoteId(7)))).Outcome);
        Assert.Empty(res.Groups);
        Assert.Equal("complete", res.Completeness.State);
    }

    [Fact]
    public async Task Q08_Q09_degraded_quote_and_failed_order_are_not_assessed_partial_never_empty()
    {
        var store = ElS12();
        var res = Result((await Query(store, Broad(), Request(),
            q => q.Answers[QuoteId(1)] = () => QuoteResult(QuoteId(1), 1, null, "insufficient_evidence",
                new[] { new Plan("plan-owned", "owned", "insufficient_evidence", "dates_unverified") }, "confirm_requirements", "plan-owned", "data_stale"),
            o => { o.Answers[OrderId(1)] = Unavailable503; o.Answers[OrderId(2)] = () => O2Result(OrderId(2)); })).Outcome);
        Assert.Equal("partial", res.Completeness.State);
        Assert.Equal(2, res.Completeness.NotAssessed);
        Assert.Equal(new[] { "TP6-RO-02" }, res.Groups.Select(g => g.Anchor.Number));
        Assert.Contains("candidates_not_assessed", res.Limitations);
    }

    [Fact]
    public async Task Q10_Q18_S13_bound_reached_counts_are_the_assessed_set_and_paging_7_7_6_neither_skips_nor_repeats()
    {
        var store = new Store();
        for (var i = 1; i <= 25; i++) store.Quotes.Add(Quote(100 + i, null, number: $"TP6-QB-{i:D2}"));
        var seen = new List<string>();
        string? token = null;
        var sizes = new List<int>();
        PortfolioQueueResultDto? first = null;
        do
        {
            // both sources active -> 20 per source (contract §3.2); 25 found, 20 assessed
            var res = Result((await Query(store, Broad(), Request(pageSize: 7, token: token))).Outcome);
            first ??= res;
            Assert.Equal(("partial", true, 20), (res.Completeness.State, res.Completeness.BoundReached, res.Counts.Groups));
            Assert.Equal(Json(first.Counts), Json(res.Counts));
            Assert.Contains("bound_reached", res.Limitations);
            sizes.Add(res.Groups.Count);
            Assert.Equal(seen.Count + 1, res.Groups.First().Position);
            seen.AddRange(res.Groups.Select(g => g.Anchor.Number));
            token = res.Page.NextPageToken;
        } while (token is not null);
        Assert.Equal(new[] { 7, 7, 6 }, sizes);
        Assert.Equal(Enumerable.Range(1, 20).Select(i => $"TP6-QB-{i:D2}"), seen);
    }

    [Fact]
    public async Task S08_23_groups_page_20_then_3_counts_identical()
    {
        var store = new Store();
        for (var i = 1; i <= 23; i++) store.Orders.Add(Order(200 + i, $"TP6-RO-{200 + i}", Utc(2027, 1, 1)));
        void Gaps(Orders o) { for (var i = 1; i <= 23; i++) { var id = OrderId(200 + i); o.Answers[id] = () => O2Result(id); } }
        // one source active (anchor filter) -> bound 40, all 23 assessed
        var p1 = Result((await Query(store, Broad(), Request(new[] { "rental_order" }), null, Gaps)).Outcome);
        Assert.Equal((20, 23), (p1.Groups.Count, p1.Counts.Groups));
        Assert.NotNull(p1.Page.NextPageToken);
        var p2 = Result((await Query(store, Broad(), Request(new[] { "rental_order" }, token: p1.Page.NextPageToken), null, Gaps)).Outcome);
        Assert.Equal(new[] { 21, 22, 23 }, p2.Groups.Select(g => g.Position));
        Assert.Null(p2.Page.NextPageToken);
        Assert.Equal(Json(p1.Counts), Json(p2.Counts));
    }

    [Fact]
    public async Task Q14_same_decision_date_quote_before_order_orders_by_number()
    {
        var store = new Store();
        store.Quotes.Add(Quote(14, Utc(2027, 1, 31)));
        store.Orders.Add(Order(31, "TP6-RO-31"));
        store.Orders.Add(Order(30, "TP6-RO-30"));
        var res = Result((await Query(store, Broad(), Request(),
            q => q.Answers[QuoteId(14)] = () => QuoteResult(QuoteId(14), 1, "2027-01-04", "assessed",
                new[] { new Plan("plan-owned", "owned", "conditional", "return_unconfirmed") }, "confirm_return", "plan-owned"),
            o => { o.Answers[OrderId(30)] = () => O2Result(OrderId(30)); o.Answers[OrderId(31)] = () => O2Result(OrderId(31)); })).Outcome);
        Assert.Equal(new[] { "TP6-QT-14", "TP6-RO-30", "TP6-RO-31" }, res.Groups.Select(g => g.Anchor.Number));
    }

    [Fact]
    public async Task Q15_reviewer_function_filter_recomputes_counts_from_the_filtered_findings()
    {
        var res = Result((await Query(ElS12(), Broad(), Request(functions: new[] { "finance" }), ElS12Answers, ElS12Answers)).Outcome);
        Assert.Equal(new[] { "TP6-RO-02" }, res.Groups.Select(g => g.Anchor.Number));
        Assert.Equal((1, 1, 0), (res.Counts.Groups, res.Counts.Findings, res.Counts.ByReviewerFunction.Operations));
        Assert.Equal(new[] { "finance" }, res.Filters.ReviewerFunctions);
    }

    [Fact]
    public async Task Q16_anchor_type_filter_is_a_filter_not_missing_access()
    {
        var r = await Query(ElS12(), Broad(), Request(new[] { "quotation" }), ElS12Answers, ElS12Answers);
        var res = Result(r.Outcome);
        Assert.Equal(0, r.Store.OrderReads);
        Assert.Empty(res.Completeness.SourcesNotInScope);
        Assert.DoesNotContain("source_not_in_scope", res.Limitations);
        Assert.Equal(new[] { "TP6-QT-01" }, res.Groups.Select(g => g.Anchor.Number));
    }

    // ── tokens through the service (S09 - S12, S14) ──

    private static async Task<string> FirstPageToken(QueueAccess access, string[]? functions = null)
    {
        var store = new Store();
        for (var i = 1; i <= 5; i++) store.Quotes.Add(Quote(300 + i, null, number: $"TP6-QB-{i:D2}"));
        var res = Result((await Query(store, access, Request(functions: functions, pageSize: 2))).Outcome);
        return res.Page.NextPageToken!;
    }

    [Fact]
    public async Task S09_S10_S11_token_of_another_caller_other_filters_or_changed_permission_is_400_and_returns_nothing()
    {
        var token = await FirstPageToken(Narrow("user-x"));
        foreach (var (access, functions) in new (QueueAccess, string[]?)[]
                 {
                     (Narrow("user-y"), null),                              // S09 another caller, same permissions
                     (Narrow("user-x"), new[] { "sales" }),                // S10 other filters
                     (Broad("user-x"), null),                              // S11 a source gained
                 })
        {
            var r = await Query(ElS12(), access, Request(functions: functions, pageSize: 2, token: token));
            Assert.Equal(400, r.Outcome.StatusCode);
            Assert.Equal("invalid_request", Assert.IsType<ProblemDto>(r.Outcome.Body).Code);
            Assert.Equal((0, 0), (r.Store.QuoteReads, r.Store.OrderReads));
            Assert.DoesNotContain(token, Json(r.Outcome.Body));
        }
    }

    [Theory]
    [InlineData("Zm9vYmFy")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task S12_random_token_is_400(string token)
    {
        var r = await Query(ElS12(), Broad(), Request(token: token), ElS12Answers, ElS12Answers);
        Assert.Equal(400, r.Outcome.StatusCode);
    }

    [Fact]
    public async Task S14_narrow_pages_are_identical_before_and_after_a_broad_caller_pages()
    {
        var before = Stable(Result((await Query(ElS12(), Narrow(), Request(), ElS12Answers, ElS12Answers)).Outcome));
        _ = await Query(ElS12(), Broad(), Request(pageSize: 1), ElS12Answers, ElS12Answers);
        var after = Stable(Result((await Query(ElS12(), Narrow(), Request(), ElS12Answers, ElS12Answers)).Outcome));
        Assert.Equal(before, after);
    }

    // ── 400 / 503 / no write ──

    [Theory]
    [InlineData("")]
    [InlineData("""{"kind": "portfolio_queue_request", "schemaVersion": "2.0"}""")]
    [InlineData("""{"kind": "order_performance_request", "schemaVersion": "1.0"}""")]
    [InlineData("""{"kind": "portfolio_queue_request", "schemaVersion": "1.0", "pageSize": 21}""")]
    [InlineData("""{"kind": "portfolio_queue_request", "schemaVersion": "1.0", "pageSize": 0}""")]
    [InlineData("""{"kind": "portfolio_queue_request", "schemaVersion": "1.0", "sort": "amount"}""")]
    [InlineData("""{"kind": "portfolio_queue_request", "schemaVersion": "1.0", "customerId": "x"}""")]
    [InlineData("""{"kind": "portfolio_queue_request", "schemaVersion": "1.0", "filters": {"anchorTypes": ["invoice"], "reviewerFunctions": []}}""")]
    [InlineData("""{"kind": "portfolio_queue_request", "schemaVersion": "1.0", "filters": {"anchorTypes": ["quotation", "quotation"], "reviewerFunctions": []}}""")]
    [InlineData("""{"kind": "portfolio_queue_request", "schemaVersion": "1.0", "filters": {"anchorTypes": []}}""")]
    [InlineData("""{"kind": "portfolio_queue_request", "schemaVersion": "1.0", "pageToken": "has spaces"}""")]
    public async Task Malformed_request_is_400_and_reads_nothing(string body)
    {
        var r = await Query(ElS12(), Broad(), body, ElS12Answers, ElS12Answers, new Scripted());
        Assert.Equal(400, r.Outcome.StatusCode);
        Assert.Equal(0, r.Store.Snapshots);
    }

    [Fact]
    public async Task Evaluator_down_is_503_never_an_empty_queue()
    {
        var r = await Query(ElS12(), Broad(), Request(), ElS12Answers, ElS12Answers, new Scripted());
        Assert.Equal(503, r.Outcome.StatusCode);
        Assert.Equal("temporarily_unavailable", Assert.IsType<ProblemDto>(r.Outcome.Body).Code);
    }

    [Fact]
    public async Task Unsafe_evaluator_answer_is_503()
    {
        var live = Live();
        var bad = new Scripted
        {
            Answer = input =>
            {
                var ev = live.EvaluateAsync(input, CancellationToken.None).GetAwaiter().GetResult();
                ev.Groups.Reverse();   // wrong order
                return ev;
            }
        };
        var r = await Query(ElS12(), Broad(), Request(), ElS12Answers, ElS12Answers, bad);
        Assert.Equal(503, r.Outcome.StatusCode);
    }

    [Fact]
    public async Task S06_repeated_queries_are_identical_and_only_read()
    {
        var a = await Query(ElS12(), Broad(), Request(), ElS12Answers, ElS12Answers);
        var b = await Query(ElS12(), Broad(), Request(), ElS12Answers, ElS12Answers);
        Assert.Equal(Stable(Result(a.Outcome)), Stable(Result(b.Outcome)));
        // the queue only reads: one snapshot with the two candidate reads, then the source previews
        Assert.Equal((1, 1, 1), (a.Store.QuoteReads, a.Store.OrderReads, a.Store.Snapshots));
    }
}
