"""P04 order-performance v1 contract checks (EL-C02): JSON Schema shape + semantic (cross-record) rules.

Separate from the quotation contract (contract.py), which is unchanged.
"""

from __future__ import annotations

import json
from datetime import date
from importlib import resources
from typing import Any

from jsonschema import Draft202012Validator, FormatChecker

from .contract import ContractError

ORDER_SCHEMA_VERSION = "1.0"
ORDER_RULE_VERSION = "EL-ORDER-1.0"
ORDER_KINDS = ("order_performance_request", "order_performance_result",
               "order_performance_input", "order_performance_evaluation", "problem")


def load_order_schema() -> dict[str, Any]:
    text = resources.files("easylift_evaluator").joinpath(
        "schema/order-performance-v1.schema.json").read_text(encoding="utf-8")
    return json.loads(text)


_SCHEMA = load_order_schema()
_VALIDATORS = {
    k: Draft202012Validator({"$schema": _SCHEMA["$schema"], "$defs": _SCHEMA["$defs"], "$ref": f"#/$defs/{k}"},
                            format_checker=FormatChecker())
    for k in ORDER_KINDS
}


def check_order_shape(message: Any, kind: str) -> None:
    """Raise ContractError if `message` does not match the order-performance definition `kind`."""
    if not isinstance(message, dict):
        raise ContractError([f"{kind}: message must be a JSON object"])
    errors = sorted(_VALIDATORS[kind].iter_errors(message), key=lambda e: list(e.absolute_path))
    if errors:
        raise ContractError([f"{kind} {'/'.join(map(str, e.absolute_path)) or '<root>'}: {e.message}" for e in errors])


def _d(value: str) -> date:
    return date.fromisoformat(value)


def _window_ok(errors: list[str], where: str, w: dict | None) -> tuple[date, date] | None:
    if w is None:
        return None
    s, e = _d(w["startDate"]), _d(w["endDateExclusive"])
    if s >= e:
        errors.append(f"{where}: startDate must be before endDateExclusive")
        return None
    return s, e


def check_order_input_semantics(msg: dict) -> None:
    """Cross-record rules the schema cannot express. Raises ContractError listing every problem."""
    errors: list[str] = []
    window = _window_ok(errors, "window", msg["window"])
    if window and (window[1] - window[0]).days > 366:
        errors.append("window: longer than 366 days")

    evidence = [e["evidenceKey"] for e in msg["evidence"]]
    if len(evidence) != len(set(evidence)):
        errors.append("evidence: duplicate evidenceKey")
    known_ev = set(evidence)

    def keys(items: list[dict], field: str, where: str) -> set[str]:
        values = [i[field] for i in items]
        if len(values) != len(set(values)):
            errors.append(f"{where}: duplicate {field}")
        return set(values)

    obligations = keys(msg["obligations"], "obligationKey", "obligations")
    deployments = keys(msg["deployments"], "deploymentKey", "deployments")
    work = keys(msg["work"], "workKey", "work")
    invoices = keys(msg["invoices"], "invoiceKey", "invoices")
    keys(msg["costs"], "costKey", "costs")

    def refs(where: str, ev_keys: list[str]) -> None:
        for k in ev_keys:
            if k not in known_ev:
                errors.append(f"{where}: unknown evidence {k}")

    for o in msg["obligations"]:
        refs(f"obligation {o['obligationKey']}", o["evidenceKeys"])
        spans = []
        for i, seg in enumerate(o["segments"]):
            w = _window_ok(errors, f"obligation {o['obligationKey']} segment {i}", seg)
            if w is None:
                continue
            if window and (w[0] < window[0] or w[1] > window[1]):
                errors.append(f"obligation {o['obligationKey']} segment {i}: outside the window")
            spans.append(w)
        spans.sort()
        for a, b in zip(spans, spans[1:]):
            if b[0] < a[1]:
                errors.append(f"obligation {o['obligationKey']}: overlapping segments")
    for d in msg["deployments"]:
        refs(f"deployment {d['deploymentKey']}", d["evidenceKeys"])
        if d["endDateExclusive"] is not None and _d(d["endDateExclusive"]) <= _d(d["startDate"]):
            errors.append(f"deployment {d['deploymentKey']}: end must be after start")
    for w in msg["work"]:
        refs(f"work {w['workKey']}", w["evidenceKeys"])
        if w["deploymentKey"] not in deployments:
            errors.append(f"work {w['workKey']}: unknown deployment {w['deploymentKey']}")
    for inv in msg["invoices"]:
        refs(f"invoice {inv['invoiceKey']}", inv["evidenceKeys"])
        _window_ok(errors, f"invoice {inv['invoiceKey']} period", inv["period"])
        match = inv["sourceMatch"]
        if match.startswith("work:") and match[5:] not in work:
            errors.append(f"invoice {inv['invoiceKey']}: unknown work {match[5:]}")
        if inv["pathType"] == "timesheet" and match == "this_order":
            errors.append(f"invoice {inv['invoiceKey']}: a timesheet invoice cannot match the order directly")
        if inv["pathType"] == "rental_order" and match.startswith("work:"):
            errors.append(f"invoice {inv['invoiceKey']}: a rental-order invoice cannot match a timesheet")
        for ok in inv["obligationCopies"]:
            if ok not in obligations:
                errors.append(f"invoice {inv['invoiceKey']}: unknown obligation {ok}")
        if inv["obligationCopies"] and inv["pathType"] == "timesheet":
            errors.append(f"invoice {inv['invoiceKey']}: obligationCopies never apply to timesheet invoices")
    for c in msg["collections"]:
        if c["invoiceKey"] not in invoices:
            errors.append(f"collections: unknown invoice {c['invoiceKey']}")
    for c in msg["costs"]:
        refs(f"cost {c['costKey']}", c["evidenceKeys"])
    for m in msg["missingCostComponents"]:
        refs(f"missing cost {m['component']}", m["evidenceKeys"])
    if errors:
        raise ContractError(errors)


