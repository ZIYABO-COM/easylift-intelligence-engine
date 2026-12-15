using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Queue;
using Xunit;
using static EasyLift.Intelligence.Tests.QueueTestData;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P06 EL-W06-03 / 04 (no database, no evaluator): source results -> opaque signals (contract §2.2, §3.2), input keys,
/// ranks and bounds (§3), the .NET validation of the evaluator answer (§7) and the signed page tokens (§6 rev 1.1).
/// </summary>
public sealed class QueueUnitTests
{
    // ── signals (contract §2.2) ──

    [Fact]
    public void Quotation_result_becomes_plan_refs_codes_and_next_action_only()
    {
        var s = QueueSignalMapper.FromQuotation(Q1Result(QuoteId(1)), QuoteId(1), 1);
        Assert.Null(s.NotAssessedReason);
        var q = s.Signals!;
        Assert.Equal("2027-01-25", q.ServiceWindowStart);
        Assert.Equal(new[] { "P1", "P2" }, q.Plans.Select(p => p.PlanRef));
        Assert.Equal(new[] { "return_unconfirmed", "supplier_unconfirmed" }, q.Plans[1].ReasonCodes);
        Assert.Equal(("confirm_return", "P2"), (q.NextAction!.Code, q.NextAction.PlanRef));
        var json = JsonSerializer.Serialize(q, IntelligenceJson.Options);
        foreach (var forbidden in new[] { "plan-mixed", "mixed", "owned", "text ", "61000000", "TP6" })
            Assert.DoesNotContain(forbidden, json);
    }

    [Fact]
    public void Degraded_quotation_result_is_not_assessed_never_a_finding()
    {
        var stale = QuoteResult(QuoteId(1), 1, null, "insufficient_evidence",
            new[] { new Plan("plan-owned", "owned", "insufficient_evidence", "dates_unverified") }, "confirm_requirements", "plan-owned", "data_stale");
        Assert.Equal("source_degraded", QueueSignalMapper.FromQuotation(stale, QuoteId(1), 1).NotAssessedReason);
    }

    [Theory]
    [InlineData(409, "revision_conflict")]
    [InlineData(503, "evaluator_unavailable")]
    [InlineData(404, "source_unavailable")]
    public void Failed_source_is_not_assessed_with_its_reason(int status, string reason)
    {
        var outcome = new EasyLift.Application.Features.Intelligence.Quotations.PreviewOutcome(status,
            new ProblemDto { CorrelationId = Guid.Empty, Code = "x", Message = "x" });
        Assert.Equal(reason, QueueSignalMapper.FromQuotation(outcome, QuoteId(1), 1).NotAssessedReason);
        Assert.Equal(reason, QueueSignalMapper.FromOrder(outcome, OrderId(1)).NotAssessedReason);
    }

    [Fact]
    public void Result_for_another_record_or_revision_is_not_used()
    {
        Assert.Equal("source_unavailable", QueueSignalMapper.FromQuotation(Q1Result(QuoteId(2)), QuoteId(1), 1).NotAssessedReason);
        Assert.Equal("source_unavailable", QueueSignalMapper.FromQuotation(Q1Result(QuoteId(1), 2), QuoteId(1), 1).NotAssessedReason);
        Assert.Equal("source_unavailable", QueueSignalMapper.FromOrder(O2Result(OrderId(9)), OrderId(2)).NotAssessedReason);
    }

    [Fact]
    public void Order_result_becomes_segment_periods_states_and_next_checks_only()
    {
        var o = QueueSignalMapper.FromOrder(O2Result(OrderId(2)), OrderId(2)).Signals!;
        Assert.Equal(3, o.Segments.Count);
        Assert.Equal(("2027-01-04", "verified_gap", "check_billing_record"), (o.Segments[0].StartDate, o.Segments[0].State, o.Segments[0].NextCheck));
        Assert.DoesNotContain("TP6-RO-02", JsonSerializer.Serialize(o, IntelligenceJson.Options));
    }

    // ── input (contract §3) ──

    private static QueueAssessment QA(int n, string? reason = null) => new(
        new QueueCandidate(QueueCodes.Quotation, QuoteId(n), $"TP6-QT-{n:D2}", 1, "Sent", new DateOnly(2027, 1, 31)),
        reason, reason is null ? QueueSignalMapper.FromQuotation(Q1Result(QuoteId(n)), QuoteId(n), 1).Signals : null, null);

