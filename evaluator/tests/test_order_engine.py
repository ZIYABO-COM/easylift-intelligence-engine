"""P04 EL-W04-03: order-performance rules EL-ORDER-1.0 against the hand-checked oracles of
docs/P04/P04_Order_Performance_Contract_v1.md section 9 (EL-T28 / EL-T29).

Common facts: customer C1; order O1 (Monthly, unit U1, Active); segment January 2027; mobilization M1 for O1 / U1
1 Jan - 1 Feb 2027; timesheet T1 (M1, January) Approved; assessment date 15 Feb 2027.
"""

from __future__ import annotations

import copy

import pytest

from easylift_evaluator.order_contract import (
    check_order_evaluation_semantics, check_order_input_semantics, check_order_shape)
from easylift_evaluator.order_engine import evaluate_order
from easylift_evaluator.contract import ContractError

JAN = {"startDate": "2027-01-01", "endDateExclusive": "2027-02-01"}
FEB = {"startDate": "2027-02-01", "endDateExclusive": "2027-03-01"}


def base(invoices: list[dict] | None = None) -> dict:
    """S10b facts: linked deployment, Approved timesheet, complete reads, no invoice."""
    return {
        "kind": "order_performance_input", "schemaVersion": "1.0", "ruleVersion": "EL-ORDER-1.0",
        "quantificationPolicyVersion": None, "correlationId": "7d3c6f0e-2b1a-4c8e-9f10-5a6b7c8d9e01",
        "assessmentDate": "2027-02-15", "window": dict(JAN),
        "order": {"orderKey": "order-1", "statusClass": "billable", "rateBasis": "monthly", "customerKey": "cust-1"},
        "obligations": [{"obligationKey": "obl-1", "unitKey": "unit-1", "quantity": "1", "unitRate": None,
                         "segments": [dict(JAN)], "evidenceKeys": ["ev-1", "ev-2"]}],
        "deployments": [{"deploymentKey": "dep-1", "unitKey": "unit-1", "orderLinked": True,
                         "startDate": "2027-01-01", "endDateExclusive": "2027-02-01", "evidenceKeys": ["ev-3"]}],
        "work": [{"workKey": "work-1", "deploymentKey": "dep-1", "periodMonth": 1, "periodYear": 2027,
                  "status": "approved", "evidenceKeys": ["ev-4"]}],
        "invoices": invoices or [],
        "collections": [], "costs": [], "missingCostComponents": [],
        "completeness": {"orders": "complete", "deployments": "complete", "work": "complete",
                         "invoices": "complete", "costs": "not_in_scope"},
        "evidence": [{"evidenceKey": f"ev-{n}", "kind": k, "observedAt": "2027-02-15T06:00:00Z"}
                     for n, k in [(1, "order"), (2, "order_line"), (3, "deployment"), (4, "timesheet"),
                                  (5, "invoice"), (6, "invoice"), (7, "deployment"), (8, "order_line")]],
    }


def inv(key: int = 1, *, path: str = "rental_order", source: str = "this_order", customer: bool = True,
        status: str = "confirmed", period: dict | None = None, copies: list[str] | None = None) -> dict:
    return {"invoiceKey": f"inv-{key}", "pathType": path, "sourceMatch": source, "customerMatch": customer,
            "status": status, "period": dict(period or JAN),
            "obligationCopies": ["obl-1"] if copies is None else copies,
            "total": None, "evidenceKeys": [f"ev-{4 + key}"]}


def run(msg: dict) -> list[dict]:
    check_order_shape(msg, "order_performance_input")
    check_order_input_semantics(msg)
    result = evaluate_order(msg)
    check_order_shape(result, "order_performance_evaluation")
    check_order_evaluation_semantics(result, msg)
    return result["segments"]


def one(msg: dict) -> dict:
    segments = run(msg)
    assert len(segments) == 1
    return segments[0]


# ── EL-T28: S09 alternate coverage and its negatives ────────────────────────

def test_s09_alternate_coverage_is_covered_alternate_with_timesheet_and_invoice_evidence():
    s = one(base([inv()]))
    assert (s["state"], s["reasonCodes"], s["nextCheck"]) == ("covered_alternate", [], "none")
    assert s["evidenceKeys"] == ["ev-2", "ev-4", "ev-5"]   # line, T1, I1 (matches example 04)


def test_s09_result_carries_the_fallback_limitation():
    result = evaluate_order(base([inv()]))
    assert "alternate_coverage_fallback" in result["limitations"]
    assert "billing_schedule_unconfirmed" in result["limitations"]


def test_s09_n1_invoice_of_another_order_is_never_coverage():
    s = one(base([inv(source="none")]))           # same customer, holds a copy of the line, other order
    assert s["state"] == "reconciliation_required"
    assert s["reasonCodes"] == ["partial_match"]