_COVERED = {"covered_confirmed", "covered_alternate"}


def check_order_evaluation_semantics(result: dict, msg: dict) -> None:
    """The evaluation must answer exactly the input: same correlation ID, one segment per input segment (same
    obligation, same period, same order), known evidence only, and no state the facts cannot support."""
    errors: list[str] = []
    if result["correlationId"] != msg["correlationId"]:
        errors.append("correlationId not echoed")
    if result["ruleVersion"] != msg["ruleVersion"]:
        errors.append("ruleVersion not echoed")
    expected = [(o["obligationKey"], s["startDate"], s["endDateExclusive"]) for o in msg["obligations"] for s in o["segments"]]
    got = [(s["obligationKey"], s["period"]["startDate"], s["period"]["endDateExclusive"]) for s in result["segments"]]
    if got != expected:
        errors.append("segments do not match the input segments")
    known_ev = {e["evidenceKey"] for e in msg["evidence"]}
    confirmed = [i for i in msg["invoices"] if i["status"] == "confirmed"]
    complete = all(msg["completeness"][k] == "complete" for k in ("orders", "deployments", "work", "invoices"))
    for s in result["segments"]:
        where = f"segment {s['obligationKey']} {s['period']['startDate']}"
        for k in s["evidenceKeys"]:
            if k not in known_ev:
                errors.append(f"{where}: unknown evidence {k}")
        if s["state"] in _COVERED and not confirmed:
            errors.append(f"{where}: covered without a confirmed invoice")
        if s["state"] == "covered_alternate" and not any(s["obligationKey"] in i["obligationCopies"] for i in confirmed):
            errors.append(f"{where}: covered_alternate without a line copy")
        if s["state"] == "verified_gap" and not complete:
            errors.append(f"{where}: verified_gap with incomplete reads")
        if s["state"] == "reconciliation_required" and not s["reasonCodes"]:
            errors.append(f"{where}: reconciliation_required without a reason")
    if any(s["state"] == "covered_alternate" for s in result["segments"]) and "alternate_coverage_fallback" not in result["limitations"]:
        errors.append("covered_alternate without the alternate_coverage_fallback limitation")
    if not result["quantification"]["withheld"] or result["quantification"]["gaps"]:
        errors.append("amounts are not allowed without an approved quantification policy")
    if errors:
        raise ContractError(errors)
