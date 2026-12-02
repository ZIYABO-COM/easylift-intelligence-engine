import copy
import json
from pathlib import Path

import pytest

REPO_ROOT = Path(__file__).resolve().parents[2]
CONTRACTS = REPO_ROOT / "contracts" / "v1"
EXAMPLES = CONTRACTS / "examples"


def load_example(name: str) -> dict:
    return json.loads((EXAMPLES / name).read_text(encoding="utf-8"))


@pytest.fixture
def example_input() -> dict:
    return load_example("03_internal_input.json")


@pytest.fixture
def example_result() -> dict:
    return load_example("04_internal_result.json")


def owned_input(required_units: int, claims: list[dict], window=("2026-12-01T00:00:00Z", "2027-01-30T00:00:00Z")) -> dict:
    """Build a small owned-fleet evaluation_input for P01 scenarios (synthetic, test-only data)."""
    evidence_ids = {"e-req", "e-dates"}
    for c in claims:
        evidence_ids.update(c["evidenceIds"])
        for b in c["blockedWindows"]:
            evidence_ids.update(b["evidenceIds"])
        for g in c["gates"]:
            evidence_ids.update(g["evidenceIds"])
    return {
        "kind": "evaluation_input",
        "schemaVersion": "1.0",
        "correlationId": "11111111-2222-4333-8444-555555555555",
        "assessmentKey": "assessment-test",
        "assessedAt": "2026-11-30T10:00:00Z",
        "policy": {"ruleVersion": "EL-QUOTE-1.0", "economicPolicyVersion": None},
        "serviceWindow": None if window is None else
        {"interval": {"startUtc": window[0], "endUtcExclusive": window[1]}, "basis": "scenario"},
        "requirements": [{"requirementKey": "line-1", "requiredUnits": required_units, "evidenceIds": ["e-req", "e-dates"]}],
        "candidatePlans": [{"planKey": "plan-owned", "planType": "owned", "coverageClaims": claims, "costComponents": []}],
        "projections": [{"code": "requirements", "state": "complete", "observedAt": "2026-11-30T10:00:00Z", "evidenceIds": ["e-req"]}],
        "evidence": [{"evidenceId": e, "kind": "scenario_assumption" if e == "e-dates" else "observed",
                      "observedAt": None if e == "e-dates" else "2026-11-30T10:00:00Z"} for e in sorted(evidence_ids)],
    }


def owned_claim(supply_key: str, *, blocked=(), gates=None, window=("2026-12-01T00:00:00Z", "2027-01-30T00:00:00Z"),
                requirement_key: str = "line-1") -> dict:
    ev = f"e-{supply_key}"
    gate_states = {"equipment_fit": "passed", "maintenance": "passed", "driver": "passed", "site": "passed",
                   "return_readiness": "passed", "supplier_commitment": "not_applicable"}
    gate_states.update(gates or {})
    return {
        "requirementKey": requirement_key,
        "supplyKey": supply_key,
        "supplyType": "owned",
        "capacityUnits": 1,
        "candidateWindow": None if window is None else {"startUtc": window[0], "endUtcExclusive": window[1]},
        "blockedWindows": [{"interval": {"startUtc": s, "endUtcExclusive": e}, "evidenceIds": [f"e-{supply_key}-busy"]}
                           for s, e in blocked],
        "gates": [{"code": k, "state": v, "evidenceIds": [] if v == "not_applicable" else [ev]} for k, v in gate_states.items()],
        "evidenceIds": [ev],
    }


@pytest.fixture
def clone():
    return copy.deepcopy