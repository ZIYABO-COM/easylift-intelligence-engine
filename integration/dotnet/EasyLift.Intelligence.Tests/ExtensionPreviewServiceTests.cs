using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Extensions;
using EasyLift.Application.Features.Intelligence.Orders;
using EasyLift.Application.Features.Intelligence.Quotations;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static EasyLift.Intelligence.Tests.ExtensionTestFacts;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P05 EL-W05-05: the preview service end to end with in-memory reads and a scripted evaluator — request validation
/// (400), scope (404), stale stamp (409), scenario-level not assessable without the evaluator, field scope of the public
/// result (contract §7: levels A / B / C), failure handling (503), history separation and no write (EL-T17).
/// The live evaluator and database version of these checks is scripts/p05_api_checks.ps1.
/// </summary>
public sealed class ExtensionPreviewServiceTests
{
    // ── in-memory reads over one ExtensionFacts ──
    private sealed class Store : IIntelligenceReadStore, IIntelligenceOrderReadStore, IIntelligenceExtensionReadStore, IIntelligenceFinanceReadStore
    {
        private readonly ExtensionFacts? _f;
        public int Snapshots;
        public bool SubRentalsRead;
        public Store(ExtensionFacts? facts) => _f = facts;

        public async Task<T> InSnapshotAsync<T>(Func<CancellationToken, Task<T>> reads, CancellationToken ct) { Snapshots++; return await reads(ct); }
        public Task<QuotationSnapshot?> GetQuotationAsync(Guid quotationId, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<EquipmentSnapshot>> GetEquipmentAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<EquipmentSnapshot>>(_f!.LineUnits.Where(u => ids.Contains(u.Id)).ToList());
        public Task<IReadOnlyList<EquipmentSnapshot>> GetOwnedUnitsInCategoriesAsync(IReadOnlyCollection<Guid> cats, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<EquipmentSnapshot>>(_f!.CategoryOwnedUnits.Where(u => u.CategoryId is Guid c && cats.Contains(c)).ToList());
        public Task<IReadOnlyList<OrderCommitmentSnapshot>> GetOrderCommitmentsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<OrderCommitmentSnapshot>>(_f!.OrderCommitments.Where(c => ids.Contains(c.EquipmentId)).ToList());
        public Task<IReadOnlyList<MobilizationSnapshot>> GetOpenMobilizationsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<MobilizationSnapshot>>(_f!.OpenMobilizations.Where(m => ids.Contains(m.EquipmentId)).ToList());
        public Task<OrderTermsSnapshot?> GetOrderTermsAsync(Guid orderId, CancellationToken ct)
            => Task.FromResult(_f is not null && _f.Order.Id == orderId ? _f.Order : null);
        public Task<OrderSourcesSnapshot> GetOrderSourcesAsync(OrderTermsSnapshot order, DateTime fromUtc, DateTime toUtc, CancellationToken ct) => throw new NotSupportedException();
        public Task<OrderEconomicsSnapshot> GetOrderEconomicsAsync(OrderTermsSnapshot order, IReadOnlyCollection<Guid> invoiceIds, bool amounts, bool costs, CancellationToken ct) => throw new NotSupportedException();
        public Task<DateTime?> GetPlannedReturnDateAsync(Guid orderId, CancellationToken ct) => Task.FromResult(_f!.PlannedReturnDateUtc);
        public Task<IReadOnlyList<MobilizationSnapshot>> GetCompletedMobilizationsAsync(IReadOnlyCollection<Guid> e, IReadOnlyCollection<Guid> o, CancellationToken ct)
            => Task.FromResult(_f!.CompletedMobilizations);
        public Task<IReadOnlyList<MobilizationSnapshot>> GetOrderMobilizationsAsync(Guid orderId, IReadOnlyCollection<Guid> e, CancellationToken ct)
            => Task.FromResult(_f!.ThisOrderMobilizations);
        public Task<IReadOnlyList<SubRentalSnapshot>> GetSubRentalsForRentalOrderAsync(Guid orderId, CancellationToken ct)
        { SubRentalsRead = true; return Task.FromResult(_f!.SubRentals ?? Array.Empty<SubRentalSnapshot>()); }
        public Task<CustomerReceivables> GetCustomerReceivablesAsync(Guid customerId, CancellationToken ct) => throw new NotSupportedException();
        public Task<string?> GetCompanyCurrencyAsync(CancellationToken ct) => Task.FromResult<string?>("AED");
    }

    private sealed class Evaluator : IExtensionEvaluatorClient
    {
        public int Calls;
        public Func<OrderExtensionInput, OrderExtensionEvaluation> Answer = Example;
        public Task<OrderExtensionEvaluation> EvaluateAsync(OrderExtensionInput input, CancellationToken ct) { Calls++; return Task.FromResult(Answer(input)); }
    }

    private sealed class P04 : IOrderPerformancePreviewService
    {
        public int Calls;
        public PreviewOutcome Outcome = new(503, new ProblemDto { CorrelationId = Guid.Empty, Code = "temporarily_unavailable", Message = "x" });
        public Task<PreviewOutcome> PreviewAsync(Guid orderId, string requestBody, OrderPerformanceAccess access, CancellationToken ct) { Calls++; return Task.FromResult(Outcome); }
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(AssessedAt);
    }

    /// <summary>The evaluator's EL-S11 answer (contracts/order-extension-v1/examples/04), echoing the request's correlation ID.</summary>
    private static OrderExtensionEvaluation Example(OrderExtensionInput input)
    {
        var json = """
        {"kind": "order_extension_evaluation", "schemaVersion": "1.0", "ruleVersion": "EL-EXT-1.0", "correlationId": "CID",
         "outcome": "conflict_confirmed", "outcomeReasons": ["confirmed_commitment_overlaps"],
         "lines": [{"obligationKey": "obl-1", "state": "conflict_confirmed", "reasonCodes": ["confirmed_commitment_overlaps"],
           "conditions": ["readiness_unverified"],
           "conflicts": [{"commitmentKey": "cmt-1", "overlap": {"startDate": "2027-02-10", "endDateExclusive": "2027-02-16"}}],
           "otherHolds": [], "adjacentCommitmentKeys": [], "lastFreeDay": "2027-02-09",
           "nextCheck": "review_conflicting_commitment", "evidenceKeys": ["ev-2", "ev-3", "ev-4"]}],
         "alternatives": {"shortenedExtension": {"proposedLastDay": "2027-02-09",
             "additionalWindow": {"startDate": "2027-02-01", "endDateExclusive": "2027-02-10"},
             "conditions": ["readiness_unverified", "adjacent_commitment"], "evidenceKeys": ["ev-4"]},
           "shortenedNotOfferedReason": null,
           "replacements": [{"obligationKey": "obl-1", "swapWindow": {"startDate": "2027-02-10", "endDateExclusive": "2027-02-16"},
             "candidates": [{"unitKey": "unit-2", "conditions": ["fit_unverified", "readiness_unverified", "unit_swap_required"], "evidenceKeys": ["ev-5"]}],
             "noneFound": false}]}}
        """.Replace("CID", input.CorrelationId);
        return JsonSerializer.Deserialize<OrderExtensionEvaluation>(json, IntelligenceJson.Options)!;
    }

    private static readonly OrderPerformanceAccess P04Access = new(true, true, true, true, false, false);
    private static readonly ExtensionAccess Broad = new(true, false, true, true, P04Access);
    private static readonly ExtensionAccess Narrow = new(true, false, false, false, null);

    private static string Body(string proposed = "2027-02-15", string? stamp = null)
        => JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["kind"] = "order_extension_request", ["schemaVersion"] = "1.0", ["expectedStamp"] = stamp, ["proposedLastDay"] = proposed
        });

