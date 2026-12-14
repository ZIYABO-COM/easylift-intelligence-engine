"""P05 order-extension v1 contract checks (EL-C03): JSON Schema shape + semantic (cross-record) rules.

Separate from the quotation contract (contract.py) and the order-performance contract (order_contract.py), which are
unchanged. EL-W05-02 delivers only the contract; the rules EL-EXT-1.0 are implemented in EL-W05-03.
"""

from __future__ import annotations

import json
import re
from datetime import date, timedelta
from importlib import resources
from typing import Any

from jsonschema import Draft202012Validator, FormatChecker

from .contract import ContractError

EXTENSION_SCHEMA_VERSION = "1.0"
EXTENSION_RULE_VERSION = "EL-EXT-1.0"
EXTENSION_KINDS = ("order_extension_request", "order_extension_result",
                   "order_extension_input", "order_extension_evaluation", "problem")
MAX_EXTENSION_DAYS = 366


def load_extension_schema() -> dict[str, Any]:
    text = resources.files("easylift_evaluator").joinpath(
        "schema/order-extension-v1.schema.json").read_text(encoding="utf-8")
    return json.loads(text)


_SCHEMA = load_extension_schema()
_VALIDATORS = {
    k: Draft202012Validator({"$schema": _SCHEMA["$schema"], "$defs": _SCHEMA["$defs"], "$ref": f"#/$defs/{k}"},
                            format_checker=FormatChecker())
    for k in EXTENSION_KINDS
}


def check_extension_shape(message: Any, kind: str) -> None:
    """Raise ContractError if `message` does not match the order-extension definition `kind`."""
    if not isinstance(message, dict):
        raise ContractError([f"{kind}: message must be a JSON object"])
    errors = sorted(_VALIDATORS[kind].iter_errors(message), key=lambda e: list(e.absolute_path))
    if errors:
        raise ContractError([f"{kind} {'/'.join(map(str, e.absolute_path)) or '<root>'}: {e.message}" for e in errors])


def _d(value: str) -> date:
    return date.fromisoformat(value)


def _span(w: dict) -> tuple[date, date]:
    return _d(w["startDate"]), _d(w["endDateExclusive"])


def _overlap(a: tuple[date | None, date | None], b: tuple[date, date]) -> tuple[date, date] | None:
    """Half-open overlap of an open interval `a` (None = unbounded) with a closed window `b`."""
    start = b[0] if a[0] is None else max(a[0], b[0])
    end = b[1] if a[1] is None else min(a[1], b[1])
    return (start, end) if start < end else None


