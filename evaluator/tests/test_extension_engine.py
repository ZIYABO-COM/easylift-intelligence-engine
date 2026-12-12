"""P05 EL-W05-03: rules EL-EXT-1.0 against the independent hand-calculated oracle
contracts/order-extension-v1/fixtures/EL-S11_oracle_cases.json (EL-S11 / EL-T30).

The oracle's ERP-level facts are turned into evaluator input exactly as contract section 3.4 / 4 says (.NET does the
same from the database in EL-W05-03); the engine's answer must equal the hand-written expectation.
"""

from __future__ import annotations

import copy
import json

import pytest

from conftest import REPO_ROOT
from easylift_evaluator.contract import ContractError
from easylift_evaluator.extension_contract import (
    check_extension_evaluation_semantics, check_extension_input_semantics, check_extension_shape)
from easylift_evaluator.extension_engine import evaluate_extension

CONTRACT = REPO_ROOT / "contracts" / "order-extension-v1"
ORACLE = json.loads((CONTRACT / "fixtures" / "EL-S11_oracle_cases.json").read_text(encoding="utf-8"))
CASES = {c["id"]: c for c in ORACLE["cases"]}
EVALUATED = [c for c in ORACLE["cases"] if "facts" in c and c["expected"].get("evaluatorCalled", True)
             and c["expected"]["http"] == 200]
AT = "2026-12-20T06:00:00Z"
STATUS_CLASS = {"Rented": "in_use", "Available": "available"}


def _iv(start: str, end: str | None) -> dict:
    return {"startDate": start, "endDateExclusive": end}


def build_input(case: dict, proposed: str = "2027-02-15") -> tuple[dict, dict]:
    """Oracle facts -> order_extension_input (opaque keys). Returns the input and the unit-code map."""
    facts = case["facts"]
    own = facts["own"]
    units: dict[str, str] = {}
    evidence: list[dict] = []

    def ev(kind: str) -> str:
        key = f"ev-{len(evidence) + 1}"
        evidence.append({"evidenceKey": key, "kind": kind, "observedAt": AT})
        return key

    def unit(code: str) -> str:
        return units.setdefault(code, f"unit-{len(units) + 1}")

    ev("order")
    obligations = []
    for n, line in enumerate(own["lines"], 1):
        keys = [ev("order_line")]
        if line["unit"] is None:
            obligations.append({"obligationKey": f"obl-{n}", "unitKey": None, "ownership": None,
                                "unitStatusClass": None, "supplierCover": [], "evidenceKeys": keys})
            continue
        keys.append(ev("unit"))
        cover = []
        for sr in facts.get("subRentals", []):
            cover.append(sr["derived"]["cover"])
            keys.append(ev("sub_rental"))
        obligations.append({"obligationKey": f"obl-{n}", "unitKey": unit(line["unit"]), "ownership": line["ownership"],
                            "unitStatusClass": STATUS_CLASS[line["unitStatus"]], "supplierCover": cover,
                            "evidenceKeys": keys})

    commitments = []

    def add(unit_key: str, kind: str, hold: str, interval: dict, ev_kind: str) -> None:
        commitments.append({"commitmentKey": f"cmt-{len(commitments) + 1}", "unitKey": unit_key, "kind": kind,
                            "holdClass": hold, "interval": interval, "evidenceKeys": [ev(ev_kind)]})

    for c in facts.get("commitments", []):
        if c["derived"]["holdClass"] is not None:
            add(unit(c["unit"]), "rental_order", c["derived"]["holdClass"], c["derived"]["interval"], "other_order_line")
    for m in facts.get("mobilizations", []):
        if m["derived"]["holdClass"] is not None:
            add(unit(m["unit"]), "mobilization", m["derived"]["holdClass"], m["derived"]["interval"], "mobilization")

    candidates = []
    for r in facts.get("replacementPool", []):
        key = unit(r["unit"])
        candidates.append({"unitKey": key, "forObligationKeys": ["obl-1"],
                           "unitStatusClass": STATUS_CLASS[r["status"]], "evidenceKeys": [ev("unit")]})
        for c in r["commitments"]:          # confirmed bookings: P01 window [start, end), end day = handover day
            add(key, "rental_order", "confirmed", _iv(c["rentalStartDate"], c["rentalEndDate"]), "other_order_line")

    current = own["rentalEndDate"]
    msg = {"kind": "order_extension_input", "schemaVersion": "1.0", "ruleVersion": "EL-EXT-1.0",
           "correlationId": "5e1f0c2a-7b3d-4c9e-8f21-0a1b2c3d4e51", "assessmentDate": "2026-12-20",
           "scenario": {"orderKey": "order-1", "currentLastDay": current, "proposedLastDay": proposed,
                        "additionalWindow": case["expected"]["additionalWindow"]},
           "obligations": obligations, "replacementCandidates": candidates, "commitments": commitments,
           "completeness": {"orders": "complete", "mobilizations": "complete", "units": "complete",
                            "subRentals": "complete"},
           "evidence": evidence}
    return msg, {v: k for k, v in units.items()}


