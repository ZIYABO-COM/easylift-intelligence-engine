"""P02 EL-W02-04: economics — EL-T10 / EL-S05 known-cost comparison without ranking.

Expected values are worked out BY HAND from the scenario (independent oracle). Synthetic test data only.
"""

import copy

from conftest import owned_claim, owned_input
from easylift_evaluator.contract import check_result_semantics, check_shape
from easylift_evaluator.engine import evaluate


def _run(msg):
    result = evaluate(msg)
    check_shape(result, "evaluation_result")
    check_result_semantics(result, msg)
    return result


def _cost(key, obligation, state, amount=None, currency="AED", tax="exclusive"):
    return {"costKey": key, "obligationKey": obligation, "state": state, "serviceWindow": None,
            "amount": None if amount is None else {"amount": amount, "currency": currency, "taxBasis": tax},
            "evidenceIds": [f"e-{key}"]}


def _two_options(costs_a, costs_b, policy=None):
    """Plan A and plan B both fully cover 1 unit with their own verified unit (coverage is equal)."""
    msg = owned_input(1, [owned_claim("u1")])
    msg["candidatePlans"] = [
        {"planKey": "plan-a", "planType": "owned", "coverageClaims": [owned_claim("u1")], "costComponents": costs_a},
        {"planKey": "plan-b", "planType": "owned", "coverageClaims": [owned_claim("u2")], "costComponents": costs_b},
    ]
    msg["policy"]["economicPolicyVersion"] = policy
    ids = {e["evidenceId"] for e in msg["evidence"]} | {"e-u2"}
    for c in costs_a + costs_b:
        ids |= set(c["evidenceIds"])
    msg["evidence"] = [{"evidenceId": e, "kind": "scenario_assumption" if e == "e-dates" else "observed",
                        "observedAt": None if e == "e-dates" else "2026-11-30T10:00:00Z"} for e in sorted(ids)]
    return msg


def _known(result):
    return {k["planKey"]: (k["knownCost"]["amount"], k["knownCost"]["currency"], k["knownCost"]["taxBasis"])
            for k in result["economics"]["knownCosts"]}


def _codes(result):
    return [x["code"] for x in result["economics"]["limitations"]]


def test_EL_T10_S05_known_subtotals_shown_missing_transport_named_no_ranking():
    # A: verified 18,000 + transport missing. B: verified 20,000. No economic policy.
    r = _run(_two_options([_cost("a-rate", "rate", "verified", "18000"), _cost("a-transport", "transport", "missing")],
                          [_cost("b-rate", "rate", "verified", "20000")]))
    assert _known(r) == {"plan-a": ("18000", "AED", "exclusive"), "plan-b": ("20000", "AED", "exclusive")}
    assert r["economics"]["state"] == "insufficient_evidence"            # no "cheapest" claim is possible
    assert r["economics"]["limitations"] == [{"code": "material_cost_missing", "evidenceIds": ["e-a-transport"]}]


def test_EL_T10_even_with_a_policy_a_missing_material_cost_withholds_comparison():
    r = _run(_two_options([_cost("a-rate", "rate", "verified", "18000"), _cost("a-transport", "transport", "missing")],
                          [_cost("b-rate", "rate", "verified", "20000")], policy="EP-TEST-1"))
    assert r["economics"]["state"] == "insufficient_evidence"


def test_EL_T10_comparable_only_with_policy_and_complete_same_basis_costs():
    r = _run(_two_options([_cost("a-rate", "rate", "verified", "18000")],
                          [_cost("b-rate", "rate", "verified", "20000")], policy="EP-TEST-1"))
    assert r["economics"]["state"] == "comparable"
    assert r["economics"]["limitations"] == []