def check_extension_input_semantics(msg: dict) -> None:
    """Cross-record rules of order_extension_input that the schema cannot express."""
    errors: list[str] = []
    sc = msg["scenario"]
    current, proposed = _d(sc["currentLastDay"]), _d(sc["proposedLastDay"])
    ws, we = _span(sc["additionalWindow"])
    if proposed <= current:
        errors.append("scenario: proposedLastDay must be after currentLastDay (otherwise .NET answers not_assessable)")
    if (proposed - current).days > MAX_EXTENSION_DAYS:
        errors.append("scenario: extension longer than 366 days")
    if (ws, we) != (current + timedelta(days=1), proposed + timedelta(days=1)):
        errors.append("scenario: additionalWindow must be [currentLastDay + 1, proposedLastDay + 1)")

    ev = [e["evidenceKey"] for e in msg["evidence"]]
    if len(ev) != len(set(ev)):
        errors.append("evidence: duplicate evidenceKey")
    known_ev = set(ev)

    def refs(where: str, keys: list[str]) -> None:
        for k in keys:
            if k not in known_ev:
                errors.append(f"{where}: unknown evidence {k}")

    obl_keys = [o["obligationKey"] for o in msg["obligations"]]
    if len(obl_keys) != len(set(obl_keys)):
        errors.append("obligations: duplicate obligationKey")
    line_units: set[str] = set()
    for o in msg["obligations"]:
        where = f"obligation {o['obligationKey']}"
        refs(where, o["evidenceKeys"])
        if o["unitKey"] is None:
            if o["ownership"] is not None or o["unitStatusClass"] is not None or o["supplierCover"]:
                errors.append(f"{where}: a line without a unit has no ownership, status or supplier cover")
            continue
        if o["ownership"] is None or o["unitStatusClass"] is None:
            errors.append(f"{where}: a line with a unit needs ownership and unitStatusClass")
        if o["unitKey"] in line_units:
            errors.append(f"{where}: unit {o['unitKey']} is on more than one line")
        line_units.add(o["unitKey"])
        if o["supplierCover"] and o["ownership"] != "supplier":
            errors.append(f"{where}: supplierCover applies to supplier units only")
        for c in o["supplierCover"]:
            s, e = _span(c)
            if s >= e:
                errors.append(f"{where}: supplierCover start must be before its end")

    cand_units: set[str] = set()
    for c in msg["replacementCandidates"]:
        where = f"candidate {c['unitKey']}"
        refs(where, c["evidenceKeys"])
        if c["unitKey"] in line_units:
            errors.append(f"{where}: a unit of this order cannot be its own replacement")
        if c["unitKey"] in cand_units:
            errors.append(f"{where}: duplicate candidate")
        cand_units.add(c["unitKey"])
        for k in c["forObligationKeys"]:
            if k not in obl_keys:
                errors.append(f"{where}: unknown obligation {k}")

    cmt = [c["commitmentKey"] for c in msg["commitments"]]
    if len(cmt) != len(set(cmt)):
        errors.append("commitments: duplicate commitmentKey")
    for c in msg["commitments"]:
        where = f"commitment {c['commitmentKey']}"
        refs(where, c["evidenceKeys"])
        if c["unitKey"] not in line_units | cand_units:
            errors.append(f"{where}: unit {c['unitKey']} is neither on this order nor a candidate")
        iv = c["interval"]
        if iv["startDate"] and iv["endDateExclusive"] and _d(iv["startDate"]) >= _d(iv["endDateExclusive"]):
            errors.append(f"{where}: start must be before end")
    if errors:
        raise ContractError(errors)


_STATE_RANK = {"conflict_confirmed": 0, "conditional": 1, "no_conflict_found": 2, "not_assessable": 3}