def run(msg: dict) -> dict:
    check_extension_shape(msg, "order_extension_input")
    check_extension_input_semantics(msg)
    result = evaluate_extension(msg)
    check_extension_shape(result, "order_extension_evaluation")
    check_extension_evaluation_semantics(result, msg)
    return result


@pytest.mark.parametrize("case", EVALUATED, ids=lambda c: c["id"])
def test_engine_matches_the_independent_oracle(case):
    msg, codes = build_input(case)
    result = run(msg)
    exp = case["expected"]
    assert result["outcome"] == exp["outcome"]
    assert result["outcomeReasons"] == exp["outcomeReasons"]
    for got, want in zip(result["lines"], exp["lines"], strict=True):
        assert got["state"] == want["state"]
        assert got["reasonCodes"] == want["reasons"]
        assert got["conditions"] == want["conditions"]
        assert [c["overlap"] for c in got["conflicts"]] == [c["overlap"] for c in want["conflicts"]]
        assert [(h["holdClass"], h["overlap"]) for h in got["otherHolds"]] == \
               [(h["holdClass"], h["overlap"]) for h in want["otherHolds"]]
        assert bool(got["adjacentCommitmentKeys"]) == want["adjacentCommitment"]
        assert got["lastFreeDay"] == want["lastFreeDay"]
        assert got["nextCheck"] == want["nextCheck"]
    alt = result["alternatives"]
    if exp["shortenedExtension"] is None:
        assert alt["shortenedExtension"] is None
    else:
        assert alt["shortenedExtension"]["proposedLastDay"] == exp["shortenedExtension"]["proposedLastDay"]
        assert alt["shortenedExtension"]["conditions"] == exp["shortenedExtension"]["conditions"]
    assert alt["shortenedNotOfferedReason"] == exp["shortenedNotOfferedReason"]
    assert len(alt["replacements"]) == len(exp["replacements"])
    for got, want in zip(alt["replacements"], exp["replacements"]):
        assert got["swapWindow"] == want["swapWindow"]
        assert [codes[c["unitKey"]] for c in got["candidates"]] == want["candidates"]
        assert got["noneFound"] == want["noneFound"]
        if "candidateConditions" in want:
            assert all(c["conditions"] == want["candidateConditions"] for c in got["candidates"])


def test_el_s11_example_input_gives_the_example_evaluation():
    msg = json.loads((CONTRACT / "examples" / "03_order_extension_input.json").read_text(encoding="utf-8"))
    want = json.loads((CONTRACT / "examples" / "04_order_extension_evaluation.json").read_text(encoding="utf-8"))
    assert run(msg) == want


def test_c09_without_sub_rental_scope_stays_conditional():
    """C09 caller variant: no Purchase.SubRentalOrders.View -> .NET sends no cover, completeness not_in_scope."""
    msg, _ = build_input(CASES["C09"])
    msg["obligations"][0]["supplierCover"] = []
    msg["completeness"]["subRentals"] = "not_in_scope"
    result = run(msg)
    assert result["outcome"] == "conditional"
    assert result["lines"][0]["reasonCodes"] == ["supplier_cover_unconfirmed"]


