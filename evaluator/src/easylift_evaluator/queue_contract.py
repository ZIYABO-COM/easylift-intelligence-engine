"""P06 portfolio-queue v1 contract checks (EL-C04): JSON Schema shape + semantic (cross-record) rules.

Separate from the quotation (contract.py), order-performance (order_contract.py) and order-extension
(extension_contract.py) contracts, which are unchanged. EL-W06-02 delivers only the contract and the fixed
reviewer-function table; the queue rules EL-QUEUE-1.0 are implemented in EL-W06-03.
"""

from __future__ import annotations

import json
from datetime import date
from importlib import resources
from typing import Any

from jsonschema import Draft202012Validator, FormatChecker

from .contract import ContractError

QUEUE_SCHEMA_VERSION = "1.0"
QUEUE_RULE_VERSION = "EL-QUEUE-1.0"
QUEUE_KINDS = ("portfolio_queue_request", "portfolio_queue_result",
               "portfolio_queue_input", "portfolio_queue_evaluation", "problem")
TOTAL_BOUND = 40
PAGE_SIZE_MAX = 20

ANCHOR_ORDER = {"quotation": 0, "rental_order": 1}
FUNCTION_ORDER = {"sales": 0, "operations": 1, "procurement": 2, "finance": 3, "commercial_review": 4}

# Contract section 5 - reviewer-function table. The reviewer function depends only on the next check.
NEXT_CHECK_FUNCTION = {
    "confirm_requirements": "sales",
    "review_alternatives": "sales",
    "confirm_supplier": "procurement",
    "confirm_return": "operations",
    "verify_operations": "operations",
    "verify_commercial_terms": "commercial_review",
    "select_unit_on_order": "operations",
    "link_deployment_to_order": "operations",
    "approve_timesheet": "operations",
    "confirm_draft_invoice": "finance",
    "review_overlapping_invoices": "finance",
    "verify_alternate_coverage": "finance",
    "check_billing_record": "finance",
}
# Quotation reason -> next check, for reasons of the decision plan that are findings (contract section 4.2).
QUOTE_REASON_NEXT_CHECK = {
    "dates_unverified": "confirm_requirements",
    "requirement_unresolved": "confirm_requirements",
    "return_unconfirmed": "confirm_return",
    "supplier_unconfirmed": "confirm_supplier",
    "equipment_fit_unconfirmed": "verify_operations",
    "maintenance_unconfirmed": "verify_operations",
    "driver_readiness_unconfirmed": "verify_operations",
    "site_clearance_unconfirmed": "verify_operations",
    "equipment_conflict": "review_alternatives",
    "incomplete_coverage": "review_alternatives",
}
QUOTE_SUMMARY_CODES = {"no_feasible_plan", "plan_conditions_unconfirmed"}
QUOTE_DEGRADED = {"data_stale", "source_unavailable"}
ORDER_FINDING_STATES = {"not_assessable", "reconciliation_required", "covered_alternate", "pending_draft",
                        "verified_gap"}
ORDER_NOT_ACTIONABLE_CHECKS = {"none", "await_period_end"}
QUOTE_STATUSES = {"Draft", "Sent", "PendingSalesReview", "SalesApproved", "Approved"}   # Revised = superseded
ORDER_STATUSES = {"Active", "ReturnDue", "Returned", "FinalBilling"}
LINK_PREFIX = {"quotation": "/quotations/", "rental_order": "/rental-orders/"}


def load_queue_schema() -> dict[str, Any]:
    text = resources.files("easylift_evaluator").joinpath(
        "schema/portfolio-queue-v1.schema.json").read_text(encoding="utf-8")
    return json.loads(text)


_SCHEMA = load_queue_schema()
_VALIDATORS = {
    k: Draft202012Validator({"$schema": _SCHEMA["$schema"], "$defs": _SCHEMA["$defs"], "$ref": f"#/$defs/{k}"},
                            format_checker=FormatChecker())
    for k in QUEUE_KINDS
}


def check_queue_shape(message: Any, kind: str) -> None:
    """Raise ContractError if `message` does not match the portfolio-queue definition `kind`."""
    if not isinstance(message, dict):
        raise ContractError([f"{kind}: message must be a JSON object"])
    errors = sorted(_VALIDATORS[kind].iter_errors(message), key=lambda e: list(e.absolute_path))
    if errors:
        raise ContractError([f"{kind} {'/'.join(map(str, e.absolute_path)) or '<root>'}: {e.message}" for e in errors])