def check_extension_evaluation_semantics(result: dict, msg: dict) -> None:
    """The evaluation must answer exactly the input and only claim what the facts support (what .NET re-checks)."""
    errors: list[str] = []
    if result["correlationId"] != msg["correlationId"]:
        errors.append("correlationId not echoed")
    if result["ruleVersion"] != msg["ruleVersion"]:
        errors.append("ruleVersion not echoed")
    if [l["obligationKey"] for l in result["lines"]] != [o["obligationKey"] for o in msg["obligations"]]:
        errors.append("lines do not match the input obligations (one per obligation, same order)")
        raise ContractError(errors)

    window = _span(msg["scenario"]["additionalWindow"])
    current = _d(msg["scenario"]["currentLastDay"])
    commitments = {c["commitmentKey"]: c for c in msg["commitments"]}
    obligations = {o["obligationKey"]: o for o in msg["obligations"]}
    known_ev = {e["evidenceKey"] for e in msg["evidence"]}

    def interval(c: dict) -> tuple[date | None, date | None]:
        iv = c["interval"]
        return (_d(iv["startDate"]) if iv["startDate"] else None,
                _d(iv["endDateExclusive"]) if iv["endDateExclusive"] else None)

    first_conflicts: list[date] = []
    for line in result["lines"]:
        o = obligations[line["obligationKey"]]
        where = f"line {line['obligationKey']}"
        for k in line["evidenceKeys"]:
            if k not in known_ev:
                errors.append(f"{where}: unknown evidence {k}")
        if o["unitKey"] is None:
            if line["state"] != "not_assessable" or "unit_not_selected" not in line["reasonCodes"]:
                errors.append(f"{where}: a line without a unit must be not_assessable (unit_not_selected)")
            continue
        if line["state"] == "not_assessable":
            errors.append(f"{where}: a line with a unit is assessable")
        for kind, items in (("conflicts", line["conflicts"]), ("otherHolds", line["otherHolds"])):
            for h in items:
                c = commitments.get(h["commitmentKey"])
                if c is None or c["unitKey"] != o["unitKey"]:
                    errors.append(f"{where}: {kind} names a commitment of another unit or an unknown one")
                    continue
                expected_class = "confirmed" if kind == "conflicts" else h["holdClass"]
                if c["holdClass"] != expected_class:
                    errors.append(f"{where}: {h['commitmentKey']} has hold class {c['holdClass']}")
                if _overlap(interval(c), window) != _span(h["overlap"]):
                    errors.append(f"{where}: overlap of {h['commitmentKey']} is not its exact clip to the window")
        if (line["state"] == "conflict_confirmed") != bool(line["conflicts"]):
            errors.append(f"{where}: conflict_confirmed if and only if a confirmed commitment overlaps")
        if line["state"] == "no_conflict_found" and line["otherHolds"]:
            errors.append(f"{where}: no_conflict_found with a provisional or unverified hold")
        if line["state"] == "no_conflict_found" and o["ownership"] == "supplier" and not any(
                _span(c)[0] <= window[0] and _span(c)[1] >= window[1] for c in o["supplierCover"]):
            errors.append(f"{where}: no_conflict_found for a supplier unit without supplier cover")
        if "readiness_unverified" not in line["conditions"]:
            errors.append(f"{where}: readiness is never verified in v1 (readiness_unverified missing)")
        if line["conflicts"]:
            first = min(_span(h["overlap"])[0] for h in line["conflicts"])
            first_conflicts.append(first)
            expected_free = first - timedelta(days=1) if first - timedelta(days=1) > current else None
            if line["lastFreeDay"] != (expected_free.isoformat() if expected_free else None):
                errors.append(f"{where}: lastFreeDay must be the day before the first conflict (when after the current end)")
        elif line["lastFreeDay"] is not None:
            errors.append(f"{where}: lastFreeDay only for a conflict")

    states = [l["state"] for l in result["lines"]]
    assessable = [s for s in states if s != "not_assessable"]
    expected_outcome = min(assessable, key=_STATE_RANK.get) if assessable else "not_assessable"
    if expected_outcome == "no_conflict_found" and len(assessable) < len(states):
        expected_outcome = "conditional"
    if result["outcome"] != expected_outcome:
        errors.append(f"outcome must be {expected_outcome}")

    alt = result["alternatives"]
    short = alt["shortenedExtension"]
    if first_conflicts:
        day = min(first_conflicts) - timedelta(days=1)
        if day > current:
            if short is None or short["proposedLastDay"] != day.isoformat() or alt["shortenedNotOfferedReason"] is not None:
                errors.append(f"shortenedExtension must end on {day.isoformat()} (and no 'not offered' reason)")
            elif _span(short["additionalWindow"]) != (window[0], day + timedelta(days=1)):
                errors.append("shortenedExtension window must start with the additional window")
        elif short is not None or alt["shortenedNotOfferedReason"] != "conflict_starts_on_first_additional_day":
            errors.append("no shortened extension when the conflict starts on the first additional day")
    elif short is not None or alt["shortenedNotOfferedReason"] != "no_confirmed_conflict":
        errors.append("a shortened extension is offered only for a confirmed conflict")

    conflict_lines = {l["obligationKey"] for l in result["lines"] if l["state"] == "conflict_confirmed"}
    candidates = {c["unitKey"]: c for c in msg["replacementCandidates"]}
    if {r["obligationKey"] for r in alt["replacements"]} != conflict_lines:
        errors.append("replacements are listed exactly for the conflict lines")
    for r in alt["replacements"]:
        if r["noneFound"] != (not r["candidates"]):
            errors.append(f"replacement {r['obligationKey']}: noneFound must match an empty candidate list")
        for c in r["candidates"]:
            cand = candidates.get(c["unitKey"])
            if cand is None or r["obligationKey"] not in cand["forObligationKeys"] or cand["unitStatusClass"] == "not_ready":
                errors.append(f"replacement {r['obligationKey']}: {c['unitKey']} is not an eligible candidate for this line")
                continue
            swap = _span(r["swapWindow"])
            if any(x["unitKey"] == c["unitKey"] and _overlap(interval(x), swap) for x in msg["commitments"]):
                errors.append(f"replacement {r['obligationKey']}: {c['unitKey']} is committed inside the swap window")
            if not {"fit_unverified", "readiness_unverified", "unit_swap_required"} <= set(c["conditions"]):
                errors.append(f"replacement {r['obligationKey']}: a replacement is never verified")
    if errors:
        raise ContractError(errors)


_PUBLIC_ID = re.compile(r"^E([1-9][0-9]*)$")


