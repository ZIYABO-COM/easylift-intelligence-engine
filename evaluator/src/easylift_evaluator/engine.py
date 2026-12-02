"""Deterministic coverage engine (rule version EL-QUOTE-1.0).

Pure function: evaluation_input (dict) -> evaluation_result (dict).
No I/O, no clock, no randomness: the same input always gives the same output.

How it works, in short:
1. Cut the service window into time segments at every date where something changes
   (a unit becomes free, a booking starts or ends).
2. In each segment, decide for every claimed unit: verified, conditional, unknown or unavailable.
3. Fill each requirement with verified units first, then conditional ones. One physical unit
   (supplyKey) is used at most once per segment, even across different requirements.
4. Join neighbouring segments that look the same, then pick the plan state, reasons,
   economics and the next action.
"""

from __future__ import annotations

from dataclasses import dataclass, field
from datetime import datetime, timezone
from decimal import Decimal
from typing import Any

from .contract import parse_utc

# Gate code -> reason code shown when that gate is not passed.
GATE_REASON = {
    "equipment_fit": "equipment_fit_unconfirmed",
    "maintenance": "maintenance_unconfirmed",
    "driver": "driver_readiness_unconfirmed",
    "site": "site_clearance_unconfirmed",
    "supplier_commitment": "supplier_unconfirmed",
    "return_readiness": "return_unconfirmed",
}

# Reason code -> next-action code.
REASON_ACTION = {
    "supplier_unconfirmed": "confirm_supplier",
    "return_unconfirmed": "confirm_return",
    "equipment_fit_unconfirmed": "verify_operations",
    "maintenance_unconfirmed": "verify_operations",
    "driver_readiness_unconfirmed": "verify_operations",
    "site_clearance_unconfirmed": "verify_operations",
    "requirement_unresolved": "confirm_requirements",
    "dates_unverified": "confirm_requirements",
}

VERIFIED, CONDITIONAL, UNKNOWN, UNAVAILABLE = "verified", "conditional", "unknown", "unavailable"