def _d(value: str | None) -> date | None:
    return None if value is None else date.fromisoformat(value)


def group_sort_key(decision_date: str | None, anchor_type: str, rank: int) -> tuple:
    """Contract section 4.5: decision date (missing last), then quotation before rental order, then tie-break rank."""
    return (decision_date is None, decision_date or "", ANCHOR_ORDER[anchor_type], rank)


def finding_sort_key(f: dict) -> tuple:
    return (FUNCTION_ORDER[f["reviewerFunction"]], f["code"], f["nextCheck"])


def _active_types(msg: dict) -> list[str]:
    wanted = msg["filters"]["anchorTypes"] or list(ANCHOR_ORDER)
    return [t for t in ANCHOR_ORDER if msg["sources"][t]["scope"] == "in_scope" and t in wanted]


def check_queue_input_semantics(msg: dict) -> None:
    """Cross-record rules of portfolio_queue_input that the schema cannot express."""
    errors: list[str] = []
    keys = [c["anchorKey"] for c in msg["candidates"]]
    if len(keys) != len(set(keys)):
        errors.append("candidates: duplicate anchorKey")

    active = _active_types(msg)
    for t in ANCHOR_ORDER:
        src = msg["sources"][t]
        mine = [c for c in msg["candidates"] if c["anchorType"] == t]
        where = f"sources.{t}"
        if t not in active:
            if src["candidatesFound"] or src["candidatesSent"] or mine:
                errors.append(f"{where}: a source not in scope or filtered out has no candidates")
            continue
        expected_bound = TOTAL_BOUND // len(active)
        if src["bound"] != expected_bound:
            errors.append(f"{where}: bound must be {expected_bound} with {len(active)} active source(s)")
        if src["candidatesSent"] != min(src["candidatesFound"], src["bound"]):
            errors.append(f"{where}: candidatesSent must be min(candidatesFound, bound)")
        if len(mine) != src["candidatesSent"]:
            errors.append(f"{where}: {len(mine)} candidates sent but candidatesSent = {src['candidatesSent']}")
        ranks = sorted(c["tieBreakRank"] for c in mine)
        if ranks != list(range(1, len(mine) + 1)):
            errors.append(f"{where}: tieBreakRank must be 1..n without gaps or repeats")

    for c in msg["candidates"]:
        where = f"candidate {c['anchorKey']}"
        block, other = ("quotation", "order") if c["anchorType"] == "quotation" else ("order", "quotation")
        if c["assessment"] == "assessed":
            if c["notAssessedReason"] is not None:
                errors.append(f"{where}: an assessed candidate has no notAssessedReason")
            if c[block] is None or c[other] is not None:
                errors.append(f"{where}: an assessed {c['anchorType']} carries exactly the '{block}' block")
        else:
            if c["notAssessedReason"] is None:
                errors.append(f"{where}: a candidate that was not assessed needs notAssessedReason")
            if c["quotation"] is not None or c["order"] is not None:
                errors.append(f"{where}: a candidate that was not assessed carries no result block")
        if c["anchorType"] == "rental_order" and c["fallbackDecisionDate"] is not None:
            errors.append(f"{where}: fallbackDecisionDate (Valid Until) applies to quotations only")
        q = c["quotation"]
        if q is not None:
            if set(q["limitationCodes"]) & QUOTE_DEGRADED:
                errors.append(f"{where}: a quotation result with stale or unavailable data is sent as "
                              f"not_assessed (source_degraded), never as assessed")
            refs = [p["planRef"] for p in q["plans"]]
            if len(refs) != len(set(refs)):
                errors.append(f"{where}: duplicate planRef")
            na = q["nextAction"]
            if na is not None and na["planRef"] is not None and na["planRef"] not in refs:
                errors.append(f"{where}: nextAction refers to unknown plan {na['planRef']}")
            if na is not None and na["code"] == "review_supported_plan":
                plan = next((p for p in q["plans"] if p["planRef"] == na["planRef"]), None)
                if plan is None or plan["state"] != "feasible":
                    errors.append(f"{where}: review_supported_plan must name a feasible plan")
        o = c["order"]
        if o is not None:
            for s in o["segments"]:
                if _d(s["startDate"]) >= _d(s["endDateExclusive"]):
                    errors.append(f"{where}: segment start must be before its end")
    if errors:
        raise ContractError(errors)