    private static QueueAssessment OA(int n, string number) => new(
        new QueueCandidate(QueueCodes.RentalOrder, OrderId(n), number, null, "Active", null),
        null, null, QueueSignalMapper.FromOrder(O2Result(OrderId(n)), OrderId(n)).Signals);

    private static readonly QueueFiltersDto NoFilters = new() { AnchorTypes = new List<string>(), ReviewerFunctions = new List<string>() };

    [Fact]
    public void Input_has_opaque_keys_ranks_by_number_and_the_bound_per_active_source()
    {
        var built = QueueInputBuilder.Build(Guid.NewGuid(), new DateOnly(2027, 1, 20), NoFilters,
            new QueueSourceRead(true, true, 1), new QueueSourceRead(true, true, 25),
            new[] { OA(2, "TP6-RO-02"), QA(1), OA(1, "TP6-RO-01") });
        var c = built.Input.Candidates;
        Assert.Equal(new[] { "A1", "A2", "A3" }, c.Select(x => x.AnchorKey));
        Assert.Equal(new[] { "quotation", "rental_order", "rental_order" }, c.Select(x => x.AnchorType));
        Assert.Equal(new[] { 1, 1, 2 }, c.Select(x => x.TieBreakRank));
        Assert.Equal(OrderId(1), built.ByKey["A2"].Id);
        Assert.Equal("2027-01-31", c[0].FallbackDecisionDate);
        Assert.Equal((20, 25, 2), (built.Input.Sources.RentalOrder.Bound, built.Input.Sources.RentalOrder.CandidatesFound, built.Input.Sources.RentalOrder.CandidatesSent));
        var json = JsonSerializer.Serialize(built.Input, IntelligenceJson.Options);
        foreach (var forbidden in new[] { "TP6-", "61000000", "62000000", "number", "link", "customer", "amount" })
            Assert.DoesNotContain(forbidden, json);
        Assert.Contains("\"rental_order\":{", json);
    }

    [Fact]
    public void Source_out_of_scope_or_filtered_out_sends_nothing_and_one_active_source_gets_the_whole_bound()
    {
        var built = QueueInputBuilder.Build(Guid.NewGuid(), new DateOnly(2027, 1, 20), NoFilters,
            new QueueSourceRead(true, true, 1), new QueueSourceRead(false, false, 0), new[] { QA(1) });
        Assert.Equal("not_in_scope", built.Input.Sources.RentalOrder.Scope);
        Assert.Equal(0, built.Input.Sources.RentalOrder.CandidatesFound);
        Assert.Equal(40, built.Input.Sources.Quotation.Bound);
    }

    [Fact]
    public void Not_assessed_candidate_carries_its_reason_and_no_signals()
    {
        var built = QueueInputBuilder.Build(Guid.NewGuid(), new DateOnly(2027, 1, 20), NoFilters,
            new QueueSourceRead(true, true, 1), new QueueSourceRead(false, false, 0), new[] { QA(1, "evaluator_unavailable") });
        var c = Assert.Single(built.Input.Candidates);
        Assert.Equal(("not_assessed", "evaluator_unavailable"), (c.Assessment, c.NotAssessedReason));
        Assert.Null(c.Quotation);
    }

    // ── validation (contract §7) ──

    private const string Q01Answer = """
    {"kind": "portfolio_queue_evaluation", "schemaVersion": "1.0", "ruleVersion": "EL-QUEUE-1.0", "correlationId": "CID",
     "groups": [
      {"anchorKey": "A2", "decisionDate": "2027-01-04", "decisionDateBasis": "earliest_actionable_period",
       "findings": [{"source": "order_performance", "code": "verified_gap", "nextCheck": "check_billing_record", "reviewerFunction": "finance"}]},
      {"anchorKey": "A1", "decisionDate": "2027-01-25", "decisionDateBasis": "service_window_start",
       "findings": [{"source": "quotation_assessment", "code": "return_unconfirmed", "nextCheck": "confirm_return", "reviewerFunction": "operations"},
                    {"source": "quotation_assessment", "code": "supplier_unconfirmed", "nextCheck": "confirm_supplier", "reviewerFunction": "procurement"}]}],
     "counts": {"basis": "assessed_candidate_set", "groups": 2, "findings": 3,
                "byReviewerFunction": {"sales": 0, "operations": 1, "procurement": 1, "finance": 1, "commercial_review": 0}},
     "completeness": {"state": "complete", "candidatesAssessed": 2, "notAssessed": 0, "boundReached": false, "sourcesNotInScope": []},
     "limitations": ["rules_unconfirmed"]}
    """;

