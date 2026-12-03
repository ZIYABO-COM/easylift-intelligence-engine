using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Domain.Enums;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P01 Step 4 review items (no database, no evaluator):
/// R4-A: a partial (truncated) fleet list is flagged and can never support an "infeasible" answer.
/// R4-B: claimed coverage must be achievable with the eligible PHYSICAL units, not only fit aggregate totals.
/// </summary>
public sealed class ReviewR4Tests
{
    private const string Start = "2027-01-09T20:00:00Z";
    private const string End = "2027-01-19T20:00:00Z";

    // ── Helpers: a small evaluation input and a hand-written answer ──

    private static CoverageClaimDto Claim(string requirement, string unit, string? pending = null,
        (string Start, string End)? blocked = null)
        => new()
        {
            RequirementKey = requirement,
            SupplyKey = unit,
            SupplyType = "owned",
            CapacityUnits = 1,
            CandidateWindow = new IntervalDto { StartUtc = Start, EndUtcExclusive = End },
            BlockedWindows = blocked is null ? new() : new()
            {
                new BlockedWindowDto { Interval = new IntervalDto { StartUtc = blocked.Value.Start, EndUtcExclusive = blocked.Value.End }, EvidenceIds = new() { "e-x" } }
            },
            Gates = new()
            {
                new GateDto { Code = "equipment_fit", State = "passed", EvidenceIds = new() { "e-x" } },
                new GateDto { Code = "return_readiness", State = pending == "return_readiness" ? "pending" : "passed", EvidenceIds = new() { "e-x" } }
            },
            EvidenceIds = new() { "e-x" }
        };

    private static EvaluationInput Input(Dictionary<string, int> requirements, List<CoverageClaimDto> claims, string fleet = "complete")
        => new()
        {
            CorrelationId = Guid.Parse("11111111-2222-4333-8444-555555555555"),
            AssessmentKey = "qa-test",
            AssessedAt = "2026-12-03T06:00:00Z",
            Policy = new EvaluationPolicyDto { RuleVersion = ContractVersions.Rule, EconomicPolicyVersion = null },
            ServiceWindow = new EvaluationWindowDto { Interval = new IntervalDto { StartUtc = Start, EndUtcExclusive = End }, Basis = "scenario" },
            Requirements = requirements.Select(r => new RequirementInputDto { RequirementKey = r.Key, RequiredUnits = r.Value, EvidenceIds = new() { "e-x" } }).ToList(),
            CandidatePlans = new() { new CandidatePlanDto { PlanKey = "plan-owned", PlanType = "owned", CoverageClaims = claims, CostComponents = new() } },
            Projections = new()
            {
                new ProjectionDto { Code = "requirements", State = "complete", ObservedAt = "2026-12-03T06:00:00Z", EvidenceIds = new() { "e-x" } },
                new ProjectionDto { Code = "fleet", State = fleet, ObservedAt = "2026-12-03T06:00:00Z", EvidenceIds = new() { "e-x" } }
            },
            Evidence = new() { new InternalEvidenceDto { EvidenceId = "e-x", Kind = "observed", ObservedAt = "2026-12-03T06:00:00Z" } }
        };

    private static EvaluationResult Answer(EvaluationInput input, string state, params (string Requirement, int Verified, int Conditional)[] rows)
        => new()
        {
            Kind = "evaluation_result",
            SchemaVersion = input.SchemaVersion,
            CorrelationId = input.CorrelationId,
            AssessmentKey = input.AssessmentKey,
            RuleVersion = input.Policy.RuleVersion,
            AssessmentState = "assessed",
            Plans = new()
            {
                new InternalPlanDto
                {
                    PlanKey = "plan-owned",
                    PlanType = "owned",
                    State = state,
                    Coverage = rows.Select(r => new CoverageDto
                    {
                        RequirementKey = r.Requirement,
                        Interval = new IntervalDto { StartUtc = Start, EndUtcExclusive = End },
                        RequiredUnits = input.Requirements.Single(q => q.RequirementKey == r.Requirement).RequiredUnits!.Value,
                        VerifiedUnits = r.Verified,
                        ConditionalUnits = r.Conditional,
                        EvidenceIds = new()
                    }).ToList(),
                    Reasons = new()
                }
            },
            Economics = new InternalEconomicsDto { State = "unavailable", KnownCosts = new List<JsonElement>(), Limitations = new() },
            Limitations = new(),
            NextAction = null
        };

    private static bool Unachievable(IReadOnlyList<string> errors) => errors.Any(e => e.Contains("cannot be achieved with the eligible units"));

    // ── R4-B: physical-unit validation ──

    [Fact]
    public void Shared_unit_counted_for_two_simultaneous_requirements_is_rejected_although_totals_look_fine()
    {
        // X fits line-1 OR line-2; Y fits only line-3. Totals: 2 units, at most 2 in use, 1 per requirement offered.
        // The answer claims line-1 AND line-2 covered at the same time: only X could do that, so it is impossible.
        var input = Input(new() { ["line-1"] = 1, ["line-2"] = 1, ["line-3"] = 1 },
            new() { Claim("line-1", "unit-x"), Claim("line-2", "unit-x"), Claim("line-3", "unit-y") });
        var errors = EvaluationResultValidator.Validate(input, Answer(input, "infeasible", ("line-1", 1, 0), ("line-2", 1, 0), ("line-3", 0, 0)));

        Assert.True(Unachievable(errors), string.Join("; ", errors));
    }