    private static async Task<(PreviewOutcome Outcome, Store Store, Evaluator Evaluator, P04 P04)> Run(
        string id, string body, ExtensionAccess access, Action<Evaluator>? setup = null, Action<P04>? p04setup = null, Guid? orderId = null)
    {
        var facts = Case(id);
        var store = new Store(facts);
        var ev = new Evaluator();
        setup?.Invoke(ev);
        var p04 = new P04();
        p04setup?.Invoke(p04);
        var svc = new OrderExtensionPreviewService(store, store, store, store, ev, p04, new Clock(), NullLogger<OrderExtensionPreviewService>.Instance);
        return (await svc.PreviewAsync(orderId ?? facts.Order.Id, body, access, CancellationToken.None), store, ev, p04);
    }

    private static OrderExtensionResultDto Result(PreviewOutcome o)
    {
        Assert.Equal(200, o.StatusCode);
        return Assert.IsType<OrderExtensionResultDto>(o.Body);
    }

    // ── 400 / 404 / 409 ──

    [Theory]
    [InlineData("""{"kind": "order_extension_request", "schemaVersion": "1.0", "proposedLastDay": "15/02/2027"}""")]
    [InlineData("""{"kind": "order_extension_request", "schemaVersion": "2.0", "proposedLastDay": "2027-02-15"}""")]
    [InlineData("""{"kind": "order_extension_request", "schemaVersion": "1.0"}""")]
    [InlineData("""{"kind": "order_extension_request", "schemaVersion": "1.0", "proposedLastDay": "2027-02-15", "unitRate": 1}""")]
    [InlineData("""{"kind": "order_extension_request", "schemaVersion": "1.0", "proposedLastDay": "2027-02-15", "expectedStamp": "2026-12-11T00:00:00"}""")]
    [InlineData("""{"kind": "order_performance_request", "schemaVersion": "1.0", "proposedLastDay": "2027-02-15"}""")]
    [InlineData("")]
    public async Task Malformed_request_is_400_and_reads_nothing(string body)
    {
        var (o, store, ev, _) = await Run("C01", body, Broad);
        Assert.Equal(400, o.StatusCode);
        Assert.Equal(0, store.Snapshots);
        Assert.Equal(0, ev.Calls);
    }

