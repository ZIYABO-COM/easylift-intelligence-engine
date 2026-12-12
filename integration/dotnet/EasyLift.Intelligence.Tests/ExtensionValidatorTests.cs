using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Extensions;
using Xunit;
using static EasyLift.Intelligence.Tests.ExtensionTestFacts;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P05 EL-W05-03 (contract §5): .NET re-checks the evaluator's extension answer. The EL-S11 answer below is
/// contracts/order-extension-v1/examples/04_order_extension_evaluation.json (what the evaluator returns for C01).
/// </summary>
public sealed class ExtensionValidatorTests
{
    private const string El_s11 = """
    {
      "kind": "order_extension_evaluation", "schemaVersion": "1.0", "ruleVersion": "EL-EXT-1.0",
      "correlationId": "5e1f0c2a-7b3d-4c9e-8f21-0a1b2c3d4e51",
      "outcome": "conflict_confirmed", "outcomeReasons": ["confirmed_commitment_overlaps"],
      "lines": [{
        "obligationKey": "obl-1", "state": "conflict_confirmed", "reasonCodes": ["confirmed_commitment_overlaps"],
        "conditions": ["readiness_unverified"],
        "conflicts": [{"commitmentKey": "cmt-1", "overlap": {"startDate": "2027-02-10", "endDateExclusive": "2027-02-16"}}],
        "otherHolds": [], "adjacentCommitmentKeys": [], "lastFreeDay": "2027-02-09",
        "nextCheck": "review_conflicting_commitment", "evidenceKeys": ["ev-2", "ev-3", "ev-4"]
      }],
      "alternatives": {
        "shortenedExtension": {"proposedLastDay": "2027-02-09",
          "additionalWindow": {"startDate": "2027-02-01", "endDateExclusive": "2027-02-10"},
          "conditions": ["readiness_unverified", "adjacent_commitment"], "evidenceKeys": ["ev-4"]},
        "shortenedNotOfferedReason": null,
        "replacements": [{"obligationKey": "obl-1",
          "swapWindow": {"startDate": "2027-02-10", "endDateExclusive": "2027-02-16"},
          "candidates": [{"unitKey": "unit-2", "conditions": ["fit_unverified", "readiness_unverified", "unit_swap_required"],
                          "evidenceKeys": ["ev-5"]}],
          "noneFound": false}]
      }
    }
    """;

    private static OrderExtensionInput Input() => Build(Case("C01")).Built!.Input;

    private static OrderExtensionEvaluation Answer(Func<string, string>? edit = null)
        => JsonSerializer.Deserialize<OrderExtensionEvaluation>((edit ?? (s => s))(El_s11), IntelligenceJson.Options)!;

    [Fact]
    public void El_s11_answer_is_accepted()
        => Assert.Empty(ExtensionEvaluationValidator.Validate(Input(), Answer()));

    [Theory]
    [InlineData("5e1f0c2a-7b3d-4c9e-8f21-0a1b2c3d4e51", "00000000-0000-4000-8000-000000000000", "correlationId")]
    [InlineData("\"startDate\": \"2027-02-10\", \"endDateExclusive\": \"2027-02-16\"}}]", "\"startDate\": \"2027-02-11\", \"endDateExclusive\": \"2027-02-16\"}}]", "exact clip")]
    [InlineData("\"lastFreeDay\": \"2027-02-09\"", "\"lastFreeDay\": \"2027-02-10\"", "lastFreeDay")]
    [InlineData("\"outcome\": \"conflict_confirmed\"", "\"outcome\": \"conditional\"", "outcome must be")]
    [InlineData("\"conditions\": [\"readiness_unverified\"],", "\"conditions\": [],", "readiness is never verified")]
    [InlineData("\"proposedLastDay\": \"2027-02-09\"", "\"proposedLastDay\": \"2027-02-12\"", "shortenedExtension must end")]
    [InlineData("\"conditions\": [\"fit_unverified\", \"readiness_unverified\", \"unit_swap_required\"]", "\"conditions\": [\"readiness_unverified\"]", "never verified")]
    [InlineData("\"noneFound\": false", "\"noneFound\": true", "noneFound")]
    [InlineData("\"unitKey\": \"unit-2\"", "\"unitKey\": \"unit-1\"", "not an eligible candidate")]
    [InlineData("\"evidenceKeys\": [\"ev-2\", \"ev-3\", \"ev-4\"]", "\"evidenceKeys\": [\"ev-2\", \"ev-99\"]", "unknown evidence")]
    [InlineData("\"nextCheck\": \"review_conflicting_commitment\"", "\"nextCheck\": \"extend_now\"", "unknown next check")]
    public void Tampered_answer_is_rejected(string from, string to, string expected)
    {
        var errors = ExtensionEvaluationValidator.Validate(Input(), Answer(s => s.Replace(from, to)));
        Assert.Contains(errors, e => e.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void Conflict_turned_into_no_conflict_is_rejected()
    {
        var errors = ExtensionEvaluationValidator.Validate(Input(), Answer(s => s
            .Replace("\"state\": \"conflict_confirmed\"", "\"state\": \"no_conflict_found\"")));
        Assert.Contains(errors, e => e.Contains("if and only if", StringComparison.Ordinal));
    }

    [Fact]
    public void Candidate_booked_inside_the_swap_window_is_rejected()
    {
        var input = Build(Case("C10")).Built!.Input;          // unit-2 = TP5-U10R, booked 12 - 20 Feb
        Assert.Contains(ExtensionEvaluationValidator.Validate(input, Answer()),
            e => e.Contains("committed inside the swap window", StringComparison.Ordinal));
    }

    [Fact]
    public void Supplier_unit_without_cover_cannot_be_no_conflict()
    {
        var input = Build(Case("C08")).Built!.Input;
        var answer = JsonSerializer.Deserialize<OrderExtensionEvaluation>("""
        {"kind": "order_extension_evaluation", "schemaVersion": "1.0", "ruleVersion": "EL-EXT-1.0",
         "correlationId": "5e1f0c2a-7b3d-4c9e-8f21-0a1b2c3d4e51", "outcome": "no_conflict_found", "outcomeReasons": [],
         "lines": [{"obligationKey": "obl-1", "state": "no_conflict_found", "reasonCodes": [], "conditions": ["readiness_unverified"],
                    "conflicts": [], "otherHolds": [], "adjacentCommitmentKeys": [], "lastFreeDay": null,
                    "nextCheck": "confirm_unit_readiness", "evidenceKeys": ["ev-2"]}],
         "alternatives": {"shortenedExtension": null, "shortenedNotOfferedReason": "no_confirmed_conflict", "replacements": []}}
        """, IntelligenceJson.Options)!;
        Assert.Contains(ExtensionEvaluationValidator.Validate(input, answer),
            e => e.Contains("without supplier cover", StringComparison.Ordinal));
    }

    [Fact]
    public void Answer_with_unknown_field_cannot_be_read()
        => Assert.ThrowsAny<JsonException>(() => Answer(s => s.Replace("\"outcomeReasons\"", "\"price\": 1, \"outcomeReasons\"")));

    [Fact]
    public void Answer_for_other_lines_is_rejected()
    {
        var errors = ExtensionEvaluationValidator.Validate(Input(), Answer(s => s.Replace("\"obligationKey\": \"obl-1\", \"state\"", "\"obligationKey\": \"obl-2\", \"state\"")));
        Assert.Contains(errors, e => e.Contains("do not match", StringComparison.Ordinal));
    }
}
