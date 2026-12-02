"""Contract checks: JSON Schema shape + semantic (cross-record) rules.

Schema validation checks the SHAPE of a message (fields, types, enums).
Semantic validation checks things a schema cannot, for example:
every evidence ID must exist, start must be before end, keys must be unique.
"""

from __future__ import annotations

import json
from datetime import datetime
from importlib import resources
from typing import Any

from jsonschema import Draft202012Validator, FormatChecker

from . import SCHEMA_VERSION, SUPPORTED_RULE_VERSIONS


class ContractError(ValueError):
    """Raised when a message breaks the v1 contract. `errors` lists the reasons."""

    def __init__(self, errors: list[str]):
        super().__init__("; ".join(errors))
        self.errors = errors


def load_schema() -> dict[str, Any]:
    text = resources.files("easylift_evaluator").joinpath("schema/assessment-v1.schema.json").read_text(encoding="utf-8")
    return json.loads(text)


_SCHEMA = load_schema()


def _validator_for(kind: str) -> Draft202012Validator:
    # Validate against one named definition, keeping $defs so $ref links resolve.
    sub = {"$schema": _SCHEMA["$schema"], "$defs": _SCHEMA["$defs"], "$ref": f"#/$defs/{kind}"}
    return Draft202012Validator(sub, format_checker=FormatChecker())


_VALIDATORS = {k: _validator_for(k) for k in ("quotation_assessment_request", "assessment_result",
                                               "evaluation_input", "evaluation_result", "problem")}


def check_shape(message: Any, kind: str) -> None:
    """Raise ContractError if `message` does not match the schema definition `kind`."""
    if not isinstance(message, dict):
        raise ContractError([f"{kind}: message must be a JSON object"])
    errors = sorted(_VALIDATORS[kind].iter_errors(message), key=lambda e: list(e.absolute_path))
    if errors:
        raise ContractError([f"{kind} {'/'.join(map(str, e.absolute_path)) or '<root>'}: {e.message}" for e in errors])


def parse_utc(value: str) -> datetime:
    return datetime.fromisoformat(value.replace("Z", "+00:00"))


def _check_interval(errors: list[str], where: str, interval: dict | None) -> None:
    if interval is None:
        return
    if parse_utc(interval["startUtc"]) >= parse_utc(interval["endUtcExclusive"]):
        errors.append(f"{where}: startUtc must be before endUtcExclusive")


def check_input_semantics(msg: dict[str, Any]) -> None:
    """Cross-record checks on an evaluation_input (after the shape check)."""
    errors: list[str] = []

    if msg["schemaVersion"] != SCHEMA_VERSION:
        errors.append(f"unsupported schemaVersion {msg['schemaVersion']}")
    if msg["policy"]["ruleVersion"] not in SUPPORTED_RULE_VERSIONS:
        errors.append(f"unsupported ruleVersion {msg['policy']['ruleVersion']}")

    evidence_ids = [e["evidenceId"] for e in msg["evidence"]]
    if len(evidence_ids) != len(set(evidence_ids)):
        errors.append("evidence: duplicate evidenceId")
    known = set(evidence_ids)

    def refs(where: str, ids: list[str]) -> None:
        for eid in ids:
            if eid not in known:
                errors.append(f"{where}: unknown evidenceId '{eid}'")

    window = msg["serviceWindow"]
    if window is not None:
        _check_interval(errors, "serviceWindow", window["interval"])

    req_keys = [r["requirementKey"] for r in msg["requirements"]]
    if len(req_keys) != len(set(req_keys)):
        errors.append("requirements: duplicate requirementKey")
    for r in msg["requirements"]:
        refs(f"requirement {r['requirementKey']}", r["evidenceIds"])

    plan_keys = [p["planKey"] for p in msg["candidatePlans"]]
    if len(plan_keys) != len(set(plan_keys)):
        errors.append("candidatePlans: duplicate planKey")

    for p in msg["candidatePlans"]:
        seen_claims: set[tuple[str, str]] = set()
        capacity_by_supply: dict[str, int] = {}
        for c in p["coverageClaims"]:
            where = f"plan {p['planKey']} claim {c['supplyKey']}"
            if c["requirementKey"] not in req_keys:
                errors.append(f"{where}: unknown requirementKey '{c['requirementKey']}'")
            pair = (c["requirementKey"], c["supplyKey"])
            if pair in seen_claims:
                errors.append(f"{where}: duplicate claim for the same requirement")
            seen_claims.add(pair)
            # The same supply key means the same physical capacity everywhere in a plan.
            if capacity_by_supply.setdefault(c["supplyKey"], c["capacityUnits"]) != c["capacityUnits"]:
                errors.append(f"{where}: same supplyKey declared with different capacityUnits")
            _check_interval(errors, f"{where} candidateWindow", c["candidateWindow"])
            refs(where, c["evidenceIds"])
            for i, b in enumerate(c["blockedWindows"]):
                _check_interval(errors, f"{where} blockedWindows[{i}]", b["interval"])
                refs(f"{where} blockedWindows[{i}]", b["evidenceIds"])
            gate_codes = [g["code"] for g in c["gates"]]
            if len(gate_codes) != len(set(gate_codes)):
                errors.append(f"{where}: duplicate gate code")
            for g in c["gates"]:
                refs(f"{where} gate {g['code']}", g["evidenceIds"])
        for cc in p["costComponents"]:
            _check_interval(errors, f"plan {p['planKey']} cost {cc['costKey']}", cc["serviceWindow"])
            refs(f"plan {p['planKey']} cost {cc['costKey']}", cc["evidenceIds"])

    for pr in msg["projections"]:
        refs(f"projection {pr['code']}", pr["evidenceIds"])

    if errors:
        raise ContractError(errors)


def check_result_semantics(result: dict[str, Any], source: dict[str, Any]) -> None:
    """Self-check our own output before returning it (defence in depth)."""
    errors: list[str] = []
    if result["correlationId"] != source["correlationId"]:
        errors.append("correlationId mismatch")
    if result["ruleVersion"] != source["policy"]["ruleVersion"]:
        errors.append("ruleVersion mismatch")
    known = {e["evidenceId"] for e in source["evidence"]}
    window = source["serviceWindow"]
    for p in result["plans"]:
        for c in p["coverage"]:
            if c["verifiedUnits"] + c["conditionalUnits"] > c["requiredUnits"]:
                errors.append(f"plan {p['planKey']}: coverage exceeds requirement")
            if window is not None:
                s, e = parse_utc(c["interval"]["startUtc"]), parse_utc(c["interval"]["endUtcExclusive"])
                if s < parse_utc(window["interval"]["startUtc"]) or e > parse_utc(window["interval"]["endUtcExclusive"]):
                    errors.append(f"plan {p['planKey']}: coverage outside service window")
            errors.extend(f"unknown evidenceId '{x}'" for x in c["evidenceIds"] if x not in known)
        for r in p["reasons"]:
            errors.extend(f"unknown evidenceId '{x}'" for x in r["evidenceIds"] if x not in known)
    if errors:
        raise ContractError(errors)