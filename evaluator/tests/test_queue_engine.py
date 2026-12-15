"""P06 EL-W06-03: queue rules EL-QUEUE-1.0 against the independent, hand-calculated EL-S12 / EL-T31 oracle
(contracts/portfolio-queue-v1/fixtures/EL-S12_oracle_cases.json) and the contract rules of sections 4.1 - 4.6."""

import copy
import json

import pytest

from conftest import REPO_ROOT
from easylift_evaluator.queue_contract import (NEXT_CHECK_FUNCTION, check_queue_evaluation_semantics,
                                               check_queue_shape)
from easylift_evaluator.queue_engine import evaluate_queue, order_findings, quotation_findings

CONTRACT = REPO_ROOT / "contracts" / "portfolio-queue-v1"
ORACLE = json.loads((CONTRACT / "fixtures" / "EL-S12_oracle_cases.json").read_text(encoding="utf-8"))
CASES = {c["id"]: c for c in ORACLE["cases"]}


def run(case_id: str) -> dict:
    msg = CASES[case_id]["input"]
    ev = evaluate_queue(copy.deepcopy(msg))
    check_queue_shape(ev, "portfolio_queue_evaluation")
    check_queue_evaluation_semantics(ev, msg)
    return ev


@pytest.mark.parametrize("case_id", sorted(CASES))
def test_every_oracle_case_equals_the_hand_calculated_answer(case_id):
    ev = run(case_id)
    for key, want in CASES[case_id]["expected"].items():
        assert ev[key] == want, f"{case_id}: {key}"


def test_example_evaluation_is_the_answer_to_the_example_input():
    msg = json.loads((CONTRACT / "examples" / "03_portfolio_queue_input.json").read_text(encoding="utf-8"))
    want = json.loads((CONTRACT / "examples" / "04_portfolio_queue_evaluation.json").read_text(encoding="utf-8"))
    assert evaluate_queue(msg) == want


def test_el_s12_unrelated_order_omitted_and_order_before_quote():
    ev = run("Q01")
    assert [g["anchorKey"] for g in ev["groups"]] == ["A3", "A1"]
    assert [f["code"] for f in ev["groups"][1]["findings"]] == ["return_unconfirmed", "supplier_unconfirmed"]


def test_narrow_and_broad_quotation_group_is_identical():
    broad = next(g for g in run("Q01")["groups"] if g["anchorKey"] == "A1")
    narrow = run("Q02")["groups"]
    assert narrow == [broad]


def test_reasons_of_other_plans_are_not_findings():
    q = copy.deepcopy(CASES["Q01"]["input"]["candidates"][0]["quotation"])
    assert "equipment_conflict" not in [f["code"] for f in quotation_findings(q)]


def test_supported_plan_or_no_next_action_is_not_actionable():
    q = copy.deepcopy(CASES["Q01"]["input"]["candidates"][0]["quotation"])
    q["nextAction"] = None
    assert quotation_findings(q) == []
    q["plans"][1]["state"] = "feasible"
    q["nextAction"] = {"code": "review_supported_plan", "planRef": "P2"}
    assert quotation_findings(q) == []


def test_financial_reasons_are_never_findings():
    q = {"plans": [{"planRef": "P1", "state": "conditional",
                    "reasonCodes": ["commercial_basis_unconfirmed", "material_cost_missing"]}],
         "nextAction": {"code": "verify_commercial_terms", "planRef": "P1"}}
    found = quotation_findings(q)
    assert [f["code"] for f in found] == ["plan_conditions_unconfirmed"]
    assert found[0]["reviewerFunction"] == NEXT_CHECK_FUNCTION["verify_commercial_terms"] == "commercial_review"


def test_every_plan_infeasible_without_mapped_reason_is_one_summary_finding():
    q = {"plans": [{"planRef": "P1", "state": "infeasible", "reasonCodes": ["unsupported_supply_class"]}],
         "nextAction": {"code": "review_alternatives", "planRef": None}}
    assert [(f["code"], f["nextCheck"]) for f in quotation_findings(q)] == [("no_feasible_plan", "review_alternatives")]


def test_order_findings_are_unique_per_state_and_next_check_and_skip_non_actionable():
    o = {"segments": [
        {"startDate": "2027-01-01", "endDateExclusive": "2027-02-01", "state": "covered_confirmed", "nextCheck": "none"},
        {"startDate": "2027-01-01", "endDateExclusive": "2027-02-01", "state": "covered_alternate", "nextCheck": "none"},
        {"startDate": "2027-02-01", "endDateExclusive": "2027-03-01", "state": "period_open", "nextCheck": "await_period_end"},
        {"startDate": "2026-11-01", "endDateExclusive": "2026-12-01", "state": "pending_draft", "nextCheck": "confirm_draft_invoice"},
        {"startDate": "2026-12-01", "endDateExclusive": "2027-01-01", "state": "pending_draft", "nextCheck": "confirm_draft_invoice"}]}
    assert [(f["code"], f["nextCheck"]) for f in order_findings(o)] == [("pending_draft", "confirm_draft_invoice")]


def test_not_assessed_candidates_are_never_groups_and_make_the_result_partial():
    for case_id in ("Q08", "Q09", "Q10"):
        ev = run(case_id)
        assert ev["completeness"]["state"] == "partial"


def test_repeated_evaluation_is_identical():
    msg = CASES["Q18"]["input"]
    assert evaluate_queue(copy.deepcopy(msg)) == evaluate_queue(copy.deepcopy(msg))


def test_engine_reads_no_clock_database_or_network():
    import easylift_evaluator.queue_engine as m
    text = open(m.__file__, encoding="utf-8").read()
    for forbidden in ("datetime.now", "date.today", "time.time", "import requests", "import socket", "psycopg",
                      "sqlalchemy", "open("):
        assert forbidden not in text