    private static (PortfolioQueueInput Input, string Answer) Q01Pair()
    {
        var built = QueueInputBuilder.Build(Guid.NewGuid(), new DateOnly(2027, 1, 20), NoFilters,
            new QueueSourceRead(true, true, 1), new QueueSourceRead(true, true, 1), new[] { QA(1), OA(2, "TP6-RO-02") });
        return (built.Input, Q01Answer.Replace("CID", built.Input.CorrelationId));
    }

    private static PortfolioQueueEvaluation Parse(string json) => JsonSerializer.Deserialize<PortfolioQueueEvaluation>(json, IntelligenceJson.Options)!;

    [Fact]
    public void Correct_answer_is_accepted()
    {
        var (input, answer) = Q01Pair();
        Assert.Empty(QueueEvaluationValidator.Validate(input, Parse(answer)));
    }

    [Theory]
    [InlineData("\"reviewerFunction\": \"finance\"", "\"reviewerFunction\": \"sales\"")]                 // table
    [InlineData("\"anchorKey\": \"A2\"", "\"anchorKey\": \"A9\"")]                                       // unknown key
    [InlineData("\"code\": \"return_unconfirmed\"", "\"code\": \"equipment_conflict\"")]                 // wrong next check
    [InlineData("\"decisionDate\": \"2027-01-25\"", "\"decisionDate\": \"2027-01-31\"")]                 // decision date
    [InlineData("\"groups\": 2, \"findings\": 3", "\"groups\": 2, \"findings\": 4")]                     // counts
    [InlineData("\"state\": \"complete\"", "\"state\": \"partial\"")]                                    // completeness
    [InlineData("[\"rules_unconfirmed\"]", "[\"rules_unconfirmed\", \"bound_reached\"]")]                // limitations
    [InlineData("\"ruleVersion\": \"EL-QUEUE-1.0\"", "\"ruleVersion\": \"EL-QUEUE-9.9\"")]               // version
    public void Unsafe_answers_are_rejected(string from, string to)
    {
        var (input, answer) = Q01Pair();
        Assert.Contains(from, answer);
        Assert.NotEmpty(QueueEvaluationValidator.Validate(input, Parse(answer.Replace(from, to))));
    }

    [Fact]
    public void Reason_found_only_in_an_unselected_plan_is_rejected()
    {
        // Q1: decision plan = mixed (next action confirm_return); equipment_conflict exists only in the owned plan.
        var (input, answer) = Q01Pair();
        const string from = "{\"source\": \"quotation_assessment\", \"code\": \"return_unconfirmed\", \"nextCheck\": \"confirm_return\", \"reviewerFunction\": \"operations\"}";
        const string to = "{\"source\": \"quotation_assessment\", \"code\": \"equipment_conflict\", \"nextCheck\": \"review_alternatives\", \"reviewerFunction\": \"sales\"}";
        Assert.Contains(from, answer);
        var mutated = answer.Replace(from, to).Replace("\"sales\": 0, \"operations\": 1", "\"sales\": 1, \"operations\": 0");
        var errors = QueueEvaluationValidator.Validate(input, Parse(mutated));
        Assert.Contains(errors, e => e.Contains("decision plan"));
    }

    [Fact]
    public void Summary_finding_outside_its_case_is_rejected()
    {
        var (input, answer) = Q01Pair();
        const string from = "{\"source\": \"quotation_assessment\", \"code\": \"return_unconfirmed\", \"nextCheck\": \"confirm_return\", \"reviewerFunction\": \"operations\"}";
        const string to = "{\"source\": \"quotation_assessment\", \"code\": \"no_feasible_plan\", \"nextCheck\": \"review_alternatives\", \"reviewerFunction\": \"sales\"}";
        var mutated = answer.Replace(from, to).Replace("\"sales\": 0, \"operations\": 1", "\"sales\": 1, \"operations\": 0");
        Assert.Contains(QueueEvaluationValidator.Validate(input, Parse(mutated)), e => e.Contains("summary finding no_feasible_plan"));
    }