def test_s09_n2_other_customer_is_not_coverage():
    s = one(base([inv(customer=False)]))
    assert (s["state"], s["reasonCodes"]) == ("reconciliation_required", ["partial_match"])


def test_s09_n3_february_period_does_not_cover_january():
    s = one(base([inv(period=FEB)]))
    assert (s["state"], s["reasonCodes"]) == ("reconciliation_required", ["partial_match"])


def test_s09_n4_direct_invoice_is_only_an_unlinked_candidate():
    s = one(base([inv(path="other", source="none")]))
    assert (s["state"], s["reasonCodes"], s["nextCheck"]) == ("reconciliation_required", ["partial_match"], "check_billing_record")
    assert "ev-5" in s["evidenceKeys"]


def test_s09_n5_two_confirmed_order_invoices_overlap():
    s = one(base([inv(1), inv(2)]))
    assert (s["state"], s["reasonCodes"], s["nextCheck"]) == (
        "reconciliation_required", ["overlapping_coverage"], "review_overlapping_invoices")
    assert {"ev-5", "ev-6"} <= set(s["evidenceKeys"])


def test_s09_n6_edited_line_is_not_demonstrated():
    s = one(base([inv(copies=[])]))
    assert (s["state"], s["reasonCodes"], s["nextCheck"]) == (
        "reconciliation_required", ["obligation_not_demonstrated"], "verify_alternate_coverage")


def test_s09_n7_two_units_only_the_copied_line_is_covered():
    msg = base([inv(copies=["obl-1"])])
    msg["obligations"].append({"obligationKey": "obl-2", "unitKey": "unit-2", "quantity": "1", "unitRate": None,
                               "segments": [dict(JAN)], "evidenceKeys": ["ev-1", "ev-8"]})
    msg["deployments"].append({"deploymentKey": "dep-2", "unitKey": "unit-2", "orderLinked": True,
                               "startDate": "2027-01-01", "endDateExclusive": "2027-02-01", "evidenceKeys": ["ev-7"]})
    u1, u2 = run(msg)
    assert u1["state"] == "covered_alternate"
    assert (u2["state"], u2["reasonCodes"]) == ("reconciliation_required", ["obligation_not_demonstrated"])


def test_s09_n8_two_identical_copies_are_ambiguous():
    # .NET sends no copy when the line is copied twice (section 3a), so this is the N6 shape.
    s = one(base([inv(copies=[])]))
    assert s["reasonCodes"] == ["obligation_not_demonstrated"]


# ── EL-T29: S10 draft and verified gap ───────────────────────────────────────

def test_s10a_draft_only_is_pending_draft():
    s = one(base([inv(status="draft")]))
    assert (s["state"], s["nextCheck"]) == ("pending_draft", "confirm_draft_invoice")


def test_s10a_draft_without_a_line_copy_is_not_demonstrated():
    s = one(base([inv(status="draft", copies=[])]))
    assert (s["state"], s["reasonCodes"]) == ("reconciliation_required", ["obligation_not_demonstrated"])


def test_s10b_no_invoice_with_complete_facts_is_a_verified_gap_with_amount_withheld():
    result = evaluate_order(base())
    s = result["segments"][0]
    assert (s["state"], s["nextCheck"]) == ("verified_gap", "check_billing_record")
    assert s["evidenceKeys"] == ["ev-2", "ev-3", "ev-4"]
    assert result["quantification"] == {"withheld": True, "reason": "basis_not_approved", "gaps": []}


def test_s10b_n1_unlinked_deployment_is_not_a_gap():
    msg = base()
    msg["deployments"][0]["orderLinked"] = False
    s = one(msg)
    assert (s["state"], s["reasonCodes"], s["nextCheck"]) == (
        "reconciliation_required", ["deployment_link_missing"], "link_deployment_to_order")


def test_s10b_n2_submitted_timesheet_is_not_a_gap():
    msg = base()
    msg["work"][0]["status"] = "submitted"
    s = one(msg)
    assert (s["state"], s["reasonCodes"], s["nextCheck"]) == (
        "reconciliation_required", ["work_not_approved"], "approve_timesheet")


def test_deployment_ending_before_the_segment_ends_is_not_a_gap():
    msg = base()
    msg["deployments"][0]["endDateExclusive"] = "2027-01-20"
    assert one(msg)["reasonCodes"] == ["deployment_link_missing"]


def test_open_ended_linked_deployment_counts_for_the_whole_segment():
    msg = base()
    msg["deployments"][0]["endDateExclusive"] = None
    assert one(msg)["state"] == "verified_gap"


