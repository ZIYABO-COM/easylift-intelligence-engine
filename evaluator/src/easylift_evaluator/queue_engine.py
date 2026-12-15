"""P06 portfolio-queue rules EL-QUEUE-1.0 (EL-W06-03).

Pure and deterministic: scoped signals in, ordered groups out. No database, clock, network or ERP access. Implements
docs/P06/P06_Portfolio_Queue_Contract_v1.md sections 4.1 - 4.6. The input carries only opaque keys and codes; .NET
selects the candidates (scope first), calls the accepted P01 / P02 / P04 services as the caller, maps the public
results to signals, validates this answer and builds the links.
"""

from __future__ import annotations

from .queue_contract import (FUNCTION_ORDER, NEXT_CHECK_FUNCTION, ORDER_FINDING_STATES, ORDER_NOT_ACTIONABLE_CHECKS,
                             QUEUE_RULE_VERSION, QUEUE_SCHEMA_VERSION, QUOTE_REASON_NEXT_CHECK, expected_completeness,
                             expected_limitations, finding_sort_key, group_sort_key)

_QUOTE_SOURCE = "quotation_assessment"
_ORDER_SOURCE = "order_performance"


def _finding(source: str, code: str, next_check: str) -> dict:
    return {"source": source, "code": code, "nextCheck": next_check, "reviewerFunction": NEXT_CHECK_FUNCTION[next_check]}


def _mapped(reasons: list[str]) -> list[str]:
    return [r for r in reasons if r in QUOTE_REASON_NEXT_CHECK]


def quotation_findings(q: dict) -> list[dict]:
    """Contract section 4.2: the findings of one assessed quotation result (before the reviewer-function filter)."""
    na = q["nextAction"]
    if na is None or na["code"] == "review_supported_plan":
        return []                                                            # rules 1 and 2
    plans = {p["planRef"]: p for p in q["plans"]}
    if na["planRef"] is not None:                                            # rule 3: the decision plan only
        codes = _mapped(plans[na["planRef"]]["reasonCodes"])
        if not codes:                                                        # rule 5
            return [_finding(_QUOTE_SOURCE, "plan_conditions_unconfirmed", na["code"])]
    else:                                                                    # rule 4: every plan
        codes = [r for p in q["plans"] for r in _mapped(p["reasonCodes"])]
        if not codes:
            return [_finding(_QUOTE_SOURCE, "no_feasible_plan", "review_alternatives")]
    unique = list(dict.fromkeys(codes))                                      # rule 6: one finding per code
    return [_finding(_QUOTE_SOURCE, code, QUOTE_REASON_NEXT_CHECK[code]) for code in unique]


def _actionable_segments(o: dict) -> list[dict]:
    return [s for s in o["segments"] if s["nextCheck"] not in ORDER_NOT_ACTIONABLE_CHECKS]


def order_findings(o: dict) -> list[dict]:
    """Contract section 4.3: one finding per (segment state, next check) of the actionable segments."""
    pairs = dict.fromkeys((s["state"], s["nextCheck"]) for s in _actionable_segments(o)
                          if s["state"] in ORDER_FINDING_STATES)
    return [_finding(_ORDER_SOURCE, state, check) for state, check in pairs]


def _decision_date(c: dict) -> tuple[str | None, str]:
    """Contract section 4.5 (no severity score)."""
    if c["anchorType"] == "rental_order":
        return min(s["startDate"] for s in _actionable_segments(c["order"])), "earliest_actionable_period"
    q = c["quotation"]
    if q["serviceWindowStart"] is not None:
        return q["serviceWindowStart"], "service_window_start"
    if c["fallbackDecisionDate"] is not None:
        return c["fallbackDecisionDate"], "valid_until"
    return None, "none"


def evaluate_queue(msg: dict) -> dict:
    functions = set(msg["filters"]["reviewerFunctions"])
    groups: list[tuple[tuple, dict]] = []
    for c in msg["candidates"]:
        if c["assessment"] != "assessed":
            continue                                                         # never a finding, never "nothing to do"
        found = quotation_findings(c["quotation"]) if c["anchorType"] == "quotation" else order_findings(c["order"])
        if functions:
            found = [f for f in found if f["reviewerFunction"] in functions]
        if not found:
            continue                                                         # section 4.1: actionable only
        found.sort(key=finding_sort_key)
        decision_date, basis = _decision_date(c)
        groups.append((group_sort_key(decision_date, c["anchorType"], c["tieBreakRank"]),
                       {"anchorKey": c["anchorKey"], "decisionDate": decision_date, "decisionDateBasis": basis,
                        "findings": found}))
    groups.sort(key=lambda g: g[0])
    ordered = [g for _, g in groups]

    by = {k: 0 for k in FUNCTION_ORDER}
    for g in ordered:
        for f in g["findings"]:
            by[f["reviewerFunction"]] += 1
    completeness = expected_completeness(msg)
    undated = any(c["assessment"] == "assessed" and c["anchorType"] == "quotation"
                  and c["quotation"]["serviceWindowStart"] is None for c in msg["candidates"])
    return {
        "kind": "portfolio_queue_evaluation",
        "schemaVersion": QUEUE_SCHEMA_VERSION,
        "ruleVersion": QUEUE_RULE_VERSION,
        "correlationId": msg["correlationId"],
        "groups": ordered,
        "counts": {"basis": "assessed_candidate_set", "groups": len(ordered), "findings": sum(by.values()),
                   "byReviewerFunction": by},
        "completeness": completeness,
        "limitations": expected_limitations(completeness, undated),
    }