def _fmt(dt: datetime) -> str:
    return dt.astimezone(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def _unique(ids: list[str]) -> list[str]:
    out: list[str] = []
    for x in ids:
        if x not in out:
            out.append(x)
    return out


class _Reasons:
    """Ordered reason list; the same code appears once with merged evidence."""

    def __init__(self) -> None:
        self._items: dict[str, list[str]] = {}

    def add(self, code: str, evidence: list[str]) -> None:
        self._items.setdefault(code, [])
        self._items[code] = _unique(self._items[code] + list(evidence))

    def codes(self) -> list[str]:
        return list(self._items)

    def to_list(self) -> list[dict[str, Any]]:
        return [{"code": c, "evidenceIds": e} for c, e in self._items.items()]


@dataclass
class _ClaimView:
    """What one claimed unit looks like inside one time segment."""
    status: str
    evidence: list[str]                      # evidence explaining this status
    reasons: list[tuple[str, list[str]]] = field(default_factory=list)


def _claim_in_segment(claim: dict, plan_type: str, s: datetime, e: datetime) -> _ClaimView:
    # Supply type must belong to the plan (a mixed plan may combine types).
    if plan_type != "mixed" and claim["supplyType"] != plan_type:
        return _ClaimView(UNAVAILABLE, list(claim["evidenceIds"]),
                          [("unsupported_supply_class", list(claim["evidenceIds"]))])

    cw = claim["candidateWindow"]
    if cw is None:  # we do not know when this unit is free
        return _ClaimView(UNKNOWN, list(claim["evidenceIds"]), [("return_unconfirmed", list(claim["evidenceIds"]))])
    if s < parse_utc(cw["startUtc"]) or e > parse_utc(cw["endUtcExclusive"]):
        return _ClaimView(UNAVAILABLE, list(claim["evidenceIds"]), [("incomplete_coverage", list(claim["evidenceIds"]))])

    for b in claim["blockedWindows"]:  # half-open intervals overlap when each starts before the other ends
        if parse_utc(b["interval"]["startUtc"]) < e and s < parse_utc(b["interval"]["endUtcExclusive"]):
            return _ClaimView(UNAVAILABLE, list(b["evidenceIds"]), [("equipment_conflict", list(b["evidenceIds"]))])

    gates = claim["gates"]
    blocked = [g for g in gates if g["state"] == "blocked"]
    if blocked:
        ev = _unique([x for g in blocked for x in g["evidenceIds"]])
        return _ClaimView(UNAVAILABLE, ev, [(GATE_REASON[g["code"]], g["evidenceIds"]) for g in blocked])
    unknown = [g for g in gates if g["state"] == "unknown"]
    pending = [g for g in gates if g["state"] == "pending"]
    if unknown:
        ev = _unique([x for g in unknown + pending for x in g["evidenceIds"]])
        return _ClaimView(UNKNOWN, ev, [(GATE_REASON[g["code"]], g["evidenceIds"]) for g in unknown + pending])
    if pending:
        return _ClaimView(CONDITIONAL, list(claim["evidenceIds"]),
                          [(GATE_REASON[g["code"]], g["evidenceIds"]) for g in pending])
    return _ClaimView(VERIFIED, list(claim["evidenceIds"]))


def _boundaries(window_s: datetime, window_e: datetime, claims: list[dict]) -> list[datetime]:
    points = {window_s, window_e}
    for c in claims:
        windows = [b["interval"] for b in c["blockedWindows"]]
        if c["candidateWindow"] is not None:
            windows.append(c["candidateWindow"])
        for w in windows:
            for key in ("startUtc", "endUtcExclusive"):
                t = parse_utc(w[key])
                if window_s < t < window_e:
                    points.add(t)
    return sorted(points)


def _evaluate_plan(plan: dict, requirements: list[dict], window: dict | None) -> dict[str, Any]:
    reasons = _Reasons()
    base = {"planKey": plan["planKey"], "planType": plan["planType"]}

    if window is None:
        for r in requirements:
            reasons.add("dates_unverified", r["evidenceIds"])
        return {**base, "state": "insufficient_evidence", "coverage": [], "reasons": reasons.to_list()}

    known_reqs = [r for r in requirements if r["requiredUnits"] is not None]
    for r in requirements:
        if r["requiredUnits"] is None:
            reasons.add("requirement_unresolved", r["evidenceIds"])

    ws, we = parse_utc(window["interval"]["startUtc"]), parse_utc(window["interval"]["endUtcExclusive"])
    claims = plan["coverageClaims"]
    points = _boundaries(ws, we, claims)

    # rows[requirementKey] = list of [start, end, verified, conditional, evidence]
    rows: dict[str, list[list[Any]]] = {r["requirementKey"]: [] for r in known_reqs}
    seg_states: list[str] = []

    for s, e in zip(points, points[1:]):
        views = [(c, _claim_in_segment(c, plan["planType"], s, e)) for c in claims]
        remaining = {}  # supplyKey -> capacity still free in this segment
        for c, _ in views:
            remaining.setdefault(c["supplyKey"], c["capacityUnits"])

        for r in known_reqs:
            need = r["requiredUnits"]
            mine = [(c, v) for c, v in views if c["requirementKey"] == r["requirementKey"]]
            verified = conditional = unknown_cap = 0
            evidence: list[str] = []
            seg_reasons: list[tuple[str, list[str]]] = []

            for wanted in (VERIFIED, CONDITIONAL):
                for c, v in mine:
                    if v.status != wanted:
                        continue
                    taken = min(remaining[c["supplyKey"]], need - verified - conditional)
                    if taken <= 0:
                        continue
                    remaining[c["supplyKey"]] -= taken
                    evidence += v.evidence
                    if wanted == VERIFIED:
                        verified += taken
                    else:
                        conditional += taken
                        seg_reasons += v.reasons

            if verified < need:  # only explain units that matter for this requirement
                for c, v in mine:
                    if v.status in (UNAVAILABLE, UNKNOWN):
                        evidence += v.evidence
                        seg_reasons += v.reasons
                    if v.status == UNKNOWN:
                        unknown_cap += min(remaining[c["supplyKey"]], c["capacityUnits"])
                if not mine:
                    seg_reasons.append(("incomplete_coverage", r["evidenceIds"]))

            shortfall = need - verified - conditional
            if shortfall > 0 and not any(code == "incomplete_coverage" for code, _ in seg_reasons) \
                    and not any(v.status in (UNAVAILABLE, UNKNOWN) for _, v in mine):
                seg_reasons.append(("incomplete_coverage", r["evidenceIds"]))
            for code, ev in seg_reasons:
                reasons.add(code, ev)

            if shortfall > 0:
                seg_states.append("insufficient_evidence" if unknown_cap >= shortfall else "infeasible")
            elif conditional > 0:
                seg_states.append("conditional")
            else:
                seg_states.append("feasible")

            row = [s, e, verified, conditional, _unique(evidence)]
            prev = rows[r["requirementKey"]][-1] if rows[r["requirementKey"]] else None
            if prev and prev[1] == s and prev[2:] == row[2:]:
                prev[1] = e  # merge with the identical previous segment
            else:
                rows[r["requirementKey"]].append(row)

    coverage = [
        {
            "requirementKey": r["requirementKey"],
            "interval": {"startUtc": _fmt(s), "endUtcExclusive": _fmt(e)},
            "requiredUnits": r["requiredUnits"],
            "verifiedUnits": v,
            "conditionalUnits": cnd,
            "evidenceIds": ev,
        }
        for r in known_reqs
        for s, e, v, cnd, ev in rows[r["requirementKey"]]
    ]

    if len(known_reqs) < len(requirements):
        seg_states.append("insufficient_evidence")
    if not known_reqs and not requirements:
        seg_states.append("insufficient_evidence")

    for state in ("infeasible", "insufficient_evidence", "conditional"):
        if state in seg_states:
            break
    else:
        state = "feasible"
    return {**base, "state": state, "coverage": coverage, "reasons": reasons.to_list()}


def _economics(msg: dict) -> dict[str, Any]:
    plans = msg["candidatePlans"]
    components = [(p["planKey"], c) for p in plans for c in p["costComponents"]]
    limitations = _Reasons()
    if not components:
        return {"state": "unavailable", "knownCosts": [], "limitations": []}

    for _, c in components:
        if c["state"] == "missing":
            limitations.add("material_cost_missing", c["evidenceIds"])
        elif c["state"] == "assumed":
            limitations.add("commercial_basis_unconfirmed", c["evidenceIds"])

    if msg["policy"]["economicPolicyVersion"] is None or limitations.codes():
        if msg["policy"]["economicPolicyVersion"] is None and not limitations.codes():
            limitations.add("commercial_basis_unconfirmed", [])
        return {"state": "insufficient_evidence", "knownCosts": [], "limitations": limitations.to_list()}

    bases = {(c["amount"]["currency"], c["amount"]["taxBasis"]) for _, c in components}
    if len(bases) != 1:
        limitations.add("commercial_basis_unconfirmed", _unique([x for _, c in components for x in c["evidenceIds"]]))
        return {"state": "insufficient_evidence", "knownCosts": [], "limitations": limitations.to_list()}
    currency, tax = bases.pop()
    known = []
    for p in plans:
        mine = p["costComponents"]
        if not mine:
            continue
        total = sum((Decimal(c["amount"]["amount"]) for c in mine), Decimal("0"))
        known.append({"planKey": p["planKey"],
                      "knownCost": {"amount": format(total, "f"), "currency": currency, "taxBasis": tax},
                      "evidenceIds": _unique([x for c in mine for x in c["evidenceIds"]])})
    return {"state": "comparable", "knownCosts": known, "limitations": []}


def _limitations(msg: dict) -> list[dict[str, Any]]:
    lim = _Reasons()
    if msg["serviceWindow"] is None:
        lim.add("dates_unverified", [x for r in msg["requirements"] for x in r["evidenceIds"]])
    for p in msg["projections"]:
        if p["state"] == "stale":
            lim.add("data_stale", p["evidenceIds"])
        elif p["state"] in ("missing", "unavailable"):
            lim.add("source_unavailable", p["evidenceIds"])
    return lim.to_list()


def _next_action(plans: list[dict]) -> dict[str, Any] | None:
    for p in plans:
        if p["state"] == "feasible":
            return {"code": "review_supported_plan", "planKey": p["planKey"],
                    "evidenceIds": _unique([x for c in p["coverage"] for x in c["evidenceIds"]])}
    for wanted in ("conditional", "insufficient_evidence"):
        for p in plans:
            if p["state"] != wanted:
                continue
            for r in p["reasons"]:
                if r["code"] in REASON_ACTION:
                    return {"code": REASON_ACTION[r["code"]], "planKey": p["planKey"], "evidenceIds": r["evidenceIds"]}
            return {"code": "confirm_requirements", "planKey": p["planKey"],
                    "evidenceIds": _unique([x for r in p["reasons"] for x in r["evidenceIds"]])}
    if plans:
        return {"code": "review_alternatives", "planKey": None,
                "evidenceIds": _unique([x for p in plans for r in p["reasons"] for x in r["evidenceIds"]])}
    return None


def evaluate(msg: dict[str, Any]) -> dict[str, Any]:
    """Evaluate a validated evaluation_input and return an evaluation_result."""
    window = msg["serviceWindow"]
    plans = [_evaluate_plan(p, msg["requirements"], window) for p in msg["candidatePlans"]]
    known_requirements = [r for r in msg["requirements"] if r["requiredUnits"] is not None]
    state = "assessed" if window is not None and known_requirements else "insufficient_evidence"
    return {
        "kind": "evaluation_result",
        "schemaVersion": msg["schemaVersion"],
        "correlationId": msg["correlationId"],
        "assessmentKey": msg["assessmentKey"],
        "ruleVersion": msg["policy"]["ruleVersion"],
        "assessmentState": state,
        "plans": plans,
        "economics": _economics(msg),
        "limitations": _limitations(msg),
        "nextAction": _next_action(plans),
    }