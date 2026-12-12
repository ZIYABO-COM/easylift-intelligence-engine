using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Extensions;
using EasyLift.Domain.Enums;
using Xunit;
using static EasyLift.Intelligence.Tests.ExtensionTestFacts;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P05 EL-W05-03: scenario (contract §3.1 - §3.3), hold classes incl. the release-evidence rule (§3.4 rev 1.1) and the
/// evaluator input (§4) for the independent EL-S11 / EL-T30 oracle cases.
/// </summary>
public sealed class ExtensionInputTests
{
    // ── Scenario ────────────────────────────────────────────────────────────

    [Fact]
    public void El_s11_scenario_is_31_january_to_15_february()
    {
        var (s, _) = Build(Case("C01"));
        Assert.True(s.IsAssessable);
        Assert.Equal((new DateOnly(2027, 1, 31), "rental_end_date"), (s.CurrentLastDay!.Value, s.CurrentLastDaySource));
        Assert.Equal((new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 16)), (s.WindowStart!.Value, s.WindowEndExclusive!.Value));
    }

    [Theory]
    [InlineData(RentalOrderStatus.Draft, "order_is_draft", "edit_draft_order")]
    [InlineData(RentalOrderStatus.Returned, "order_ended", "review_order_status")]
    [InlineData(RentalOrderStatus.FinalBilling, "order_ended", "review_order_status")]
    [InlineData(RentalOrderStatus.Closed, "order_ended", "review_order_status")]
    [InlineData(RentalOrderStatus.Cancelled, "order_cancelled", "review_order_status")]
    public void Order_status_that_cannot_be_extended_is_not_assessable(RentalOrderStatus status, string reason, string next)
    {
        var s = ExtensionScenarioBuilder.Build(Order(1, status, U(2027, 1, 1), U(2027, 1, 31), UnitId(1)), null, Proposed);
        Assert.Equal((reason, next), (s.NotAssessableReason, s.NotAssessableNextCheck));
    }

    [Theory]
    [InlineData(RentalOrderStatus.Confirmed)]
    [InlineData(RentalOrderStatus.EquipmentReserved)]
    [InlineData(RentalOrderStatus.Dispatched)]
    [InlineData(RentalOrderStatus.Active)]
    [InlineData(RentalOrderStatus.ReturnDue)]
    public void Running_order_statuses_are_assessable(RentalOrderStatus status)
        => Assert.True(ExtensionScenarioBuilder.Build(Order(1, status, U(2027, 1, 1), U(2027, 1, 31), UnitId(1)), null, Proposed).IsAssessable);

    [Fact]
    public void Planned_return_is_the_fallback_end_and_no_end_is_not_assessable()
    {
        var order = Order(1, RentalOrderStatus.Active, U(2027, 1, 1), null, UnitId(1));
        var s = ExtensionScenarioBuilder.Build(order, U(2027, 1, 31), Proposed);
        Assert.Equal((new DateOnly(2027, 1, 31), "planned_return_date"), (s.CurrentLastDay!.Value, s.CurrentLastDaySource));
        Assert.Equal("current_end_unknown", ExtensionScenarioBuilder.Build(order, null, Proposed).NotAssessableReason);
    }

    [Theory]
    [InlineData(2027, 1, 31, "proposed_not_after_current_end")]   // R01
    [InlineData(2027, 1, 20, "proposed_not_after_current_end")]
    [InlineData(2028, 2, 2, "extension_too_long")]               // R02: 367 days
    public void Proposed_day_must_be_after_the_current_end_and_within_366_days(int y, int m, int d, string reason)
    {
        var s = ExtensionScenarioBuilder.Build(Case("C01").Order, null, new DateOnly(y, m, d));
        Assert.Equal((reason, "none"), (s.NotAssessableReason, s.NotAssessableNextCheck));
    }

    [Fact]
    public void Exactly_366_additional_days_is_allowed()
        => Assert.True(ExtensionScenarioBuilder.Build(Case("C01").Order, null, new DateOnly(2028, 2, 1)).IsAssessable);

    // ── Hold classes (contract §3.4) ─────────────────────────────────────────

    public static TheoryData<string, string?, string?, string?> HoldCases => new()
    {
        // case, hold class of the only other commitment (null = none sent), interval start, interval end (exclusive)
        { "C01", "confirmed", "2027-02-10", "2027-02-28" },
        { "C02", "provisional", "2027-02-10", "2027-02-28" },
        { "C03", "confirmed", "2027-02-16", "2027-02-28" },
        { "C04", "confirmed", "2027-02-15", "2027-02-28" },
        { "C05", null, null, null },                                  // cancelled: not read
        { "C06", "release_unverified", "2026-11-01", null },          // expired period alone is no release evidence
        { "C07", "release_unverified", "2027-01-03", null },          // open mobilization, not this order
        { "C14", null, null, null },                                  // released: later deployment to this order
        { "C15", null, null, null },                                  // released: earlier order demobilized
    };

    [Theory]
    [MemberData(nameof(HoldCases))]
    public void Hold_class_follows_the_oracle(string id, string? hold, string? start, string? end)
    {
        var input = Build(Case(id)).Built!.Input;
        var mine = input.Commitments.Where(c => c.UnitKey == "unit-1").ToList();
        if (hold is null)
        {
            Assert.Empty(mine);
            return;
        }
        var c = Assert.Single(mine);
        Assert.Equal((hold, start, end), (c.HoldClass, c.Interval.StartDate, c.Interval.EndDateExclusive));
    }

    [Fact]
    public void Returned_order_is_released_when_the_unit_is_available_p01_rule()
    {
        var facts = Case("C06");
        var available = facts with { LineUnits = new[] { Unit(6, "TP5-U06", 6, EquipmentStatus.Available) } };
        Assert.Empty(Build(available).Built!.Input.Commitments);
    }

    [Fact]
    public void Demobilization_after_the_window_start_is_not_release_evidence()
    {
        var facts = Case("C15") with
        {
            CompletedMobilizations = new[] { Mob(15, UnitId(15), OrderId(26), U(2026, 11, 1), U(2027, 2, 5), MobilizationStatus.Demobilized) }
        };
        Assert.Equal("release_unverified", Assert.Single(Build(facts).Built!.Input.Commitments).HoldClass);
    }

    [Fact]
    public void Deployment_to_this_order_before_the_earlier_order_ended_is_not_handover_evidence()
    {
        var facts = Case("C14") with
        {
            ThisOrderMobilizations = new[] { Mob(14, UnitId(14), OrderId(23), U(2026, 11, 10), null, MobilizationStatus.Mobilized) }
        };
        Assert.Equal("release_unverified", Assert.Single(Build(facts).Built!.Input.Commitments).HoldClass);
    }

    [Fact]
    public void Demobilization_of_another_order_is_not_evidence_for_this_one()
    {
        var facts = Case("C15") with
        {
            CompletedMobilizations = new[] { Mob(15, UnitId(15), OrderId(99), U(2026, 11, 1), U(2026, 11, 20), MobilizationStatus.Demobilized) }
        };
        Assert.Equal("release_unverified", Assert.Single(Build(facts).Built!.Input.Commitments).HoldClass);
    }

    [Fact]
    public void Open_ended_booking_starting_inside_the_window_is_a_confirmed_conflict_from_its_start()
    {
        var facts = Case("C01") with
        {
            OrderCommitments = new[] { Commit(2, RentalOrderStatus.Confirmed, UnitId(1), U(2027, 2, 10), null) }
        };
        var c = Assert.Single(Build(facts).Built!.Input.Commitments);
        Assert.Equal(("confirmed", "2027-02-10", (string?)null), (c.HoldClass, c.Interval.StartDate, c.Interval.EndDateExclusive));
    }

    [Fact]
    public void Overdue_booking_that_started_before_the_window_is_release_unverified()
    {
        var facts = Case("C01") with
        {
            OrderCommitments = new[] { Commit(2, RentalOrderStatus.ReturnDue, UnitId(1), U(2026, 11, 1), U(2026, 12, 5)) }
        };
        Assert.Equal("release_unverified", Assert.Single(Build(facts).Built!.Input.Commitments).HoldClass);
    }

    [Fact]
    public void Lines_and_mobilizations_of_this_order_are_never_commitments()
    {
        var input = Build(Case("C01")).Built!.Input;
        Assert.Single(input.Commitments);                 // only TP5-RO-02; TP5-RO-01's own line and mobilization are excluded
    }

    // ── Supplier cover (contract §3.5) ───────────────────────────────────────

    [Fact]
    public void Supplier_cover_is_the_confirmed_linked_sub_rental_with_the_same_plate()
    {
        var c08 = Build(Case("C08")).Built!.Input.Obligations[0];
        var c09 = Build(Case("C09")).Built!.Input.Obligations[0];
        Assert.Equal("supplier", c08.Ownership);
        Assert.Equal(("2027-01-01", "2027-01-31"), (c08.SupplierCover[0].StartDate, c08.SupplierCover[0].EndDateExclusive));
        Assert.Equal(("2027-01-01", "2027-02-20"), (c09.SupplierCover[0].StartDate, c09.SupplierCover[0].EndDateExclusive));
    }

    [Fact]
    public void Sub_rental_of_another_plate_or_a_draft_is_no_cover()
    {
        var facts = Case("C09");
        var other = facts with { SubRentals = new[] { SubRental(9, OrderId(16), "OTHER-1", U(2027, 1, 1), U(2027, 2, 20), 9) } };
        Assert.Empty(Build(other).Built!.Input.Obligations[0].SupplierCover);
        var draft = facts with { SubRentals = new[] { SubRental(9, OrderId(16), "TP5-PLT-09", U(2027, 1, 1), U(2027, 2, 20), 9) with { Status = SubRentalOrderStatus.Draft } } };
        Assert.Empty(Build(draft).Built!.Input.Obligations[0].SupplierCover);
    }

    [Fact]
    public void Without_sub_rental_scope_no_cover_is_sent()
    {
        var input = Build(Case("C09") with { SubRentals = null }).Built!.Input;
        Assert.Equal("not_in_scope", input.Completeness.SubRentals);
        Assert.Empty(input.Obligations[0].SupplierCover);
    }

    // ── Replacement candidates (contract §3.5) ───────────────────────────────

    [Fact]
    public void Candidates_are_owned_active_ready_same_category_units_not_on_this_order()
    {
        var facts = Case("C01") with
        {
            CategoryOwnedUnits = new[]
            {
                Unit(1, "TP5-U01", 1, EquipmentStatus.Rented),                    // on this order
                Unit(101, "TP5-U01R", 1, EquipmentStatus.Available),
                Unit(102, "TP5-U01M", 1, EquipmentStatus.UnderMaintenance),       // not ready
                Unit(103, "TP5-U01X", 1, EquipmentStatus.Available) with { IsActive = false },
                Unit(104, "TP5-U01S", 1, EquipmentStatus.Available, VehicleSourceType.Supplier)
            }
        };
        var built = Build(facts).Built!;
        var c = Assert.Single(built.Input.ReplacementCandidates);
        Assert.Equal("TP5-U01R", built.Keys.Units[c.UnitKey].EquipmentCode);
        Assert.Equal(new[] { "obl-1" }, c.ForObligationKeys);
    }

    // ── The evaluator message ────────────────────────────────────────────────

    [Fact]
    public void El_s11_input_matches_the_contract_example()
    {
        var input = Build(Case("C01")).Built!.Input;
        Assert.Equal(("order-1", "2027-01-31", "2027-02-15"), (input.Scenario.OrderKey, input.Scenario.CurrentLastDay, input.Scenario.ProposedLastDay));
        var o = Assert.Single(input.Obligations);
        Assert.Equal(("unit-1", "owned", "in_use"), (o.UnitKey, o.Ownership, o.UnitStatusClass));
        Assert.Equal(new[] { "ev-2", "ev-3" }, o.EvidenceKeys);
        Assert.Equal(new[] { "ev-4" }, Assert.Single(input.Commitments).EvidenceKeys);
        Assert.Equal(("unit-2", "available"), (input.ReplacementCandidates[0].UnitKey, input.ReplacementCandidates[0].UnitStatusClass));
        Assert.Equal(new[] { "order", "order_line", "unit", "other_order_line", "unit" }, input.Evidence.Select(e => e.Kind));
        Assert.Equal("complete", input.Completeness.SubRentals);
    }

    [Fact]
    public void Evaluator_message_has_opaque_keys_only()
    {
        var json = JsonSerializer.Serialize(Build(Case("C10")).Built!.Input, IntelligenceJson.Options);
        foreach (var forbidden in new[] { "f5", "TP5", "RO-", "41010", "TSTP05", "PLT", "/rental-orders", "/equipment" })
            Assert.DoesNotContain(forbidden, json);
    }

    [Fact]
    public void Line_without_a_unit_is_sent_without_unit()
    {
        var o = Assert.Single(Build(Case("C13")).Built!.Input.Obligations);
        Assert.Null(o.UnitKey);
        Assert.Null(o.Ownership);
        Assert.Empty(o.SupplierCover);
    }

    [Fact]
    public void Not_assessable_scenario_never_builds_an_evaluator_message()
    {
        Assert.Null(Build(Case("C11")).Built);
        Assert.Throws<InvalidOperationException>(() =>
            ExtensionInputBuilder.Build(Case("C11"), Build(Case("C11")).Scenario, Assessment, AssessedAt, CorrelationId));
    }
}
