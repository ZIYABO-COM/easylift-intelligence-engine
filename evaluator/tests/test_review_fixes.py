"""P01 review items R1-A (order-independent allocation) and R1-B (stale or unavailable sources).
Synthetic test data only."""

import copy
import itertools

from conftest import owned_claim, owned_input
from easylift_evaluator.contract import check_result_semantics, check_shape
from easylift_evaluator.engine import evaluate


def _run(msg):
    result = evaluate(msg)
    check_shape(result, "evaluation_result")
    check_result_semantics(result, msg)
    return result


def _two_requirements(claims):
    msg = owned_input(1, claims)
    msg["requirements"].append({"requirementKey": "line-2", "requiredUnits": 1, "evidenceIds": ["e-req"]})
    return msg


def _summary(result):
    """Business outcome that must not depend on input order: plan state + covered units per requirement."""
    plan = result["plans"][0]
    rows = sorted((c["requirementKey"], c["interval"]["startUtc"], c["verifiedUnits"], c["conditionalUnits"])
                  for c in plan["coverage"])
    return plan["state"], rows


def _all_orders(msg):
    """Every order of requirements x every order of claims (same facts)."""
    for reqs in itertools.permutations(msg["requirements"]):
        for claims in itertools.permutations(msg["candidatePlans"][0]["coverageClaims"]):
            m = copy.deepcopy(msg)
            m["requirements"] = list(copy.deepcopy(reqs))
            m["candidatePlans"][0]["coverageClaims"] = list(copy.deepcopy(claims))
            yield m


# ── R1-A: shared equipment allocation ──

def test_unit_that_fits_both_requirements_goes_where_it_is_needed():
    # X fits line-1 or line-2; Y fits only line-1. Valid plan: Y -> line-1, X -> line-2.
    msg = _two_requirements([owned_claim("x"), owned_claim("x", requirement_key="line-2"), owned_claim("y")])
    for m in _all_orders(msg):
        state, rows = _summary(_run(m))
        assert state == "feasible", "a valid assignment exists, so the plan must not be infeasible"
        assert all(verified == 1 for _, _, verified, _ in rows)


def test_order_never_changes_the_business_outcome():
    msg = _two_requirements([
        owned_claim("x"),
        owned_claim("x", requirement_key="line-2"),
        owned_claim("y", requirement_key="line-2", gates={"return_readiness": "pending"}),
        owned_claim("z", blocked=[("2026-12-01T00:00:00Z", "2026-12-10T00:00:00Z")]),
    ])
    outcomes = {(_summary(r := _run(m))[0], tuple(_summary(r)[1])) for m in _all_orders(msg)}
    assert len(outcomes) == 1


def test_full_coverage_is_preferred_over_one_extra_verified_unit():
    # X is verified for line-1 but only conditional (fit to confirm) for line-2; Y is conditional for line-1.
    # Using X for line-1 would leave line-2 uncovered (infeasible). Y -> line-1 and X -> line-2 covers both.
    msg = _two_requirements([
        owned_claim("x"),
        owned_claim("x", requirement_key="line-2", gates={"equipment_fit": "pending"}),
        owned_claim("y", gates={"equipment_fit": "pending"}),
    ])
    for m in _all_orders(msg):
        state, rows = _summary(_run(m))
        assert state == "conditional"
        assert sum(v + c for _, _, v, c in rows) == 2


def test_verified_units_are_preferred_when_coverage_is_equal():
    msg = owned_input(1, [owned_claim("a", gates={"return_readiness": "pending"}), owned_claim("b")])
    for m in _all_orders(msg):
        state, rows = _summary(_run(m))
        assert state == "feasible"
        assert rows[0][2:] == (1, 0)


def test_gap_coverable_by_an_unknown_unit_is_insufficient_evidence_not_infeasible():
    msg = owned_input(2, [owned_claim("a"), owned_claim("b", gates={"maintenance": "unknown"})])
    assert _run(msg)["plans"][0]["state"] == "insufficient_evidence"


def test_gap_not_coverable_even_with_unknown_units_is_infeasible():
    msg = owned_input(3, [owned_claim("a"), owned_claim("b", gates={"maintenance": "unknown"})])
    assert _run(msg)["plans"][0]["state"] == "infeasible"


# ── R1-B: stale or unavailable critical sources ──

def _with_projection(msg, code, state):
    msg["projections"].append({"code": code, "state": state,
                               "observedAt": None if state in ("missing", "unavailable") else "2026-11-30T09:00:00Z",
                               "evidenceIds": ["e-req"]})
    return msg


def test_stale_fleet_data_never_gives_a_verified_plan():
    r = _run(_with_projection(owned_input(1, [owned_claim("a")]), "fleet", "stale"))
    plan = r["plans"][0]
    assert plan["state"] == "insufficient_evidence"
    assert "data_stale" in [x["code"] for x in plan["reasons"]]
    assert r["nextAction"]["code"] != "review_supported_plan"


def test_unavailable_requirements_source_never_gives_a_verified_plan():
    plan = _run(_with_projection(owned_input(1, [owned_claim("a")]), "requirements", "unavailable"))["plans"][0]
    assert plan["state"] == "insufficient_evidence"
    assert "source_unavailable" in [x["code"] for x in plan["reasons"]]


def test_missing_driver_site_source_never_gives_a_verified_plan():
    plan = _run(_with_projection(owned_input(1, [owned_claim("a")]), "driver_site", "missing"))["plans"][0]
    assert plan["state"] == "insufficient_evidence"


def test_stale_data_cannot_prove_infeasibility_either():
    claim = owned_claim("a", blocked=[("2026-12-01T00:00:00Z", "2027-01-30T00:00:00Z")])
    plan = _run(_with_projection(owned_input(1, [claim]), "fleet", "stale"))["plans"][0]
    assert plan["state"] == "insufficient_evidence"


def test_non_critical_source_gap_does_not_change_an_owned_plan():
    plan = _run(_with_projection(owned_input(1, [owned_claim("a")]), "commercial", "unavailable"))["plans"][0]
    assert plan["state"] == "feasible"