def expected_completeness(msg: dict) -> dict:
    """Contract section 4.6 - completeness is fully determined by the input."""
    assessed = sum(1 for c in msg["candidates"] if c["assessment"] == "assessed")
    not_assessed = len(msg["candidates"]) - assessed
    not_in_scope = [t for t in ANCHOR_ORDER if msg["sources"][t]["scope"] == "not_in_scope"]
    bound = any(msg["sources"][t]["candidatesFound"] > msg["sources"][t]["candidatesSent"] for t in ANCHOR_ORDER)
    if len(not_in_scope) == len(ANCHOR_ORDER):
        state = "no_sources_in_scope"
    elif bound or not_assessed:
        state = "partial"
    else:
        state = "complete"
    return {"state": state, "candidatesAssessed": assessed, "notAssessed": not_assessed,
            "boundReached": bound, "sourcesNotInScope": not_in_scope}


def expected_limitations(completeness: dict, quotation_undated: bool) -> list[str]:
    lim = ["rules_unconfirmed"]
    if completeness["sourcesNotInScope"]:
        lim.append("source_not_in_scope")
    if completeness["boundReached"]:
        lim.append("bound_reached")
    if completeness["notAssessed"]:
        lim.append("candidates_not_assessed")
    if quotation_undated:
        lim.append("quotation_dates_not_stored")
    return lim


def _check_finding_table(where: str, f: dict, errors: list[str]) -> None:
    if NEXT_CHECK_FUNCTION.get(f["nextCheck"]) != f["reviewerFunction"]:
        errors.append(f"{where}: reviewer function for {f['nextCheck']} must be "
                      f"{NEXT_CHECK_FUNCTION.get(f['nextCheck'])}")
    if f["source"] == "quotation_assessment":
        if f["code"] in QUOTE_REASON_NEXT_CHECK:
            if QUOTE_REASON_NEXT_CHECK[f["code"]] != f["nextCheck"]:
                errors.append(f"{where}: {f['code']} has next check {QUOTE_REASON_NEXT_CHECK[f['code']]}")
        elif f["code"] == "no_feasible_plan":
            if f["nextCheck"] != "review_alternatives":
                errors.append(f"{where}: no_feasible_plan has next check review_alternatives")
        elif f["code"] != "plan_conditions_unconfirmed":
            errors.append(f"{where}: {f['code']} is not a quotation finding")
    else:
        if f["code"] not in ORDER_FINDING_STATES:
            errors.append(f"{where}: {f['code']} is not an order finding")


def _check_findings(where: str, findings: list[dict], anchor_type: str, errors: list[str]) -> None:
    want_source = "quotation_assessment" if anchor_type == "quotation" else "order_performance"
    seen: set[tuple] = set()
    for i, f in enumerate(findings):
        fw = f"{where} finding {i + 1}"
        if f["source"] != want_source:
            errors.append(f"{fw}: source must be {want_source} for a {anchor_type}")
        _check_finding_table(fw, f, errors)
        key = (f["code"], f["nextCheck"]) if anchor_type == "rental_order" else (f["code"],)
        if key in seen:
            errors.append(f"{fw}: duplicate finding {key}")
        seen.add(key)
    if [finding_sort_key(f) for f in findings] != sorted(finding_sort_key(f) for f in findings):
        errors.append(f"{where}: findings must be ordered by reviewer function, then code")


def _count(groups: list[dict]) -> dict:
    by = {k: 0 for k in FUNCTION_ORDER}
    for g in groups:
        for f in g["findings"]:
            by[f["reviewerFunction"]] += 1
    return {"basis": "assessed_candidate_set", "groups": len(groups), "findings": sum(by.values()),
            "byReviewerFunction": by}