def test_incomplete_read_is_never_a_gap():
    msg = base()
    msg["completeness"]["invoices"] = "failed"
    s = one(msg)
    assert (s["state"], s["reasonCodes"]) == ("reconciliation_required", ["source_read_incomplete"])


# ── Direct billing, period open, not assessable ─────────────────────────────

def test_direct_timesheet_invoice_is_covered_confirmed():
    s = one(base([inv(path="timesheet", source="work:work-1", copies=[])]))
    assert (s["state"], s["nextCheck"]) == ("covered_confirmed", "none")


def test_direct_and_order_invoice_for_the_same_segment_overlap():
    s = one(base([inv(1, path="timesheet", source="work:work-1", copies=[]), inv(2)]))
    assert s["reasonCodes"] == ["overlapping_coverage"]


def test_timesheet_invoice_of_unapproved_work_is_not_coverage():
    msg = base([inv(path="timesheet", source="work:work-1", copies=[])])
    msg["work"][0]["status"] = "submitted"
    s = one(msg)
    assert s["state"] == "reconciliation_required"
    assert s["reasonCodes"] == ["work_not_approved", "partial_match"]


def test_cancelled_invoices_never_count():
    assert one(base([inv(status="cancelled")]))["state"] == "verified_gap"


def test_period_open_when_the_segment_has_not_ended():
    msg = base()
    msg["window"] = dict(FEB)
    msg["obligations"][0]["segments"] = [dict(FEB)]
    s = one(msg)
    assert (s["state"], s["reasonCodes"], s["nextCheck"]) == ("period_open", ["period_not_ended"], "await_period_end")


@pytest.mark.parametrize("basis", ["trip", "fixed", "hourly", "custom"])
def test_unsupported_rate_basis_is_not_assessable(basis):
    msg = base([inv()])
    msg["order"]["rateBasis"] = basis
    result = evaluate_order(msg)
    assert result["segments"][0]["reasonCodes"] == ["rate_basis_unsupported"]
    assert "rate_basis_unsupported" in result["limitations"]


@pytest.mark.parametrize("status", ["not_started", "cancelled"])
def test_order_not_billable_is_not_assessable(status):
    msg = base([inv()])
    msg["order"]["statusClass"] = status
    assert one(msg)["reasonCodes"] == ["order_not_billable"]


def test_closed_order_is_still_assessed():
    msg = base([inv()])
    msg["order"]["statusClass"] = "closed"
    assert one(msg)["state"] == "covered_alternate"


def test_line_without_unit_is_not_assessable():
    msg = base()
    msg["obligations"][0]["unitKey"] = None
    s = one(msg)
    assert (s["state"], s["reasonCodes"], s["nextCheck"]) == ("not_assessable", ["unit_not_selected"], "select_unit_on_order")


def test_same_input_gives_the_same_evaluation():
    msg = base([inv(), inv(2, path="other", source="none")])
    assert evaluate_order(copy.deepcopy(msg)) == evaluate_order(copy.deepcopy(msg))


def test_example_input_gives_the_example_evaluation():
    import json
    from pathlib import Path
    root = Path(__file__).resolve().parents[2] / "contracts" / "order-performance-v1" / "examples"
    msg = json.loads((root / "03_order_performance_input.json").read_text(encoding="utf-8"))
    expected = json.loads((root / "04_order_performance_evaluation.json").read_text(encoding="utf-8"))
    assert evaluate_order(msg) == expected


# ── evaluation checks (also used on our own output in the service) ──────────

def test_evaluation_with_wrong_segments_is_rejected():
    msg = base([inv()])
    result = evaluate_order(msg)
    result["segments"][0]["period"]["startDate"] = "2027-01-02"
    with pytest.raises(ContractError):
        check_order_evaluation_semantics(result, msg)


def test_covered_alternate_without_a_copy_is_rejected():
    msg = base([inv()])
    result = evaluate_order(msg)
    msg["invoices"][0]["obligationCopies"] = []
    with pytest.raises(ContractError, match="line copy"):
        check_order_evaluation_semantics(result, msg)


def test_amounts_are_rejected_without_a_policy():
    msg = base()
    result = evaluate_order(msg)
    result["quantification"] = {"withheld": False, "reason": None,
                                "gaps": [{"obligationKey": "obl-1", "period": dict(JAN), "amount": {"amount": "1.00", "currency": "AED", "taxBasis": "exclusive"}}]}
    with pytest.raises(ContractError, match="amounts"):
        check_order_evaluation_semantics(result, msg)


def test_obligation_copies_on_a_timesheet_invoice_are_rejected():
    msg = base([inv(path="timesheet", source="work:work-1", copies=["obl-1"])])
    with pytest.raises(ContractError, match="timesheet"):
        check_order_input_semantics(msg)