def test_shortened_proposal_is_assessed_again_without_conflict():
    """R10 / C01: previewing the offered shortened day (9 Feb) gives no conflict, the next booking adjacent."""
    case = copy.deepcopy(CASES["C01"])
    case["expected"]["additionalWindow"] = {"startDate": "2027-02-01", "endDateExclusive": "2027-02-10"}
    msg, _ = build_input(case, proposed="2027-02-09")
    result = run(msg)
    assert result["outcome"] == "no_conflict_found"
    assert result["lines"][0]["conditions"] == ["readiness_unverified", "adjacent_commitment"]


def test_draft_hold_before_the_conflict_makes_the_shortened_extension_conditional_on_it():
    msg, _ = build_input(CASES["C01"])
    msg["commitments"].append({"commitmentKey": "cmt-9", "unitKey": "unit-1", "kind": "rental_order",
                               "holdClass": "provisional", "interval": _iv("2027-02-03", "2027-02-05"),
                               "evidenceKeys": ["ev-1"]})
    result = run(msg)
    assert result["outcome"] == "conflict_confirmed"
    assert result["lines"][0]["reasonCodes"] == ["confirmed_commitment_overlaps", "provisional_hold_overlaps"]
    assert "provisional_hold_in_window" in result["alternatives"]["shortenedExtension"]["conditions"]


def test_conflict_on_the_first_additional_day_offers_no_shortened_extension():
    msg, _ = build_input(CASES["C01"])
    msg["commitments"][0]["interval"] = _iv("2027-02-01", "2027-02-28")
    result = run(msg)
    assert result["alternatives"]["shortenedExtension"] is None
    assert result["alternatives"]["shortenedNotOfferedReason"] == "conflict_starts_on_first_additional_day"
    assert result["lines"][0]["lastFreeDay"] is None


def test_open_ended_confirmed_booking_inside_the_window_conflicts_from_its_start():
    msg, _ = build_input(CASES["C01"])
    msg["commitments"][0]["interval"] = _iv("2027-02-10", None)
    result = run(msg)
    assert result["lines"][0]["conflicts"][0]["overlap"] == _iv("2027-02-10", "2027-02-16")


def test_not_ready_candidate_and_at_most_five_candidates():
    msg, _ = build_input(CASES["C01"])
    msg["replacementCandidates"][0]["unitStatusClass"] = "not_ready"
    for n in range(10, 17):
        msg["replacementCandidates"].append({"unitKey": f"unit-{n}", "forObligationKeys": ["obl-1"],
                                             "unitStatusClass": "available", "evidenceKeys": ["ev-1"]})
    result = run(msg)
    got = [c["unitKey"] for c in result["alternatives"]["replacements"][0]["candidates"]]
    assert got == ["unit-10", "unit-11", "unit-12", "unit-13", "unit-14"]


def test_mixed_lines_are_conditional_not_clear():
    msg, _ = build_input(CASES["C03"])
    msg["obligations"].append({"obligationKey": "obl-2", "unitKey": None, "ownership": None, "unitStatusClass": None,
                               "supplierCover": [], "evidenceKeys": ["ev-1"]})
    result = run(msg)
    assert result["outcome"] == "conditional"
    assert result["outcomeReasons"] == ["line_not_assessable"]


def test_engine_is_deterministic_and_does_not_change_its_input():
    msg, _ = build_input(CASES["C10"])
    before = copy.deepcopy(msg)
    assert evaluate_extension(msg) == evaluate_extension(msg)
    assert msg == before


def test_tampered_engine_answer_is_caught_by_the_semantic_check():
    msg, _ = build_input(CASES["C01"])
    result = evaluate_extension(msg)
    result["lines"][0]["state"] = "no_conflict_found"
    with pytest.raises(ContractError):
        check_extension_evaluation_semantics(result, msg)
