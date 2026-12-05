"""P02 EL-W02-03: mixed plans (owned + investor + supplier) — EL-T07 (EL-S01 oracle), EL-T08, EL-T09, EL-T12.

The expected numbers below are worked out BY HAND from the scenario (independent oracle), not copied from the engine.
Synthetic test data only.
"""

import copy

from conftest import owned_claim, owned_input
from easylift_evaluator.contract import check_result_semantics, check_shape
from easylift_evaluator.engine import evaluate

DEC1, DEC8, JAN30 = "2026-12-01T00:00:00Z", "2026-12-08T00:00:00Z", "2027-01-30T00:00:00Z"


def _run(msg):
    result = evaluate(msg)
    check_shape(result, "evaluation_result")
    check_result_semantics(result, msg)
    return result


def _claim(key, supply_type, *, capacity=1, gates=None, blocked=(), window=(DEC1, JAN30)):
    c = owned_claim(key, gates=gates, blocked=blocked, window=window)
    c["supplyType"] = supply_type
    c["capacityUnits"] = capacity
    return c


def _supplier(key="supplier-1", *, commitment="pending", capacity=1, window=(DEC1, JAN30)):
    return _claim(key, "supplier_sub_rental", capacity=capacity, window=window,
                  gates={"supplier_commitment": commitment, "maintenance": "not_applicable",
                         "return_readiness": "not_applicable"})


def _two_plans(required, owned_claims, mixed_extra, supplier_state="complete"):
    msg = owned_input(required, owned_claims)
    mixed = {"planKey": "plan-mixed", "planType": "mixed",
             "coverageClaims": copy.deepcopy(owned_claims) + mixed_extra, "costComponents": []}
    msg["candidatePlans"].append(mixed)
    ids = {e["evidenceId"] for e in msg["evidence"]}
    for c in mixed_extra:
        for x in c["evidenceIds"] + [y for g in c["gates"] for y in g["evidenceIds"]]:
            if x not in ids:
                ids.add(x)
                msg["evidence"].append({"evidenceId": x, "kind": "observed", "observedAt": "2026-11-30T10:00:00Z"})
    msg["evidence"].sort(key=lambda e: e["evidenceId"])
    msg["projections"].append({"code": "fleet", "state": "complete", "observedAt": "2026-11-30T10:00:00Z", "evidenceIds": []})
    msg["projections"].append({"code": "supplier", "state": supplier_state,
                               "observedAt": None if supplier_state == "unavailable" else "2026-11-30T10:00:00Z",
                               "evidenceIds": ["e-supplier-1"] if supplier_state != "complete" else []})
    return msg


def _rows(plan):
    return [(c["interval"]["startUtc"], c["interval"]["endUtcExclusive"], c["verifiedUnits"], c["conditionalUnits"])
            for c in plan["coverage"]]


def _s01():
    # EL-S01: two units needed 1 Dec -> 30 Jan. Owned u1 verified. Owned u2 committed elsewhere until 8 Dec.
    # Supplier can provide one unit from 1 Dec, commitment pending.
    owned = [owned_claim("u1"), owned_claim("u2", blocked=[(DEC1, DEC8)])]
    return _two_plans(2, owned, [_supplier()])


def test_EL_T07_S01_owned_plan_is_infeasible_for_the_requested_start():
    plan = _run(_s01())["plans"][0]
    assert plan["planKey"] == "plan-owned"
    assert plan["state"] == "infeasible"
    # Hand calculation: 1-8 Dec only u1 (u2 busy) -> 1 of 2; 8 Dec-30 Jan u1 + u2 -> 2 of 2.
    assert _rows(plan) == [(DEC1, DEC8, 1, 0), (DEC8, JAN30, 2, 0)]
    assert "equipment_conflict" in [r["code"] for r in plan["reasons"]]


def test_EL_T07_S01_mixed_plan_is_conditional_one_verified_one_conditional_at_the_start():
    result = _run(_s01())
    plan = result["plans"][1]
    assert plan["planKey"] == "plan-mixed"
    assert plan["state"] == "conditional"
    # Hand calculation: 1-8 Dec u1 verified + supplier conditional; from 8 Dec u1 + u2 verified (verified preferred).
    assert _rows(plan) == [(DEC1, DEC8, 1, 1), (DEC8, JAN30, 2, 0)]
    # Why: the supplier commitment is pending, and u2's conflict explains why it is needed (1-8 Dec).
    assert [r["code"] for r in plan["reasons"]] == ["supplier_unconfirmed", "equipment_conflict"]
    assert result["nextAction"] == {"code": "confirm_supplier", "planKey": "plan-mixed",
                                    "evidenceIds": ["e-supplier-1"]}