def _check_quotation_findings(where: str, q: dict, findings: list[dict], errors: list[str]) -> None:
    """Contract section 4.2: a quotation finding must come from the decision plan (the plan named by the next action),
    or - only when no plan is named - from any plan; summary findings only in their documented case."""
    na = q["nextAction"]
    if na is None:
        return                                     # already rejected as not actionable
    plans = {p["planRef"]: p for p in q["plans"]}
    if na["planRef"] is not None:
        allowed = set(plans[na["planRef"]]["reasonCodes"]) if na["planRef"] in plans else set()
        summary = "plan_conditions_unconfirmed"
        where_from = f"the decision plan {na['planRef']}"
    else:
        allowed = {r for p in q["plans"] for r in p["reasonCodes"]}
        summary = "no_feasible_plan"
        where_from = "any plan (no plan named by the next action)"
    mapped = allowed & set(QUOTE_REASON_NEXT_CHECK)
    for f in findings:
        if f["code"] in QUOTE_SUMMARY_CODES:
            if f["code"] != summary or mapped:
                errors.append(f"{where}: summary finding {f['code']} is not allowed for this result")
            elif f["code"] == "plan_conditions_unconfirmed" and f["nextCheck"] != na["code"]:
                errors.append(f"{where}: plan_conditions_unconfirmed takes the result's own next action")
        elif f["code"] not in allowed:
            errors.append(f"{where}: finding {f['code']} is not a reason of {where_from}")


def check_queue_evaluation_semantics(ev: dict, msg: dict) -> None:
    """Rules an evaluation must meet against the input it answers. The full EL-QUEUE-1.0 derivation (which signals
    are findings) is implemented and tested in EL-W06-03; this check rejects anything the input cannot support."""
    errors: list[str] = []
    if ev["correlationId"] != msg["correlationId"]:
        errors.append("correlationId differs from the input")
    cands = {c["anchorKey"]: c for c in msg["candidates"]}
    functions = set(msg["filters"]["reviewerFunctions"])
    seen: set[str] = set()
    keys = []
    for g in ev["groups"]:
        where = f"group {g['anchorKey']}"
        c = cands.get(g["anchorKey"])
        if c is None:
            errors.append(f"{where}: unknown anchorKey")
            continue
        if g["anchorKey"] in seen:
            errors.append(f"{where}: anchor grouped twice")
        seen.add(g["anchorKey"])
        if c["assessment"] != "assessed":
            errors.append(f"{where}: a candidate that was not assessed cannot have findings")
            continue
        _check_findings(where, g["findings"], c["anchorType"], errors)
        if functions and any(f["reviewerFunction"] not in functions for f in g["findings"]):
            errors.append(f"{where}: finding outside the reviewer-function filter")
        if c["anchorType"] == "quotation":
            q = c["quotation"]
            if q["serviceWindowStart"] is not None:
                want = (q["serviceWindowStart"], "service_window_start")
            elif c["fallbackDecisionDate"] is not None:
                want = (c["fallbackDecisionDate"], "valid_until")
            else:
                want = (None, "none")
            if q["nextAction"] is None or q["nextAction"]["code"] == "review_supported_plan":
                errors.append(f"{where}: a quotation with no next action or a supported plan is not actionable")
            if set(q["limitationCodes"]) & QUOTE_DEGRADED:
                errors.append(f"{where}: a degraded quotation result is not assessed, never a finding")
            _check_quotation_findings(where, q, g["findings"], errors)
        else:
            actionable = [s for s in c["order"]["segments"] if s["nextCheck"] not in ORDER_NOT_ACTIONABLE_CHECKS]
            if not actionable:
                errors.append(f"{where}: order has no actionable segment")
                continue
            want = (min(s["startDate"] for s in actionable), "earliest_actionable_period")
            pairs = {(s["state"], s["nextCheck"]) for s in actionable}
            for f in g["findings"]:
                if (f["code"], f["nextCheck"]) not in pairs:
                    errors.append(f"{where}: finding {f['code']}/{f['nextCheck']} has no actionable segment")
        if (g["decisionDate"], g["decisionDateBasis"]) != want:
            errors.append(f"{where}: decision date must be {want[0]} ({want[1]})")
        keys.append(group_sort_key(g["decisionDate"], c["anchorType"], c["tieBreakRank"]))
    if keys != sorted(keys):
        errors.append("groups must be ordered by decision date, anchor type, tie-break rank")
    if ev["counts"] != _count(ev["groups"]):
        errors.append(f"counts must be {_count(ev['groups'])}")
    comp = expected_completeness(msg)
    if ev["completeness"] != comp:
        errors.append(f"completeness must be {comp}")
    undated = any(c["assessment"] == "assessed" and c["anchorType"] == "quotation"
                  and c["quotation"]["serviceWindowStart"] is None for c in msg["candidates"])
    lim = expected_limitations(comp, undated)
    if ev["limitations"] != lim:
        errors.append(f"limitations must be {lim}")
    if errors:
        raise ContractError(errors)


