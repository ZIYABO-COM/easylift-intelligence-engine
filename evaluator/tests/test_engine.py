"""Engine behaviour: golden example + P01 owned-fleet business rules (synthetic test data only)."""

import copy

from conftest import owned_claim, owned_input
from easylift_evaluator.contract import check_result_semantics, check_shape
from easylift_evaluator.engine import evaluate


def _run(msg):
    result = evaluate(msg)
    check_shape(result, "evaluation_result")
    check_result_semantics(result, msg)
    return result


def test_golden_example_03_gives_exactly_example_04(example_input, example_result):
    assert _run(example_input) == example_result


def test_deterministic_same_input_same_output(example_input):
    assert _run(copy.deepcopy(example_input)) == _run(copy.deepcopy(example_input))


def test_engine_does_not_modify_its_input(example_input):
    before = copy.deepcopy(example_input)
    _run(example_input)
    assert example_input == before


def test_two_free_owned_units_cover_two_required_is_feasible():
    r = _run(owned_input(2, [owned_claim("u1"), owned_claim("u2")]))
    plan = r["plans"][0]
    assert plan["state"] == "feasible"
    assert [(c["verifiedUnits"], c["conditionalUnits"]) for c in plan["coverage"]] == [(2, 0)]
    assert r["nextAction"]["code"] == "review_supported_plan"


def test_quantity_three_with_one_unit_is_one_identified_two_still_required():
    # P00 rule 10: Quantity 3 with one selected unit = 1 identified + 2 still required.
    r = _run(owned_input(3, [owned_claim("u1")]))
    plan = r["plans"][0]
    assert plan["coverage"][0]["requiredUnits"] == 3
    assert plan["coverage"][0]["verifiedUnits"] == 1
    assert plan["state"] == "infeasible"
    assert [x["code"] for x in plan["reasons"]] == ["incomplete_coverage"]


def test_booking_conflict_splits_the_window_and_blocks_only_the_overlap():
    claim = owned_claim("u1", blocked=[("2026-12-01T00:00:00Z", "2026-12-15T00:00:00Z")])
    plan = _run(owned_input(1, [claim]))["plans"][0]
    assert [(c["interval"]["startUtc"], c["verifiedUnits"]) for c in plan["coverage"]] == \
        [("2026-12-01T00:00:00Z", 0), ("2026-12-15T00:00:00Z", 1)]
    assert plan["state"] == "infeasible"
    assert plan["reasons"][0]["code"] == "equipment_conflict"


def test_same_day_handover_is_not_an_overlap_and_needs_no_one_day_buffer():
    # Half-open intervals: a booking ending at 1 Dec 00:00 does not overlap a rental starting then.
    claim = owned_claim("u1", blocked=[("2026-11-20T00:00:00Z", "2026-12-01T00:00:00Z")])
    plan = _run(owned_input(1, [claim]))["plans"][0]
    assert plan["state"] == "feasible"


def test_return_readiness_pending_makes_plan_conditional():
    # S1/S3: unit must be released / ready (status Available) before it can be verified.
    plan_result = _run(owned_input(1, [owned_claim("u1", gates={"return_readiness": "pending"})]))
    plan = plan_result["plans"][0]
    assert plan["state"] == "conditional"
    assert plan["coverage"][0]["conditionalUnits"] == 1 and plan["coverage"][0]["verifiedUnits"] == 0
    assert plan["reasons"][0]["code"] == "return_unconfirmed"
    assert plan_result["nextAction"]["code"] == "confirm_return"


def test_unknown_gate_gives_insufficient_evidence_not_available():
    plan = _run(owned_input(1, [owned_claim("u1", gates={"maintenance": "unknown"})]))["plans"][0]
    assert plan["state"] == "insufficient_evidence"
    assert plan["coverage"][0]["verifiedUnits"] == 0


def test_unknown_release_window_is_never_verified():
    plan = _run(owned_input(1, [owned_claim("u1", window=None)]))["plans"][0]
    assert plan["state"] == "insufficient_evidence"
    assert plan["reasons"][0]["code"] == "return_unconfirmed"


def test_blocked_gate_is_a_verified_constraint():
    plan = _run(owned_input(1, [owned_claim("u1", gates={"maintenance": "blocked"})]))["plans"][0]
    assert plan["state"] == "infeasible"
    assert plan["reasons"][0]["code"] == "maintenance_unconfirmed"


def test_missing_service_dates_give_insufficient_evidence():
    # EL-T06: without dates nothing is verified; ValidUntil is never used as a window.
    r = _run(owned_input(1, [owned_claim("u1")], window=None))
    assert r["assessmentState"] == "insufficient_evidence"
    assert r["plans"][0]["state"] == "insufficient_evidence"
    assert r["plans"][0]["coverage"] == []
    assert r["nextAction"]["code"] == "confirm_requirements"


def test_unresolved_quantity_gives_insufficient_evidence():
    msg = owned_input(1, [owned_claim("u1")])
    msg["requirements"][0]["requiredUnits"] = None
    r = _run(msg)
    assert r["assessmentState"] == "insufficient_evidence"
    assert r["plans"][0]["reasons"][0]["code"] == "requirement_unresolved"


def test_one_unit_is_never_counted_twice_across_concurrent_requirements():
    msg = owned_input(1, [owned_claim("u1"), owned_claim("u1", requirement_key="line-2")])
    msg["requirements"].append({"requirementKey": "line-2", "requiredUnits": 1, "evidenceIds": ["e-req"]})
    plan = _run(msg)["plans"][0]
    covered = sum(c["verifiedUnits"] for c in plan["coverage"])
    assert covered == 1
    assert plan["state"] == "infeasible"


def test_supplier_unit_in_owned_plan_is_rejected():
    claim = owned_claim("s1")
    claim["supplyType"] = "supplier_sub_rental"
    plan = _run(owned_input(1, [claim]))["plans"][0]
    assert plan["state"] == "infeasible"
    assert plan["reasons"][0]["code"] == "unsupported_supply_class"


def test_owned_only_preview_has_no_economics():
    r = _run(owned_input(1, [owned_claim("u1")]))
    assert r["economics"] == {"state": "unavailable", "knownCosts": [], "limitations": []}


def test_stale_source_is_reported_as_limitation():
    msg = owned_input(1, [owned_claim("u1")])
    msg["projections"].append({"code": "fleet", "state": "stale", "observedAt": "2026-11-30T09:00:00Z", "evidenceIds": ["e-u1"]})
    assert _run(msg)["limitations"] == [{"code": "data_stale", "evidenceIds": ["e-u1"]}]