def test_EL_T10_conflicting_tax_basis_between_plans_withholds_comparison():
    r = _run(_two_options([_cost("a-rate", "rate", "verified", "18000", tax="exclusive")],
                          [_cost("b-rate", "rate", "verified", "21000", tax="inclusive")], policy="EP-TEST-1"))
    assert r["economics"]["state"] == "insufficient_evidence"
    assert "commercial_basis_unconfirmed" in _codes(r)
    assert _known(r)["plan-b"] == ("21000", "AED", "inclusive")       # each subtotal stays in its own basis


def test_EL_T10_conflicting_currency_inside_one_plan_gives_no_subtotal_for_it():
    r = _run(_two_options([_cost("a-1", "rate", "verified", "100", currency="AED"),
                           _cost("a-2", "fuel", "verified", "50", currency="USD")],
                          [_cost("b-rate", "rate", "verified", "200")]))
    assert "plan-a" not in _known(r)                                   # never adds AED and USD
    assert "commercial_basis_unconfirmed" in _codes(r)


def test_EL_T10_true_zero_is_shown_missing_is_never_zero():
    r = _run(_two_options([_cost("a-rate", "rate", "verified", "0")],
                          [_cost("b-rate", "rate", "missing")]))
    assert _known(r) == {"plan-a": ("0", "AED", "exclusive")}          # verified zero is a real, shown amount
    assert "plan-b" not in _known(r)                                   # missing is absent, not 0
    assert "material_cost_missing" in _codes(r)


def test_verified_without_amount_is_treated_as_missing_not_zero():
    r = _run(_two_options([_cost("a-rate", "rate", "verified", None)], [_cost("b-rate", "rate", "verified", "5")]))
    assert "plan-a" not in _known(r)
    assert "material_cost_missing" in _codes(r)


def test_assumed_amount_is_not_added_and_is_reported():
    r = _run(_two_options([_cost("a-rate", "rate", "verified", "100"), _cost("a-payable", "owner", "assumed", "999")],
                          [_cost("b-rate", "rate", "verified", "200")]))
    assert _known(r)["plan-a"] == ("100", "AED", "exclusive")          # assumed 999 is not in the subtotal
    assert "commercial_basis_unconfirmed" in _codes(r)


def test_cost_of_a_supply_the_plan_does_not_use_is_not_counted():
    # Plan B offers u2 (verified) and a supplier key "s1"; u2 alone covers the need, so s1 is unused.
    msg = _two_options([_cost("a-rate", "rate", "verified", "100")], [])
    supplier = owned_claim("s1", gates={"supplier_commitment": "pending"})
    supplier["supplyType"] = "owned"
    msg["candidatePlans"][1]["coverageClaims"].append(supplier)
    msg["candidatePlans"][1]["costComponents"] = [_cost("s1-rate", "s1", "verified", "5000")]
    msg["evidence"].append({"evidenceId": "e-s1-rate", "kind": "observed", "observedAt": "2026-11-30T10:00:00Z"})
    msg["evidence"].append({"evidenceId": "e-s1", "kind": "observed", "observedAt": "2026-11-30T10:00:00Z"})
    msg["evidence"].sort(key=lambda e: e["evidenceId"])
    r = _run(msg)
    assert "plan-b" not in _known(r)          # 5,000 supplier cost not attributed: the supplier is not used

    # Now u2 is busy for the whole period: the plan must use s1, and its cost counts.
    busy = copy.deepcopy(msg)
    busy["candidatePlans"][1]["coverageClaims"][0]["blockedWindows"] = [
        {"interval": {"startUtc": "2026-12-01T00:00:00Z", "endUtcExclusive": "2027-01-30T00:00:00Z"}, "evidenceIds": ["e-u2"]}]
    assert _known(_run(busy))["plan-b"] == ("5000", "AED", "exclusive")


def test_without_cost_components_economics_stays_unavailable_as_in_P01():
    r = _run(owned_input(1, [owned_claim("u1")]))
    assert r["economics"] == {"state": "unavailable", "knownCosts": [], "limitations": []}