def check_queue_result_semantics(res: dict) -> None:
    """Rules a public result page must meet on its own (no input available at the browser boundary)."""
    errors: list[str] = []
    groups = res["groups"]
    if res["page"]["returned"] != len(groups):
        errors.append("page.returned must equal the number of groups")
    if len(groups) > res["page"]["pageSize"]:
        errors.append("more groups than pageSize")
    if groups:
        first = groups[0]["position"]
        if [g["position"] for g in groups] != list(range(first, first + len(groups))):
            errors.append("positions must be consecutive")
        if first + len(groups) - 1 > res["counts"]["groups"]:
            errors.append("positions exceed counts.groups")
    if res["page"]["nextPageToken"] is not None and (not groups or groups[-1]["position"] >= res["counts"]["groups"]):
        errors.append("nextPageToken only when more groups follow")
    if res["page"]["nextPageToken"] is None and groups and groups[-1]["position"] < res["counts"]["groups"]:
        errors.append("nextPageToken is missing although more groups follow")
    by = res["counts"]["byReviewerFunction"]
    if sum(by.values()) != res["counts"]["findings"]:
        errors.append("byReviewerFunction must add up to counts.findings")
    links: set[str] = set()
    keys = []
    types = set(res["filters"]["anchorTypes"])
    functions = set(res["filters"]["reviewerFunctions"])
    for g in groups:
        a = g["anchor"]
        where = f"group at position {g['position']}"
        if not a["link"].startswith(LINK_PREFIX[a["type"]]):
            errors.append(f"{where}: link does not match the anchor type")
        if a["link"] in links:
            errors.append(f"{where}: anchor listed twice")
        links.add(a["link"])
        if a["type"] == "quotation":
            if a["revision"] is None or a["status"] not in QUOTE_STATUSES:
                errors.append(f"{where}: a quotation needs its revision and an open quotation status")
            if g["decisionDateBasis"] == "earliest_actionable_period":
                errors.append(f"{where}: earliest_actionable_period applies to rental orders only")
        else:
            if a["revision"] is not None or a["status"] not in ORDER_STATUSES:
                errors.append(f"{where}: a rental order has no revision and a billable order status")
            if g["decisionDateBasis"] != "earliest_actionable_period":
                errors.append(f"{where}: a rental order's decision date is its earliest actionable period")
        if (g["decisionDate"] is None) != (g["decisionDateBasis"] == "none"):
            errors.append(f"{where}: decisionDate is null exactly when decisionDateBasis is none")
        if types and a["type"] not in types:
            errors.append(f"{where}: anchor type outside the filter")
        if functions and any(f["reviewerFunction"] not in functions for f in g["findings"]):
            errors.append(f"{where}: finding outside the reviewer-function filter")
        _check_findings(where, g["findings"], a["type"], errors)
        keys.append((g["decisionDate"] is None, g["decisionDate"] or "", ANCHOR_ORDER[a["type"]]))
    if keys != sorted(keys):
        errors.append("groups must be ordered by decision date, then quotation before rental order")
    comp = res["completeness"]
    if comp["state"] == "no_sources_in_scope":
        if len(comp["sourcesNotInScope"]) != len(ANCHOR_ORDER) or groups or res["counts"]["groups"]:
            errors.append("no_sources_in_scope means both sources are out of scope and nothing is listed")
    elif comp["state"] == "partial" and not (comp["boundReached"] or comp["notAssessed"]):
        errors.append("partial needs a reached bound or a candidate that was not assessed")
    elif comp["state"] == "complete" and (comp["boundReached"] or comp["notAssessed"]):
        errors.append("complete is impossible with a reached bound or a candidate that was not assessed")
    lim = res["limitations"]
    if "rules_unconfirmed" not in lim:
        errors.append("limitation rules_unconfirmed is always present")
    for code, cond in (("source_not_in_scope", bool(comp["sourcesNotInScope"])),
                       ("bound_reached", comp["boundReached"]),
                       ("candidates_not_assessed", comp["notAssessed"] > 0)):
        if (code in lim) != cond:
            errors.append(f"limitation {code} must match completeness")
    if errors:
        raise ContractError(errors)