    [Fact]
    public async Task Caller_without_order_view_gets_404_and_nothing_is_read()
    {
        var (o, store, _, _) = await Run("C01", Body(), Broad with { CanViewRentalOrders = false });
        Assert.Equal(404, o.StatusCode);
        Assert.Equal(0, store.Snapshots);
    }

    [Fact]
    public async Task Unknown_order_is_404()
        => Assert.Equal(404, (await Run("C01", Body(), Broad, orderId: Guid.NewGuid())).Outcome.StatusCode);

    [Fact]
    public async Task Stale_stamp_is_409_and_the_evaluator_is_not_called()
    {
        var (o, _, ev, _) = await Run("C01", Body(stamp: "2026-01-01T00:00:00Z"), Broad);
        Assert.Equal(409, o.StatusCode);
        Assert.Equal("revision_conflict", Assert.IsType<ProblemDto>(o.Body).Code);
        Assert.Equal(0, ev.Calls);
    }

    [Fact]
    public async Task Current_stamp_is_accepted()
        => Assert.Equal(200, (await Run("C01", Body(stamp: "2026-12-11T00:00:00Z"), Broad)).Outcome.StatusCode);

    // ── scenario-level not assessable (no evaluator) ──

    [Theory]
    [InlineData("C11", "2027-02-15", "order_is_draft")]
    [InlineData("C12", "2027-02-15", "order_ended")]
    [InlineData("C01", "2027-01-31", "proposed_not_after_current_end")]
    [InlineData("C01", "2028-02-02", "extension_too_long")]
    public async Task Not_assessable_scenario_is_answered_without_the_evaluator(string id, string proposed, string reason)
    {
        var (o, _, ev, _) = await Run(id, Body(proposed), Broad);
        var r = Result(o);
        Assert.Equal(("not_assessable", reason), (r.Outcome, r.OutcomeReasons.Single()));
        Assert.Empty(r.Lines);
        Assert.Null(r.Order.AdditionalWindow);
        Assert.Equal(0, ev.Calls);
    }

    // ── EL-S11 public result and field scope (contract §7) ──

