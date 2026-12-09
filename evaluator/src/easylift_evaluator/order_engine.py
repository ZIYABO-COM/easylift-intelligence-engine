"""P04 order-performance rules EL-ORDER-1.0 (EL-W04-03): decides one state per obligation segment.

Pure and deterministic: input = order_performance_input (opaque keys only), output = order_performance_evaluation.
Rules: docs/P04/P04_Order_Performance_Contract_v1.md section 3 (fixed order of evaluation) and section 9 (oracles).
The evaluator never sees GUIDs, names, plates, rates text or URLs, and never computes an amount in v1
(no approved quantification policy, EL-D07).
"""

from __future__ import annotations

from datetime import date
from typing import Any

from .order_contract import ORDER_RULE_VERSION, ORDER_SCHEMA_VERSION

SUPPORTED_BASES = {"daily", "weekly", "monthly"}
SOURCES = ("orders", "deployments", "work", "invoices")

# Next check for a reconciliation reason; the first reason in this order decides (contract section 6).
_NEXT_CHECK = (
    ("source_read_incomplete", "check_billing_record"),
    ("overlapping_coverage", "review_overlapping_invoices"),
    ("obligation_not_demonstrated", "verify_alternate_coverage"),
    ("deployment_link_missing", "link_deployment_to_order"),
    ("work_not_approved", "approve_timesheet"),
    ("partial_match", "check_billing_record"),
)


def _d(value: str) -> date:
    return date.fromisoformat(value)


def _num(key: str) -> int:
    return int(key.rsplit("-", 1)[1])


def _sorted_keys(keys: set[str]) -> list[str]:
    return sorted(keys, key=_num)


def _contains(period: dict | None, start: date, end: date) -> bool:
    return period is not None and _d(period["startDate"]) <= start and _d(period["endDateExclusive"]) >= end


def _overlaps(period: dict | None, start: date, end: date) -> bool:
    return period is not None and _d(period["startDate"]) < end and _d(period["endDateExclusive"]) > start


def _segment(obl: str, start: date, end: date, state: str, reasons: list[str], evidence: set[str], next_check: str) -> dict:
    return {
        "obligationKey": obl,
        "period": {"startDate": start.isoformat(), "endDateExclusive": end.isoformat()},
        "state": state,
        "reasonCodes": reasons,
        "evidenceKeys": _sorted_keys(evidence),
        "nextCheck": next_check,
    }


def _reconcile(reasons: list[str], obl: str, start: date, end: date, evidence: set[str]) -> dict:
    ordered = [code for code, _ in _NEXT_CHECK if code in reasons]
    next_check = dict(_NEXT_CHECK)[ordered[0]]
    return _segment(obl, start, end, "reconciliation_required", ordered, evidence, next_check)