def test_EL_T08_supplier_capacity_offered_to_two_requirements_is_used_once():
    # Two requirements of 1 unit each, only one supplier vehicle (same supplyKey on both): at most 1 unit in total.
    msg = _two_plans(1, [], [_supplier()])
    msg["requirements"].append({"requirementKey": "line-2", "requiredUnits": 1, "evidenceIds": ["e-req", "e-dates"]})
    second = _supplier()
    second["requirementKey"] = "line-2"
    msg["candidatePlans"][1]["coverageClaims"].append(second)
    plan = _run(msg)["plans"][1]
    used = sum(c["verifiedUnits"] + c["conditionalUnits"] for c in plan["coverage"])
    assert used == 1
    assert plan["state"] == "infeasible"


def test_EL_T08_supplier_capacity_of_two_covers_two_units():
    plan = _run(_two_plans(2, [], [_supplier(capacity=2)]))["plans"][1]
    assert _rows(plan) == [(DEC1, JAN30, 0, 2)]
    assert plan["state"] == "conditional"


def test_EL_T09_draft_supplier_unknown_never_becomes_coverage():
    owned = [owned_claim("u1"), owned_claim("u2", blocked=[(DEC1, DEC8)])]
    plan = _run(_two_plans(2, owned, [_supplier(commitment="unknown")]))["plans"][1]
    assert _rows(plan)[0] == (DEC1, DEC8, 1, 0)                 # the unknown supplier unit is not counted
    assert plan["state"] == "insufficient_evidence"             # could be covered if confirmed -> not "infeasible"
    assert "supplier_unconfirmed" in [r["code"] for r in plan["reasons"]]


def test_EL_T09_supplier_window_boundary_is_half_open_same_day_handover():
    # u2 is busy until 8 Dec; supplier is available 1 Dec up to 8 Dec (8 Dec not included): no gap, no overlap.
    owned = [owned_claim("u1"), owned_claim("u2", blocked=[(DEC1, DEC8)])]
    plan = _run(_two_plans(2, owned, [_supplier(window=(DEC1, DEC8))]))["plans"][1]
    assert _rows(plan) == [(DEC1, DEC8, 1, 1), (DEC8, JAN30, 2, 0)]
    assert plan["state"] == "conditional"


def test_EL_T09_supplier_ending_one_day_early_leaves_a_visible_gap():
    owned = [owned_claim("u1"), owned_claim("u2", blocked=[(DEC1, DEC8)])]
    plan = _run(_two_plans(2, owned, [_supplier(window=(DEC1, "2026-12-07T00:00:00Z"))]))["plans"][1]
    assert _rows(plan)[:2] == [(DEC1, "2026-12-07T00:00:00Z", 1, 1), ("2026-12-07T00:00:00Z", DEC8, 1, 0)]
    assert plan["state"] == "infeasible"


def test_EL_T09_investor_unit_follows_owned_rules_and_pending_readiness_stays_conditional():
    owned = [owned_claim("u1"), owned_claim("u2", blocked=[(DEC1, DEC8)])]
    investor = _claim("inv", "investor_owned", gates={"equipment_fit": "pending"})
    plan = _run(_two_plans(2, owned, [investor]))["plans"][1]
    assert _rows(plan) == [(DEC1, DEC8, 1, 1), (DEC8, JAN30, 2, 0)]
    assert plan["state"] == "conditional"
    assert "equipment_fit_unconfirmed" in [r["code"] for r in plan["reasons"]]


def test_EL_T12_unavailable_supplier_source_keeps_mixed_plan_insufficient_but_owned_plan_unchanged():
    msg = _s01()
    msg["projections"] = [p for p in msg["projections"] if p["code"] != "supplier"]
    msg["projections"].append({"code": "supplier", "state": "unavailable", "observedAt": None, "evidenceIds": ["e-supplier-1"]})
    result = _run(msg)
    owned, mixed = result["plans"]
    assert owned["state"] == "infeasible"                       # does not depend on the supplier source
    assert mixed["state"] == "insufficient_evidence"
    assert "source_unavailable" in [r["code"] for r in mixed["reasons"]]
    assert "source_unavailable" in [x["code"] for x in result["limitations"]]


def test_EL_T12_stale_supplier_source_is_kept_as_stale():
    msg = _s01()
    for p in msg["projections"]:
        if p["code"] == "supplier":
            p["state"], p["evidenceIds"] = "stale", ["e-supplier-1"]
    mixed = _run(msg)["plans"][1]
    assert mixed["state"] == "insufficient_evidence"
    assert "data_stale" in [r["code"] for r in mixed["reasons"]]


def test_EL_T12_complete_sources_allow_a_verified_result_only_from_verified_coverage():
    # A mixed plan with only verified owned units is feasible; adding a pending supplier does not make it worse.
    owned = [owned_claim("u1"), owned_claim("u2")]
    plans = _run(_two_plans(2, owned, [_supplier()]))["plans"]
    assert [p["state"] for p in plans] == ["feasible", "feasible"]
    assert _rows(plans[1]) == [(DEC1, JAN30, 2, 0)]


