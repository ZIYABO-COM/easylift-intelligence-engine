"""P05 order-extension rules EL-EXT-1.0 (EL-W05-03).

Pure and deterministic: input facts in, evaluation out. No database, clock, network or ERP access. Implements
docs/P05/P05_Order_Extension_Contract_v1.md sections 3.7 - 3.9. Hold classes (section 3.4, including the release-evidence
rule) are decided by .NET from ERP facts; this engine only applies them.
"""

from __future__ import annotations

from datetime import date, timedelta

Window = tuple[date, date]
OpenInterval = tuple[date | None, date | None]

_CONDITIONAL_REASONS = ("provisional_hold_overlaps", "release_not_evidenced", "supplier_cover_unconfirmed")
_NEXT_FOR_REASON = {"provisional_hold_overlaps": "confirm_provisional_hold",
                    "release_not_evidenced": "confirm_unit_return",
                    "supplier_cover_unconfirmed": "confirm_supplier_extension"}
_REASON_FOR_HOLD = {"provisional": "provisional_hold_overlaps", "release_unverified": "release_not_evidenced"}
_CONDITION_FOR_HOLD = {"provisional": "provisional_hold_in_window", "release_unverified": "release_not_evidenced"}
_REPLACEMENT_CONDITIONS = ["fit_unverified", "readiness_unverified", "unit_swap_required"]
MAX_CANDIDATES = 5


def _d(value: str | None) -> date | None:
    return None if value is None else date.fromisoformat(value)


def _window(w: dict) -> Window:
    return date.fromisoformat(w["startDate"]), date.fromisoformat(w["endDateExclusive"])


def _w(start: date, end: date) -> dict:
    return {"startDate": start.isoformat(), "endDateExclusive": end.isoformat()}


def _overlap(interval: OpenInterval, window: Window) -> Window | None:
    start = window[0] if interval[0] is None else max(interval[0], window[0])
    end = window[1] if interval[1] is None else min(interval[1], window[1])
    return (start, end) if start < end else None


def _interval(c: dict) -> OpenInterval:
    return _d(c["interval"]["startDate"]), _d(c["interval"]["endDateExclusive"])


def _covered(cover: list[dict], window: Window) -> bool:
    return any(s <= window[0] and e >= window[1] for s, e in map(_window, cover))


def _unique(keys: list[str]) -> list[str]:
    return list(dict.fromkeys(keys))


def evaluate_extension(msg: dict) -> dict:
    window = _window(msg["scenario"]["additionalWindow"])
    current = date.fromisoformat(msg["scenario"]["currentLastDay"])
    by_unit: dict[str, list[dict]] = {}
    for c in msg["commitments"]:
        by_unit.setdefault(c["unitKey"], []).append(c)

    lines: list[dict] = []
    for o in msg["obligations"]:
        lines.append(_line(o, by_unit.get(o["unitKey"], []) if o["unitKey"] else [], window, current))

    states = [l["state"] for l in lines]
    assessable = [s for s in states if s != "not_assessable"]
    if not assessable:
        outcome, reasons = "not_assessable", ["line_not_assessable"]
    elif "conflict_confirmed" in assessable:
        outcome, reasons = "conflict_confirmed", ["confirmed_commitment_overlaps"]
    else:
        line_reasons = {r for l in lines for r in l["reasonCodes"]}
        reasons = [r for r in _CONDITIONAL_REASONS if r in line_reasons]
        if len(assessable) < len(states):
            reasons.append("line_not_assessable")
        outcome = "conditional" if reasons else "no_conflict_found"

    return {
        "kind": "order_extension_evaluation", "schemaVersion": msg["schemaVersion"], "ruleVersion": msg["ruleVersion"],
        "correlationId": msg["correlationId"], "outcome": outcome, "outcomeReasons": reasons, "lines": lines,
        "alternatives": _alternatives(msg, lines, by_unit, window, current),
    }


