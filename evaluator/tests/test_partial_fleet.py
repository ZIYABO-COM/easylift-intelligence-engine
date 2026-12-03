"""P01 review item R4-A: a partial (truncated) fleet list must not give a definitive unsupported conclusion.
Synthetic test data only."""

from conftest import owned_claim, owned_input
from easylift_evaluator.contract import check_result_semantics, check_shape
from easylift_evaluator.engine import evaluate


def _run(msg):
    result = evaluate(msg)
    check_shape(result, "evaluation_result")
    check_result_semantics(result, msg)
    return result


def _fleet(msg, state):
    msg["projections"].append({"code": "fleet", "state": state, "observedAt": "2026-11-30T10:00:00Z",
                               "evidenceIds": ["e-req"]})
    return msg


def _plan(msg):
    return _run(msg)["plans"][0]


def test_control_complete_fleet_with_a_real_gap_is_infeasible():
    # 3 units required, only 2 owned units exist and the list is complete: the gap is proven.
    plan = _plan(_fleet(owned_input(3, [owned_claim("a"), owned_claim("b")]), "complete"))
    assert plan["state"] == "infeasible"


def test_truncated_fleet_cannot_prove_infeasible():
    # Same facts, but the candidate list was cut (more than 100 units in the category): an omitted unit
    # could close the gap, so the answer must be "insufficient evidence", not "infeasible".
    plan = _plan(_fleet(owned_input(3, [owned_claim("a"), owned_claim("b")]), "partial"))
    assert plan["state"] == "insufficient_evidence"
    reason = next(r for r in plan["reasons"] if r["code"] == "incomplete_coverage")
    assert "e-req" in reason["evidenceIds"]          # points to the fleet projection evidence


def test_truncated_fleet_with_every_listed_unit_blocked_is_not_infeasible():
    busy = [("2026-12-01T00:00:00Z", "2027-01-30T00:00:00Z")]
    plan = _plan(_fleet(owned_input(1, [owned_claim("a", blocked=busy)]), "partial"))
    assert plan["state"] == "insufficient_evidence"


def test_truncated_fleet_keeps_a_fully_covered_plan():
    # Extra (omitted) units can only add coverage: a plan already covered by listed units stays as it is.
    assert _plan(_fleet(owned_input(1, [owned_claim("a")]), "partial"))["state"] == "feasible"
    conditional = owned_claim("a", gates={"return_readiness": "pending"})
    assert _plan(_fleet(owned_input(1, [conditional]), "partial"))["state"] == "conditional"


def test_truncated_fleet_never_suggests_reviewing_a_supported_plan_when_short():
    r = _run(_fleet(owned_input(3, [owned_claim("a"), owned_claim("b")]), "partial"))
    assert r["nextAction"]["code"] != "review_supported_plan"