    [Fact]
    public async Task El_s11_result_level_a_withholds_the_other_order_identity()
    {
        var r = Result((await Run("C01", Body(), Broad)).Outcome);
        Assert.Equal("conflict_confirmed", r.Outcome);
        Assert.Equal(("2027-01-31", "rental_end_date", "2027-02-15"), (r.Order.CurrentLastDay, r.Order.CurrentLastDaySource, r.Order.ProposedLastDay));
        Assert.Equal("proposed_extension_not_saved", r.Order.Scenario);
        var line = Assert.Single(r.Lines);
        Assert.Equal(("TP5-U01", "owned"), (line.Unit!.Code, line.Unit.Ownership));
        var c = Assert.Single(line.Conflicts);
        Assert.Equal(("2027-02-10", "2027-02-16", 6), (c.Overlap.StartDate, c.Overlap.EndDateExclusive, c.Days));
        Assert.Null(c.Reference);
        Assert.Null(r.Evidence.Single(e => e.Id == c.EvidenceId).Href);
        Assert.Contains("other_order_identity_withheld", r.Limitations);
        Assert.Equal(("2027-02-09", 9), (r.Alternatives.ShortenedExtension!.ProposedLastDay, r.Alternatives.ShortenedExtension.AdditionalDays));
        Assert.Equal("TP5-U01R", Assert.Single(Assert.Single(r.Alternatives.Replacements).Candidates).Code);
        Assert.Equal(Enumerable.Range(1, r.Evidence.Count).Select(i => $"E{i}"), r.Evidence.Select(e => e.Id));
        var json = JsonSerializer.Serialize(r, IntelligenceJson.Options);
        foreach (var hidden in new[] { "TP5-RO-02", "f5400000-0000-4000-8000-000000000002", "TSTP05", "f5100000" })
            Assert.DoesNotContain(hidden, json);
    }

    [Fact]
    public async Task Level_b_shows_the_order_reference_but_never_the_customer()
    {
        var r = Result((await Run("C01", Body(), Broad with { OtherOrderIdentityAllowed = true })).Outcome);
        var c = Assert.Single(Assert.Single(r.Lines).Conflicts);
        Assert.Equal(("TP5-RO-02", "/rental-orders/f5400000-0000-4000-8000-000000000002"), (c.Reference!.OrderNumber, c.Reference.Href));
        Assert.DoesNotContain("other_order_identity_withheld", r.Limitations);
        Assert.DoesNotContain("TSTP05", JsonSerializer.Serialize(r, IntelligenceJson.Options));
    }

    [Fact]
    public async Task Narrow_caller_gets_the_same_conflict_without_links_or_history()
    {
        var (o, store, _, p04) = await Run("C01", Body(), Narrow);
        var r = Result(o);
        Assert.Equal("2027-02-10", Assert.Single(Assert.Single(r.Lines).Conflicts).Overlap.StartDate);
        Assert.Null(r.Lines[0].Unit!.Href);
        Assert.All(r.Evidence.Where(e => e.Kind is "unit" or "other_order_line"), e => Assert.Null(e.Href));
        Assert.Equal("not_in_scope", r.History.Availability);
        Assert.Contains("history_not_in_scope", r.Limitations);
        Assert.Equal(0, p04.Calls);
        Assert.False(store.SubRentalsRead);    // not read without Purchase.SubRentalOrders.View (P02 rule)
    }

    // ── EL-W05-05 review §6 (G-P05-08): only evidence used by the result is published ──

    /// <summary>The C10 evaluator answer: confirmed conflict 10 - 15 Feb, no eligible replacement (TP5-U10R booked 12 - 20 Feb).</summary>
    private static OrderExtensionEvaluation C10Answer(OrderExtensionInput input)
    {
        var json = """
        {"kind": "order_extension_evaluation", "schemaVersion": "1.0", "ruleVersion": "EL-EXT-1.0", "correlationId": "CID",
         "outcome": "conflict_confirmed", "outcomeReasons": ["confirmed_commitment_overlaps"],
         "lines": [{"obligationKey": "obl-1", "state": "conflict_confirmed", "reasonCodes": ["confirmed_commitment_overlaps"],
           "conditions": ["readiness_unverified"],
           "conflicts": [{"commitmentKey": "cmt-1", "overlap": {"startDate": "2027-02-10", "endDateExclusive": "2027-02-16"}}],
           "otherHolds": [], "adjacentCommitmentKeys": [], "lastFreeDay": "2027-02-09",
           "nextCheck": "review_conflicting_commitment", "evidenceKeys": ["ev-2", "ev-3", "ev-4"]}],
         "alternatives": {"shortenedExtension": {"proposedLastDay": "2027-02-09",
             "additionalWindow": {"startDate": "2027-02-01", "endDateExclusive": "2027-02-10"},
             "conditions": ["readiness_unverified", "adjacent_commitment"], "evidenceKeys": ["ev-4"]},
           "shortenedNotOfferedReason": null,
           "replacements": [{"obligationKey": "obl-1", "swapWindow": {"startDate": "2027-02-10", "endDateExclusive": "2027-02-16"},
             "candidates": [], "noneFound": true}]}}
        """.Replace("CID", input.CorrelationId);
        return JsonSerializer.Deserialize<OrderExtensionEvaluation>(json, IntelligenceJson.Options)!;
    }