def _line(o: dict, commitments: list[dict], window: Window, current: date) -> dict:
    if o["unitKey"] is None:
        return {"obligationKey": o["obligationKey"], "state": "not_assessable", "reasonCodes": ["unit_not_selected"],
                "conditions": [], "conflicts": [], "otherHolds": [], "adjacentCommitmentKeys": [], "lastFreeDay": None,
                "nextCheck": "select_unit_on_order", "evidenceKeys": list(o["evidenceKeys"])}

    conflicts, other, adjacent, evidence = [], [], [], list(o["evidenceKeys"])
    for c in commitments:
        iv = _interval(c)
        ov = _overlap(iv, window)
        if ov is not None:
            if c["holdClass"] == "confirmed":
                conflicts.append({"commitmentKey": c["commitmentKey"], "overlap": _w(*ov)})
            else:
                other.append({"commitmentKey": c["commitmentKey"], "holdClass": c["holdClass"], "overlap": _w(*ov)})
            evidence += c["evidenceKeys"]
        elif iv[0] == window[1]:
            adjacent.append(c["commitmentKey"])
            evidence += c["evidenceKeys"]

    reasons: list[str] = []
    if conflicts:
        state, reasons = "conflict_confirmed", ["confirmed_commitment_overlaps"]
    holds = {h["holdClass"] for h in other}
    conditional = [_REASON_FOR_HOLD[h] for h in ("provisional", "release_unverified") if h in holds]
    if o["ownership"] == "supplier" and not _covered(o["supplierCover"], window):
        conditional.append("supplier_cover_unconfirmed")
    if conflicts:
        reasons += conditional
        next_check = "review_conflicting_commitment"
    elif conditional:
        state, reasons = "conditional", conditional
        next_check = _NEXT_FOR_REASON[conditional[0]]
    else:
        state, next_check = "no_conflict_found", "confirm_unit_readiness"

    conditions = ["readiness_unverified"]
    if o["unitStatusClass"] == "not_ready":
        conditions.append("unit_status_needs_check")
    if adjacent:
        conditions.append("adjacent_commitment")

    last_free = None
    if conflicts:
        day = min(date.fromisoformat(c["overlap"]["startDate"]) for c in conflicts) - timedelta(days=1)
        last_free = day.isoformat() if day > current else None

    return {"obligationKey": o["obligationKey"], "state": state, "reasonCodes": reasons, "conditions": conditions,
            "conflicts": conflicts, "otherHolds": other, "adjacentCommitmentKeys": adjacent, "lastFreeDay": last_free,
            "nextCheck": next_check, "evidenceKeys": _unique(evidence)}


def _alternatives(msg: dict, lines: list[dict], by_unit: dict[str, list[dict]], window: Window, current: date) -> dict:
    conflict_lines = [l for l in lines if l["state"] == "conflict_confirmed"]
    if not conflict_lines:
        return {"shortenedExtension": None, "shortenedNotOfferedReason": "no_confirmed_conflict", "replacements": []}

    commitment_ev = {c["commitmentKey"]: c["evidenceKeys"] for c in msg["commitments"]}
    first = min(date.fromisoformat(c["overlap"]["startDate"]) for l in conflict_lines for c in l["conflicts"])
    last_day = first - timedelta(days=1)
    if last_day > current:
        short_window = (window[0], first)
        conditions = ["readiness_unverified", "adjacent_commitment"]
        obligations = {o["obligationKey"]: o for o in msg["obligations"]}
        for l in lines:
            o = obligations[l["obligationKey"]]
            for h in l["otherHolds"]:
                c = next(x for x in by_unit[o["unitKey"]] if x["commitmentKey"] == h["commitmentKey"])
                if _overlap(_interval(c), short_window):
                    conditions.append(_CONDITION_FOR_HOLD[h["holdClass"]])
            if o["unitKey"] and o["ownership"] == "supplier" and not _covered(o["supplierCover"], short_window):
                conditions.append("supplier_cover_unconfirmed")
        shortened = {"proposedLastDay": last_day.isoformat(), "additionalWindow": _w(*short_window),
                     "conditions": _unique(conditions),
                     "evidenceKeys": _unique([k for l in conflict_lines for c in l["conflicts"]
                                              for k in commitment_ev[c["commitmentKey"]]])}
        reason = None
    else:
        shortened, reason = None, "conflict_starts_on_first_additional_day"

    replacements = []
    for l in conflict_lines:
        swap = (min(date.fromisoformat(c["overlap"]["startDate"]) for c in l["conflicts"]), window[1])
        found = []
        for cand in msg["replacementCandidates"]:
            if l["obligationKey"] not in cand["forObligationKeys"] or cand["unitStatusClass"] == "not_ready":
                continue
            if any(_overlap(_interval(c), swap) for c in by_unit.get(cand["unitKey"], [])):
                continue
            found.append({"unitKey": cand["unitKey"], "conditions": list(_REPLACEMENT_CONDITIONS),
                          "evidenceKeys": list(cand["evidenceKeys"])})
            if len(found) == MAX_CANDIDATES:
                break
        replacements.append({"obligationKey": l["obligationKey"], "swapWindow": _w(*swap), "candidates": found,
                             "noneFound": not found})
    return {"shortenedExtension": shortened, "shortenedNotOfferedReason": reason, "replacements": replacements}