def test_mixed_plan_result_does_not_depend_on_claim_order():
    msg = _s01()
    reversed_msg = copy.deepcopy(msg)
    reversed_msg["candidatePlans"][1]["coverageClaims"].reverse()
    assert _run(msg) == _run(reversed_msg)


# ── Step 2 review §3: supplier capacity as time slices (one supply key per slice and tier) ──────────────────────

DEC5, DEC10, DEC20 = "2026-12-05T00:00:00Z", "2026-12-10T00:00:00Z", "2026-12-20T00:00:00Z"


def _slices_confirmed_1_overlapping_draft_2():
    # Confirmed 1 unit 1-10 Dec, draft 2 units 5-20 Dec (same supplier, same category), as .NET sends them:
    # 1-5 Dec: 1 committed | 5-10 Dec: 1 committed + 1 candidate | 10-20 Dec: 2 candidate.
    return [
        _supplier("supplier-1-p1c", window=(DEC1, DEC5)),
        _supplier("supplier-1-p2c", window=(DEC5, DEC10)),
        _supplier("supplier-1-p2d", commitment="unknown", window=(DEC5, DEC10)),
        _supplier("supplier-1-p3d", commitment="unknown", capacity=2, window=(DEC10, DEC20)),
    ]


def test_review3_draft_quantity_never_becomes_a_confirmed_commitment():
    msg = _two_plans(2, [], _slices_confirmed_1_overlapping_draft_2(), )
    msg["serviceWindow"]["interval"]["endUtcExclusive"] = DEC20
    plan = _run(msg)["plans"][1]
    # Hand calculation: at most ONE conditional unit, and only 1-10 Dec; nothing counted 10-20 Dec.
    assert _rows(plan) == [(DEC1, DEC5, 0, 1), (DEC5, DEC10, 0, 1), (DEC10, DEC20, 0, 0)]
    assert max(c["conditionalUnits"] for c in plan["coverage"]) == 1
    assert plan["state"] == "infeasible"     # even if every draft unit were confirmed, 1-5 Dec has only 1 unit


def test_review3_capacity_is_offered_only_inside_its_own_slice():
    # A committed slice 5-10 Dec cannot cover 1-5 Dec or 10-20 Dec.
    msg = _two_plans(1, [], [_supplier("supplier-1-p1c", window=(DEC5, DEC10))])
    msg["serviceWindow"]["interval"]["endUtcExclusive"] = DEC20
    plan = _run(msg)["plans"][1]
    assert _rows(plan) == [(DEC1, DEC5, 0, 0), (DEC5, DEC10, 0, 1), (DEC10, DEC20, 0, 0)]
    assert [r["code"] for r in plan["reasons"]] == ["incomplete_coverage", "supplier_unconfirmed"]


def test_review3_slices_never_count_the_same_capacity_twice_in_a_segment():
    # Two requirements, both offered the same slice keys: in every segment at most the slice's capacity is used.
    msg = _two_plans(1, [], _slices_confirmed_1_overlapping_draft_2())
    msg["serviceWindow"]["interval"]["endUtcExclusive"] = DEC20
    msg["requirements"].append({"requirementKey": "line-2", "requiredUnits": 1, "evidenceIds": ["e-req", "e-dates"]})
    for c in _slices_confirmed_1_overlapping_draft_2():
        c["requirementKey"] = "line-2"
        msg["candidatePlans"][1]["coverageClaims"].append(c)
    plan = _run(msg)["plans"][1]
    for s, e in ((DEC1, DEC5), (DEC5, DEC10), (DEC10, DEC20)):
        used = sum(c["verifiedUnits"] + c["conditionalUnits"] for c in plan["coverage"]
                   if c["interval"]["startUtc"] <= s and e <= c["interval"]["endUtcExclusive"])
        assert used <= 1


def test_review3_partially_returned_capacity_is_unknown_not_available():
    # .NET sends a partially returned sub-rental only as a candidate (unknown): never counted.
    msg = _two_plans(1, [], [_supplier("supplier-1-p1d", commitment="unknown")])
    plan = _run(msg)["plans"][1]
    assert _rows(plan) == [(DEC1, JAN30, 0, 0)]
    assert plan["state"] == "insufficient_evidence"


def test_not_offered_slice_does_not_add_a_misleading_reason_when_the_period_is_covered():
    # Owned u1 verified all period + supplier slice only 1-8 Dec, need 2: 8 Dec-30 Jan is short -> infeasible with
    # incomplete_coverage; 1-8 Dec is conditional. The slice outside its window is not reported as "unavailable".
    plan = _run(_two_plans(2, [owned_claim("u1")], [_supplier(window=(DEC1, DEC8))]))["plans"][1]
    assert _rows(plan) == [(DEC1, DEC8, 1, 1), (DEC8, JAN30, 1, 0)]
    assert plan["state"] == "infeasible"
    assert [r["code"] for r in plan["reasons"]] == ["supplier_unconfirmed", "incomplete_coverage"]