def check_extension_result_semantics(result: dict) -> None:
    """Rules of the public result that .NET must keep (field scope EL-P01 / EL-P02 / EL-P05, labels, numbering)."""
    errors: list[str] = []
    ids = [e["id"] for e in result["evidence"]]
    if ids != [f"E{i}" for i in range(1, len(ids) + 1)]:
        errors.append("evidence must be numbered E1..En without gaps")
    known = set(ids)
    limits = set(result["limitations"])
    for must in ("historical_terms_unavailable", "rules_unconfirmed", "customer_exposure_not_shown"):
        if must not in limits:
            errors.append(f"limitation {must} is always present in v1")

    withheld = False
    for line in result["lines"]:
        where = f"line {line['lineId']}"
        for i in line["evidenceIds"]:
            if i not in known:
                errors.append(f"{where}: unknown evidence {i}")
        for h in line["conflicts"] + line["otherHolds"]:
            if h["evidenceId"] not in known:
                errors.append(f"{where}: unknown evidence {h['evidenceId']}")
            s, e = _span(h["overlap"])
            if h["days"] != (e - s).days:
                errors.append(f"{where}: days must equal the overlap length")
            if h["reference"] is None:
                withheld = withheld or h["commitmentKind"] == "rental_order"
            elif h["commitmentKind"] != "rental_order":
                errors.append(f"{where}: only another rental order can carry a reference (mobilizations have no route)")
            elif h["reference"]["href"] != f"/rental-orders/{h['reference']['orderId']}":
                errors.append(f"{where}: reference link must point at the referenced order")
            ev = next((x for x in result["evidence"] if x["id"] == h["evidenceId"]), None)
            if ev is not None and h["reference"] is None and ev["href"] is not None:
                errors.append(f"{where}: withheld identity must not leak through the evidence link")
        if line["state"] == "conflict_confirmed" and not line["conflicts"]:
            errors.append(f"{where}: conflict without a conflicting interval")
    if withheld and "other_order_identity_withheld" not in limits:
        errors.append("limitation other_order_identity_withheld is required when an order reference is withheld")

    # EL-W05-05 review §6 (G-P05-08): only evidence that supports the returned result is published (plus the order).
    referenced = {i for line in result["lines"] for i in line["evidenceIds"]}
    referenced |= {h["evidenceId"] for line in result["lines"] for h in line["conflicts"] + line["otherHolds"]}
    if result["alternatives"]["shortenedExtension"] is not None:
        referenced |= set(result["alternatives"]["shortenedExtension"]["evidenceIds"])
    referenced |= {c["evidenceId"] for r in result["alternatives"]["replacements"] for c in r["candidates"]}
    for e in result["evidence"]:
        if e["id"] not in referenced and e["kind"] != "order":
            errors.append(f"evidence {e['id']} ({e['kind']}) is not referenced by the result and must not be published")
    for c in (c for r in result["alternatives"]["replacements"] for c in r["candidates"]):
        if c["evidenceId"] not in known:
            errors.append(f"replacement candidate: unknown evidence {c['evidenceId']}")

    short = result["alternatives"]["shortenedExtension"]
    if short is not None:
        current = result["order"]["currentLastDay"]
        if current is None or (_d(short["proposedLastDay"]) - _d(current)).days != short["additionalDays"]:
            errors.append("shortenedExtension.additionalDays must count the days after the current last day")
    for r in result["alternatives"]["replacements"]:
        if r["noneFound"] != (not r["candidates"]):
            errors.append("replacement noneFound must match an empty candidate list")

    h = result["history"]
    if h["availability"] == "shown" and h["billingCounts"] is None:
        errors.append("history shown without billing counts")
    if h["availability"] != "shown" and any(h[k] is not None for k in
                                            ("billingCounts", "collectionsTotals", "knownCosts", "missingCostComponents")):
        errors.append("history values are present although history is not shown")
    if h["availability"] == "not_in_scope" and "history_not_in_scope" not in limits:
        errors.append("limitation history_not_in_scope missing")
    if h["availability"] == "unavailable" and "history_unavailable" not in limits:
        errors.append("limitation history_unavailable missing")
    if (h["knownCosts"] is None) != (h["missingCostComponents"] is None):
        errors.append("known costs and missing cost components are shown together (P04 cost scope) or not at all")
    if errors:
        raise ContractError(errors)