def _assess(msg: dict, ob: dict, seg: dict, line_ev: set[str]) -> dict:
    order = msg["order"]
    today = _d(msg["assessmentDate"])
    start, end = _d(seg["startDate"]), _d(seg["endDateExclusive"])
    obl, unit = ob["obligationKey"], ob["unitKey"]

    # 1 - 4: decided from the order terms alone (same rules as the .NET builder; .NET cross-checks them).
    if unit is None:
        return _segment(obl, start, end, "not_assessable", ["unit_not_selected"], line_ev, "select_unit_on_order")
    if order["rateBasis"] not in SUPPORTED_BASES:
        return _segment(obl, start, end, "not_assessable", ["rate_basis_unsupported"], line_ev, "none")
    if order["statusClass"] in ("not_started", "cancelled"):
        return _segment(obl, start, end, "not_assessable", ["order_not_billable"], line_ev, "none")
    if today < end:
        return _segment(obl, start, end, "period_open", ["period_not_ended"], line_ev, "await_period_end")

    # 5: every source must be complete before anything is concluded.
    if any(msg["completeness"][s] != "complete" for s in SOURCES):
        return _reconcile(["source_read_incomplete"], obl, start, end, line_ev)

    # Facts for this unit and segment.
    deployments = [d for d in msg["deployments"] if d["unitKey"] == unit and _overlaps(
        {"startDate": d["startDate"], "endDateExclusive": d["endDateExclusive"] or "9999-12-31"}, start, end)]
    linked = [d for d in deployments if d["orderLinked"]]
    dep_keys = {d["deploymentKey"] for d in deployments}
    linked_keys = {d["deploymentKey"] for d in linked}
    work = [w for w in msg["work"] if w["deploymentKey"] in dep_keys
            and (w["periodYear"], w["periodMonth"]) == (start.year, start.month)]
    approved_linked_work = {w["workKey"] for w in work if w["status"] == "approved" and w["deploymentKey"] in linked_keys}

    def ev(items: list[dict]) -> set[str]:
        return {k for i in items for k in i["evidenceKeys"]}

    live = [i for i in msg["invoices"] if i["status"] != "cancelled"]
    # Direct path: timesheet invoice of an Approved timesheet of a linked deployment, same customer.
    direct = [i for i in live if i["pathType"] == "timesheet" and i["customerMatch"]
              and i["sourceMatch"].startswith("work:") and i["sourceMatch"][5:] in approved_linked_work]
    # Alternate path (EL-S09): invoice of THIS order, same customer, whose period contains the whole segment.
    alternate = [i for i in live if i["pathType"] == "rental_order" and i["sourceMatch"] == "this_order"
                 and i["customerMatch"] and _contains(i["period"], start, end)]
    with_copy = [i for i in alternate if obl in i["obligationCopies"]]

    # 6: confirmed coverage. An order invoice counts for this obligation only with a valid line copy (section 3a).
    confirmed = [i for i in direct if i["status"] == "confirmed"] + [i for i in with_copy if i["status"] == "confirmed"]
    if len(confirmed) > 1:
        return _reconcile(["overlapping_coverage"], obl, start, end, line_ev | ev(confirmed))
    if len(confirmed) == 1:
        inv = confirmed[0]
        if inv["pathType"] == "timesheet":
            return _segment(obl, start, end, "covered_confirmed", [], line_ev | ev(work) | ev([inv]), "none")
        return _segment(obl, start, end, "covered_alternate", [], line_ev | ev(work) | ev([inv]), "none")
    confirmed_no_copy = [i for i in alternate if i["status"] == "confirmed"]
    if confirmed_no_copy:
        return _reconcile(["obligation_not_demonstrated"], obl, start, end, line_ev | ev(confirmed_no_copy))

    # 7: drafts only (EL-S10 first case).
    drafts = [i for i in direct if i["status"] == "draft"] + [i for i in with_copy if i["status"] == "draft"]
    if drafts:
        return _segment(obl, start, end, "pending_draft", [], line_ev | ev(drafts), "confirm_draft_invoice")
    if any(i["status"] == "draft" for i in alternate):
        return _reconcile(["obligation_not_demonstrated"], obl, start, end,
                          line_ev | ev([i for i in alternate if i["status"] == "draft"]))

    # 8: anything that prevents a verified gap.
    reasons: list[str] = []
    evidence = set(line_ev)
    if not any(_contains({"startDate": d["startDate"], "endDateExclusive": d["endDateExclusive"] or "9999-12-31"},
                         start, end) for d in linked):
        reasons.append("deployment_link_missing")
        evidence |= ev(deployments)
    not_approved = [w for w in work if w["status"] != "approved"]
    if not_approved:
        reasons.append("work_not_approved")
        evidence |= ev(not_approved)
    # Partial candidates: an invoice of this order that does not demonstrably cover this segment (other customer,
    # other period), or a same-customer invoice holding a copy of this line but not linked to this order.
    partial = [i for i in live if i not in alternate and (
        (i["pathType"] == "rental_order" and i["sourceMatch"] == "this_order")
        or (i["pathType"] == "timesheet" and i["sourceMatch"].startswith("work:")
            and i["sourceMatch"][5:] in {w["workKey"] for w in work} and i not in direct)
        or (i["customerMatch"] and obl in i["obligationCopies"] and _overlaps(i["period"], start, end)))]
    if partial:
        reasons.append("partial_match")
        evidence |= ev(partial)
    if reasons:
        return _reconcile(reasons, obl, start, end, evidence)

    # 9: verified gap (EL-S10 second case): linked deployment for the whole segment, all work Approved,
    # complete reads, ended segment, and no confirmed, draft or partial invoice.
    return _segment(obl, start, end, "verified_gap", [], line_ev | ev(linked) | ev(work), "check_billing_record")


def evaluate_order(msg: dict[str, Any]) -> dict[str, Any]:
    """Build the order_performance_evaluation for a contract-valid order_performance_input."""
    kinds = {e["evidenceKey"]: e["kind"] for e in msg["evidence"]}
    segments: list[dict] = []
    for ob in msg["obligations"]:
        line_ev = {k for k in ob["evidenceKeys"] if kinds.get(k) == "order_line"}
        for seg in ob["segments"]:
            segments.append(_assess(msg, ob, seg, line_ev))

    limitations = ["historical_terms_unavailable", "billing_schedule_unconfirmed"]
    if msg["order"]["rateBasis"] not in SUPPORTED_BASES:
        limitations.append("rate_basis_unsupported")
    if any(s["state"] == "covered_alternate" for s in segments):
        limitations.append("alternate_coverage_fallback")
    limitations.append("quantification_withheld")

    return {
        "kind": "order_performance_evaluation",
        "schemaVersion": ORDER_SCHEMA_VERSION,
        "ruleVersion": ORDER_RULE_VERSION,
        "correlationId": msg["correlationId"],
        "segments": segments,
        # v1: no approved quantification policy (EL-D07), so every gap amount is withheld.
        "quantification": {"withheld": True, "reason": "basis_not_approved", "gaps": []},
        "limitations": limitations,
    }