    [Fact]
    public void Groups_out_of_order_are_rejected()
    {
        var (input, answer) = Q01Pair();
        var ev = Parse(answer);
        ev.Groups.Reverse();
        Assert.Contains(QueueEvaluationValidator.Validate(input, ev), e => e.Contains("ordered"));
    }

    [Fact]
    public void Unknown_field_or_identifier_in_the_answer_cannot_even_be_read()
    {
        var (_, answer) = Q01Pair();
        Assert.ThrowsAny<JsonException>(() => Parse(answer.Replace("\"anchorKey\": \"A2\",", "\"anchorKey\": \"A2\", \"link\": \"/x\",")));
    }

    // ── page tokens (contract §6 rev 1.1) ──

    private static readonly QueuePageTokens Tokens = new(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());
    private static readonly DateOnly Day = new(2027, 1, 20);
    private static readonly QueueGroupKey Last = new("2027-01-25", QueueCodes.Quotation, "TP6-QT-01", QuoteId(1));
    private static string F(params string[] functions) => QueuePageTokens.FiltersFingerprint(
        new QueueFiltersDto { AnchorTypes = new List<string>(), ReviewerFunctions = functions.ToList() });

    [Fact]
    public void Token_round_trip_gives_the_last_key()
    {
        var auth = Broad().AuthorizationFingerprint();
        var token = Tokens.Issue(Last, Day, F(), auth);
        Assert.Matches("^[A-Za-z0-9_-]+$", token);
        Assert.True(token.Length <= 512);
        Assert.DoesNotContain("TP6", token);
        Assert.Equal(Last, Tokens.Verify(token, Day, F(), auth)!.After);
    }

    [Fact]
    public void Token_of_another_caller_filters_permission_day_or_key_is_rejected()
    {
        var token = Tokens.Issue(Last, Day, F(), Broad("user-x").AuthorizationFingerprint());
        Assert.Null(Tokens.Verify(token, Day, F(), Broad("user-y").AuthorizationFingerprint()));                     // S09
        Assert.Null(Tokens.Verify(token, Day, F("finance"), Broad("user-x").AuthorizationFingerprint()));            // S10
        Assert.Null(Tokens.Verify(token, Day, F(), Narrow("user-x").AuthorizationFingerprint()));                    // S11
        var switched = new QueueAccess("user-x", QuoteAccess with { CanViewCosts = true }, OrderAccess);
        Assert.Null(Tokens.Verify(token, Day, F(), switched.AuthorizationFingerprint()));                            // S11 switch
        Assert.Null(Tokens.Verify(token, Day.AddDays(1), F(), Broad("user-x").AuthorizationFingerprint()));          // S12 old day
        var other = new QueuePageTokens(Enumerable.Range(2, 32).Select(i => (byte)i).ToArray());
        Assert.Null(other.Verify(token, Day, F(), Broad("user-x").AuthorizationFingerprint()));                      // S12 re-signed
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("not a token!")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void Random_or_malformed_token_is_rejected(string token)
        => Assert.Null(Tokens.Verify(token, Day, F(), Broad().AuthorizationFingerprint()));

    [Fact]
    public void Modified_or_truncated_token_is_rejected()
    {
        var auth = Broad().AuthorizationFingerprint();
        var token = Tokens.Issue(Last, Day, F(), auth);
        var flipped = (token[10] == 'A' ? "B" : "A");
        Assert.Null(Tokens.Verify(token[..10] + flipped + token[11..], Day, F(), auth));
        Assert.Null(Tokens.Verify(token[..^4], Day, F(), auth));
    }

    [Fact]
    public void Group_keys_order_by_date_missing_last_then_quotation_then_number_then_id()
    {
        var keys = new[]
        {
            new QueueGroupKey(null, QueueCodes.Quotation, "A", QuoteId(1)),
            new QueueGroupKey("2027-01-25", QueueCodes.RentalOrder, "A", OrderId(1)),
            new QueueGroupKey("2027-01-25", QueueCodes.Quotation, "B", QuoteId(2)),
            new QueueGroupKey("2027-01-25", QueueCodes.Quotation, "A", QuoteId(3)),
            new QueueGroupKey("2027-01-04", QueueCodes.RentalOrder, "Z", OrderId(2)),
        }.ToList();
        keys.Sort(QueueGroupKey.Compare);
        Assert.Equal(new[] { OrderId(2), QuoteId(3), QuoteId(2), OrderId(1), QuoteId(1) }, keys.Select(k => k.Id));
    }
}