    [Fact]
    public void Control_the_achievable_assignment_with_the_same_units_is_accepted()
    {
        var input = Input(new() { ["line-1"] = 1, ["line-2"] = 1, ["line-3"] = 1 },
            new() { Claim("line-1", "unit-x"), Claim("line-2", "unit-x"), Claim("line-3", "unit-y") });
        var errors = EvaluationResultValidator.Validate(input, Answer(input, "infeasible", ("line-1", 1, 0), ("line-2", 0, 0), ("line-3", 1, 0)));

        Assert.Empty(errors);
    }

    [Fact]
    public void Conditional_unit_claimed_as_verified_is_rejected()
    {
        // X is verified, Y still needs a return confirmation (conditional). "2 verified" is impossible.
        var input = Input(new() { ["line-1"] = 2 }, new() { Claim("line-1", "unit-x"), Claim("line-1", "unit-y", pending: "return_readiness") });

        Assert.True(Unachievable(EvaluationResultValidator.Validate(input, Answer(input, "feasible", ("line-1", 2, 0)))));
        Assert.Empty(EvaluationResultValidator.Validate(input, Answer(input, "conditional", ("line-1", 1, 1))));
    }

    [Fact]
    public void Unit_blocked_for_the_period_cannot_be_counted()
    {
        var input = Input(new() { ["line-1"] = 1 }, new() { Claim("line-1", "unit-x", blocked: (Start, End)) });

        Assert.True(Unachievable(EvaluationResultValidator.Validate(input, Answer(input, "feasible", ("line-1", 1, 0)))));
    }

    // ── R4-A: partial (truncated) fleet list ──

    [Fact]
    public void Infeasible_is_rejected_when_the_fleet_list_is_partial()
    {
        var input = Input(new() { ["line-1"] = 3 }, new() { Claim("line-1", "unit-x"), Claim("line-1", "unit-y") }, fleet: "partial");

        var infeasible = EvaluationResultValidator.Validate(input, Answer(input, "infeasible", ("line-1", 2, 0)));
        var insufficient = EvaluationResultValidator.Validate(input, Answer(input, "insufficient_evidence", ("line-1", 2, 0)));

        Assert.Contains(infeasible, e => e.Contains("partial fleet list"));
        Assert.Empty(insufficient);
    }

    [Fact]
    public void Control_infeasible_is_accepted_when_the_fleet_list_is_complete()
    {
        var input = Input(new() { ["line-1"] = 3 }, new() { Claim("line-1", "unit-x"), Claim("line-1", "unit-y") });

        Assert.Empty(EvaluationResultValidator.Validate(input, Answer(input, "infeasible", ("line-1", 2, 0))));
    }

    [Fact]
    public void Builder_flags_a_truncated_candidate_list_as_partial_with_evidence()
    {
        var category = Guid.NewGuid();
        var units = Enumerable.Range(1, OwnedFleetProjectionBuilder.MaxCandidatesPerCategory + 2)
            .Select(i => new EquipmentSnapshot(Guid.NewGuid(), $"TST-U-{i:000}", $"TST unit {i}", category,
                VehicleSourceType.Own, EquipmentStatus.Available, true))
            .ToList();
        var quote = new QuotationSnapshot(Guid.NewGuid(), "QT-T", 0, QuotationStatus.Approved, QuotationType.Rental, null, Guid.NewGuid(),
            new[] { new QuotationLineSnapshot(Guid.NewGuid(), 1, units[0].Id, 3, null, "line 1") });

        var built = OwnedFleetProjectionBuilder.Build(new PreviewFacts(quote, null, units, new List<OrderCommitmentSnapshot>(), new List<MobilizationSnapshot>()),
            new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 20), new DateTime(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc),
            Guid.NewGuid(), new PreviewAccess(true, true, true));

        var fleet = built.Input.Projections.Single(p => p.Code == "fleet");
        Assert.Equal("partial", fleet.State);
        Assert.Equal(new[] { OwnedFleetProjectionBuilder.FleetPartialEvidenceId }, fleet.EvidenceIds);
        Assert.Equal("missing", built.Input.Evidence.Single(e => e.EvidenceId == OwnedFleetProjectionBuilder.FleetPartialEvidenceId).Kind);
        Assert.Equal(1 + OwnedFleetProjectionBuilder.MaxCandidatesPerCategory, built.Input.CandidatePlans[0].CoverageClaims.Count);
    }

    [Fact]
    public void Builder_keeps_a_complete_list_complete()
    {
        var category = Guid.NewGuid();
        var units = Enumerable.Range(1, 3)
            .Select(i => new EquipmentSnapshot(Guid.NewGuid(), $"TST-U-{i}", $"TST unit {i}", category,
                VehicleSourceType.Own, EquipmentStatus.Available, true))
            .ToList();
        var quote = new QuotationSnapshot(Guid.NewGuid(), "QT-T", 0, QuotationStatus.Approved, QuotationType.Rental, null, Guid.NewGuid(),
            new[] { new QuotationLineSnapshot(Guid.NewGuid(), 1, units[0].Id, 1, null, "line 1") });

        var built = OwnedFleetProjectionBuilder.Build(new PreviewFacts(quote, null, units, new List<OrderCommitmentSnapshot>(), new List<MobilizationSnapshot>()),
            new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 20), new DateTime(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc),
            Guid.NewGuid(), new PreviewAccess(true, true, true));

        var fleet = built.Input.Projections.Single(p => p.Code == "fleet");
        Assert.Equal("complete", fleet.State);
        Assert.Empty(fleet.EvidenceIds);
    }
}