    private static void AllReferencesResolve(OrderExtensionResultDto r)
    {
        var ids = r.Evidence.Select(e => e.Id).ToList();
        Assert.Equal(Enumerable.Range(1, ids.Count).Select(i => $"E{i}"), ids);
        var used = r.Lines.SelectMany(l => l.EvidenceIds.Concat(l.Conflicts.Concat(l.OtherHolds).Select(h => h.EvidenceId)))
            .Concat(r.Alternatives.ShortenedExtension?.EvidenceIds ?? new List<string>())
            .Concat(r.Alternatives.Replacements.SelectMany(x => x.Candidates).Select(c => c.EvidenceId))
            .ToHashSet();
        Assert.All(used, id => Assert.Contains(id, ids));
        Assert.All(r.Evidence.Where(e => e.Kind != "order"), e => Assert.Contains(e.Id, used));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Only_evidence_used_by_the_result_is_published(bool broad)
    {
        // C10: the evaluator input holds 6 evidence entries (order, line, unit, booking TP5-RO-18, candidate TP5-U10R and
        // its booking TP5-RO-19); the result uses only the first four.
        var access = broad ? Broad : Narrow;
        var (o, _, ev, _) = await Run("C10", Body(), access, e => e.Answer = C10Answer);
        var r = Result(o);
        Assert.Equal(1, ev.Calls);
        Assert.True(Assert.Single(r.Alternatives.Replacements).NoneFound);
        Assert.Equal(new[] { "order", "order_line", "unit", "other_order_line" }, r.Evidence.Select(e => e.Kind));
        AllReferencesResolve(r);
        Assert.DoesNotContain("TP5-U10R", JsonSerializer.Serialize(r, IntelligenceJson.Options));

        // C01: the returned candidate TP5-U01R keeps its evidence (an authorized alternative is still supported).
        var c01 = Result((await Run("C01", Body(), access)).Outcome);
        Assert.Equal(new[] { "order", "order_line", "unit", "other_order_line", "unit" }, c01.Evidence.Select(e => e.Kind));
        AllReferencesResolve(c01);
    }

    // ── failures (503) and history separation ──

    [Fact]
    public async Task Evaluator_down_is_503_never_a_conclusion()
    {
        var (o, _, _, _) = await Run("C01", Body(), Broad, e => e.Answer = _ => throw new EvaluatorUnavailableException("down"));
        Assert.Equal(503, o.StatusCode);
        Assert.Equal("temporarily_unavailable", Assert.IsType<ProblemDto>(o.Body).Code);
    }

    [Fact]
    public async Task Tampered_evaluator_answer_is_503()
    {
        var (o, _, _, _) = await Run("C01", Body(), Broad, e => e.Answer = i =>
        {
            var a = Example(i);
            return JsonSerializer.Deserialize<OrderExtensionEvaluation>(
                JsonSerializer.Serialize(a, IntelligenceJson.Options).Replace("\"conflict_confirmed\"", "\"no_conflict_found\""), IntelligenceJson.Options)!;
        });
        Assert.Equal(503, o.StatusCode);
    }

    [Fact]
    public async Task P04_failure_shows_history_unavailable_and_keeps_the_conflict()
    {
        var (o, _, _, p04) = await Run("C01", Body(), Broad);
        var r = Result(o);
        Assert.Equal(1, p04.Calls);
        Assert.Equal("unavailable", r.History.Availability);
        Assert.Contains("history_unavailable", r.Limitations);
        Assert.Equal("conflict_confirmed", r.Outcome);
    }

    [Fact]
    public async Task Repeated_previews_give_the_same_answer_and_use_one_snapshot_each()
    {
        var a = await Run("C01", Body(), Broad);
        var b = await Run("C01", Body(), Broad);
        string Strip(PreviewOutcome o) => JsonSerializer.Serialize(o.Body, IntelligenceJson.Options)
            .Replace(((OrderExtensionResultDto)o.Body).CorrelationId, "CID");
        Assert.Equal(Strip(a.Outcome), Strip(b.Outcome));
        Assert.Equal((1, 1), (a.Store.Snapshots, b.Store.Snapshots));
    }
}
