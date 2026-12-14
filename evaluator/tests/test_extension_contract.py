"""P05 EL-W05-02: order-extension v1 contract - examples pass, malformed or unsupported messages are rejected, and the
independent EL-S11 / EL-T30 oracle cases are internally consistent (hand-calculated, no engine involved)."""

import copy
import json
from datetime import date, timedelta

import pytest

from conftest import REPO_ROOT
from easylift_evaluator.contract import ContractError
from easylift_evaluator.extension_contract import (
    check_extension_evaluation_semantics, check_extension_input_semantics, check_extension_result_semantics,
    check_extension_shape, load_extension_schema)

CONTRACT = REPO_ROOT / "contracts" / "order-extension-v1"
EXAMPLES = {
    "01_order_extension_request.json": "order_extension_request",
    "02_order_extension_result.json": "order_extension_result",
    "03_order_extension_input.json": "order_extension_input",
    "04_order_extension_evaluation.json": "order_extension_evaluation",
}


def example(name: str) -> dict:
    return json.loads((CONTRACT / "examples" / name).read_text(encoding="utf-8"))


def oracle() -> dict:
    return json.loads((CONTRACT / "fixtures" / "EL-S11_oracle_cases.json").read_text(encoding="utf-8"))


def d(s: str) -> date:
    return date.fromisoformat(s)


# ---------------------------------------------------------------- schema and examples

def test_packaged_extension_schema_is_identical_to_repository_contract():
    repo = json.loads((CONTRACT / "order-extension-v1.schema.json").read_text(encoding="utf-8"))
    assert load_extension_schema() == repo


@pytest.mark.parametrize("name,kind", EXAMPLES.items())
def test_examples_match_their_definition(name, kind):
    check_extension_shape(example(name), kind)


def test_example_input_and_evaluation_pass_semantic_checks():
    msg = example("03_order_extension_input.json")
    check_extension_input_semantics(msg)
    check_extension_evaluation_semantics(example("04_order_extension_evaluation.json"), msg)


def test_example_result_passes_semantic_checks():
    check_extension_result_semantics(example("02_order_extension_result.json"))


@pytest.mark.parametrize("message,kind", [
    ({"kind": "order_performance_request", "schemaVersion": "1.0", "expectedStamp": None, "window": None},
     "order_extension_request"),
    ({"kind": "quotation_assessment_request", "schemaVersion": "1.0", "expectedRevision": 0},
     "order_extension_request"),
])
def test_other_contracts_are_not_extension_messages(message, kind):
    with pytest.raises(ContractError):
        check_extension_shape(message, kind)


def test_quote_and_order_contracts_are_unchanged_by_p05():
    from easylift_evaluator.order_contract import ORDER_RULE_VERSION, load_order_schema
    order = load_order_schema()
    assert ORDER_RULE_VERSION == "EL-ORDER-1.0"
    assert "order_extension_request" not in order["$defs"]
    quote = json.loads((REPO_ROOT / "contracts" / "v1" / "assessment-v1.schema.json").read_text(encoding="utf-8"))
    assert "order_extension_request" not in json.dumps(quote)


# ---------------------------------------------------------------- request

@pytest.mark.parametrize("mutate", [
    lambda m: m.update(schemaVersion="2.0"),
    lambda m: m.update(proposedLastDay="15/02/2027"),
    lambda m: m.pop("proposedLastDay"),
    lambda m: m.update(expectedStamp="2026-12-11T00:00:00"),             # no Z: not UTC
    lambda m: m.update(unitRate="30000"),                                # no rates, repricing or overrides
    lambda m: m.update(window={"startDate": "2027-02-01", "endDateExclusive": "2027-02-16"}),  # one proposed day only
    lambda m: m.update(save=True),                                       # never written
])
def test_bad_requests_are_rejected(mutate):
    msg = example("01_order_extension_request.json")
    mutate(msg)
    with pytest.raises(ContractError):
        check_extension_shape(msg, "order_extension_request")


# ---------------------------------------------------------------- evaluation shape

@pytest.mark.parametrize("mutate", [
    lambda m: m["lines"][0].update(state="free"),                        # not a contract state
    lambda m: m["lines"][0].update(state="available"),
    lambda m: m["lines"][0]["conditions"].append("ready"),
    lambda m: m.update(ruleVersion="EL-ORDER-1.0"),
    lambda m: m["lines"][0].update(note="free text is not allowed"),
    lambda m: m["alternatives"]["replacements"][0]["candidates"][0].update(rank=1),   # no ranking
    lambda m: m["alternatives"].update(price="0"),                                     # no repricing
])
def test_bad_evaluations_are_rejected(mutate):
    msg = example("04_order_extension_evaluation.json")
    mutate(msg)
    with pytest.raises(ContractError):
        check_extension_shape(msg, "order_extension_evaluation")


# ---------------------------------------------------------------- public result shape (field scope)

@pytest.mark.parametrize("mutate", [
    lambda m: m["evidence"][3].update(href="https://example.com/x"),     # only permitted EasyLift routes
    lambda m: m["evidence"][3].update(href="/mobilizations/f5600000-0000-4000-8000-000000000001"),  # no deep link
    lambda m: m["lines"][0]["conflicts"][0].update(customerName="TSTP05 Other customer"),         # never shown
    lambda m: m["lines"][0]["conflicts"][0].update(reference={"orderId": "f5400000-0000-4000-8000-000000000002",
                                                     "orderNumber": "TP5-RO-02", "href": "/invoices/x"}),
    lambda m: m["order"].update(termsBasis="historical_terms"),
    lambda m: m["order"].update(scenario="saved_extension"),
    lambda m: m["alternatives"].update(ranking="ranked"),
    lambda m: m["alternatives"]["shortenedExtension"].update(state="verified"),
    lambda m: m["alternatives"]["replacements"][0]["candidates"][0].update(state="verified"),
    lambda m: m["history"].update(basis="forecast"),
    lambda m: m["history"].update(revenueForecast={"amount": "1", "currency": "AED", "taxBasis": "exclusive"}),
    lambda m: m.update(limitations=["customer_approved_policy"]),
])
def test_bad_results_are_rejected(mutate):
    msg = example("02_order_extension_result.json")
    mutate(msg)
    with pytest.raises(ContractError):
        check_extension_shape(msg, "order_extension_result")


# ---------------------------------------------------------------- input semantics

@pytest.mark.parametrize("mutate,expected", [
    (lambda m: m["scenario"].update(proposedLastDay="2027-01-31",
                                    additionalWindow={"startDate": "2027-02-01", "endDateExclusive": "2027-02-01"}),
     "must be after currentLastDay"),
    (lambda m: m["scenario"]["additionalWindow"].update(startDate="2027-01-31"), "additionalWindow must be"),
    (lambda m: m["scenario"].update(proposedLastDay="2028-02-02",
                                    additionalWindow={"startDate": "2027-02-01", "endDateExclusive": "2028-02-03"}),
     "longer than 366 days"),
    (lambda m: m["obligations"][0]["evidenceKeys"].append("ev-99"), "unknown evidence ev-99"),
    (lambda m: m["commitments"][0].update(unitKey="unit-9"), "neither on this order nor a candidate"),
    (lambda m: m["commitments"][0]["interval"].update(startDate="2027-03-01"), "start must be before end"),
    (lambda m: m["replacementCandidates"][0].update(unitKey="unit-1"), "cannot be its own replacement"),
    (lambda m: m["replacementCandidates"][0].update(forObligationKeys=["obl-9"]), "unknown obligation obl-9"),
    (lambda m: m["obligations"][0]["supplierCover"].append(
        {"startDate": "2027-01-01", "endDateExclusive": "2027-02-20"}), "supplier units only"),
    (lambda m: m["obligations"][0].update(unitKey=None), "a line without a unit"),
    (lambda m: m["commitments"].append(dict(copy.deepcopy(m["commitments"][0]), evidenceKeys=["ev-1"])),
     "duplicate commitmentKey"),
])
def test_input_semantic_errors_are_reported(mutate, expected):
    msg = example("03_order_extension_input.json")
    mutate(msg)
    check_extension_shape(msg, "order_extension_input")      # still the right shape ...
    with pytest.raises(ContractError) as e:
        check_extension_input_semantics(msg)                 # ... but semantically wrong
    assert any(expected in err for err in e.value.errors), e.value.errors


# ---------------------------------------------------------------- evaluation semantics (what .NET re-checks)

@pytest.mark.parametrize("mutate,expected", [
    (lambda r, m: r.update(correlationId="00000000-0000-4000-8000-000000000000"), "correlationId not echoed"),
    (lambda r, m: r["lines"][0]["conflicts"][0]["overlap"].update(startDate="2027-02-11"), "exact clip"),
    (lambda r, m: m["commitments"][0].update(holdClass="provisional"), "hold class provisional"),
    (lambda r, m: r["lines"][0].update(state="no_conflict_found"), "if and only if"),
    (lambda r, m: r["lines"][0]["conditions"].remove("readiness_unverified"), "readiness is never verified"),
    (lambda r, m: r["lines"][0].update(lastFreeDay="2027-02-10"), "lastFreeDay"),
    (lambda r, m: r.update(outcome="conditional"), "outcome must be conflict_confirmed"),
    (lambda r, m: r["alternatives"]["shortenedExtension"].update(proposedLastDay="2027-02-12"),
     "shortenedExtension must end on 2027-02-09"),
    (lambda r, m: m["commitments"].append({"commitmentKey": "cmt-2", "unitKey": "unit-2", "kind": "rental_order",
                                           "holdClass": "confirmed",
                                           "interval": {"startDate": "2027-02-12", "endDateExclusive": "2027-02-20"},
                                           "evidenceKeys": ["ev-5"]}), "committed inside the swap window"),
    (lambda r, m: m["replacementCandidates"][0].update(unitStatusClass="not_ready"), "not an eligible candidate"),
    (lambda r, m: r["alternatives"]["replacements"][0]["candidates"][0]["conditions"].remove("fit_unverified"),
     "never verified"),
    (lambda r, m: r["alternatives"]["replacements"][0].update(noneFound=True), "noneFound"),
])
def test_evaluation_semantic_errors_are_reported(mutate, expected):
    msg = example("03_order_extension_input.json")
    res = example("04_order_extension_evaluation.json")
    mutate(res, msg)
    check_extension_shape(res, "order_extension_evaluation")
    with pytest.raises(ContractError) as e:
        check_extension_evaluation_semantics(res, msg)
    assert any(expected in err for err in e.value.errors), e.value.errors


def test_supplier_unit_without_cover_cannot_be_no_conflict():
    msg = example("03_order_extension_input.json")
    msg["obligations"][0]["ownership"] = "supplier"
    msg["commitments"] = []
    msg["replacementCandidates"] = []
    res = example("04_order_extension_evaluation.json")
    res["outcome"] = "no_conflict_found"
    res["outcomeReasons"] = []
    res["lines"][0].update(state="no_conflict_found", reasonCodes=[], conflicts=[], lastFreeDay=None,
                           nextCheck="confirm_unit_readiness", evidenceKeys=["ev-2", "ev-3"])
    res["alternatives"] = {"shortenedExtension": None, "shortenedNotOfferedReason": "no_confirmed_conflict",
                           "replacements": []}
    with pytest.raises(ContractError) as e:
        check_extension_evaluation_semantics(res, msg)
    assert any("without supplier cover" in err for err in e.value.errors)
    msg["obligations"][0]["supplierCover"] = [{"startDate": "2027-01-01", "endDateExclusive": "2027-02-20"}]
    check_extension_evaluation_semantics(res, msg)           # covered for the whole additional window -> allowed


# ---------------------------------------------------------------- public result semantics (field scope)

@pytest.mark.parametrize("mutate,expected", [
    (lambda m: m["evidence"][3].update(href="/rental-orders/f5400000-0000-4000-8000-000000000002"),
     "must not leak through the evidence link"),
    (lambda m: m["limitations"].remove("other_order_identity_withheld"), "other_order_identity_withheld"),
    (lambda m: m["lines"][0]["conflicts"][0].update(days=5), "days must equal"),
    (lambda m: m["evidence"].pop(1), "without gaps"),
    (lambda m: m["alternatives"]["shortenedExtension"].update(additionalDays=10), "additionalDays"),
    (lambda m: m["history"].update(availability="not_in_scope"), "not shown"),
    (lambda m: m["history"].update(knownCosts={"amount": "0.00", "currency": "AED", "taxBasis": "exclusive"}),
     "shown together"),
    (lambda m: m["lines"][0]["conflicts"][0].update(commitmentKind="mobilization", reference={
        "orderId": "f5400000-0000-4000-8000-000000000002", "orderNumber": "TP5-RO-02",
        "href": "/rental-orders/f5400000-0000-4000-8000-000000000002"}), "mobilizations have no route"),
    (lambda m: m["limitations"].remove("rules_unconfirmed"), "rules_unconfirmed"),
])
def test_result_semantic_errors_are_reported(mutate, expected):
    msg = example("02_order_extension_result.json")
    mutate(msg)
    check_extension_shape(msg, "order_extension_result")
    with pytest.raises(ContractError) as e:
        check_extension_result_semantics(msg)
    assert any(expected in err for err in e.value.errors), e.value.errors


def test_identity_shown_only_as_a_matching_order_reference():
    msg = example("02_order_extension_result.json")
    oid = "f5400000-0000-4000-8000-000000000002"
    msg["lines"][0]["conflicts"][0]["reference"] = {"orderId": oid, "orderNumber": "TP5-RO-02",
                                                    "href": f"/rental-orders/{oid}"}
    msg["evidence"][3]["href"] = f"/rental-orders/{oid}"
    msg["limitations"].remove("other_order_identity_withheld")
    check_extension_shape(msg, "order_extension_result")
    check_extension_result_semantics(msg)                   # R06: identity approved -> allowed


# ---------------------------------------------------------------- independent oracle (EL-S11 / EL-T30)

def test_oracle_covers_the_entry_review_negatives_and_ids_are_unique():
    o = oracle()
    ids = [c["id"] for c in o["cases"]]
    assert len(ids) == len(set(ids))
    assert set(o["entryReviewNegatives"].values()) <= set(ids)
    assert len(o["entryReviewNegatives"]) == 12


def test_oracle_c01_is_the_hand_calculated_el_s11_result():
    c01 = next(c for c in oracle()["cases"] if c["id"] == "C01")["expected"]
    conflict = c01["lines"][0]["conflicts"][0]
    assert conflict["overlap"] == {"startDate": "2027-02-10", "endDateExclusive": "2027-02-16"}
    assert conflict["days"] == 6
    assert c01["freeDays"] == {"startDate": "2027-02-01", "endDateExclusive": "2027-02-10"}
    assert c01["shortenedExtension"]["proposedLastDay"] == "2027-02-09"
    assert c01["replacements"][0]["candidates"] == ["TP5-U01R"]


def test_oracle_c01_equals_the_examples():
    c01 = next(c for c in oracle()["cases"] if c["id"] == "C01")["expected"]
    ev = example("04_order_extension_evaluation.json")
    res = example("02_order_extension_result.json")
    assert ev["outcome"] == res["outcome"] == c01["outcome"]
    assert ev["lines"][0]["conflicts"][0]["overlap"] == c01["lines"][0]["conflicts"][0]["overlap"]
    assert ev["alternatives"]["shortenedExtension"]["proposedLastDay"] == c01["shortenedExtension"]["proposedLastDay"]
    assert res["lines"][0]["lastFreeDay"] == c01["lines"][0]["lastFreeDay"]


@pytest.mark.parametrize("case", [c for c in oracle()["cases"] if "lines" in c["expected"]], ids=lambda c: c["id"])
def test_oracle_case_arithmetic_and_vocabulary(case):
    """Every hand-written expectation uses contract vocabulary and consistent date arithmetic."""
    defs = load_extension_schema()["$defs"]
    states, reasons = set(defs["state"]["enum"]), set(defs["reasonCode"]["enum"])
    conditions, checks = set(defs["condition"]["enum"]), set(defs["nextCheck"]["enum"])
    exp = case["expected"]
    assert exp["outcome"] in states
    assert set(exp["outcomeReasons"]) <= reasons
    window = exp["additionalWindow"]
    for line in exp["lines"]:
        assert line["state"] in states and set(line["reasons"]) <= reasons
        assert set(line["conditions"]) <= conditions and line["nextCheck"] in checks
        if line["state"] not in ("not_assessable",):
            assert "readiness_unverified" in line["conditions"]
        for h in line["conflicts"] + line["otherHolds"]:
            s, e = d(h["overlap"]["startDate"]), d(h["overlap"]["endDateExclusive"])
            assert (e - s).days == h["days"]
            assert d(window["startDate"]) <= s < e <= d(window["endDateExclusive"])
        if line["conflicts"]:
            first = min(d(h["overlap"]["startDate"]) for h in line["conflicts"])
            assert line["lastFreeDay"] == (first - timedelta(days=1)).isoformat()
    short = exp["shortenedExtension"]
    if short:
        first = min(d(h["overlap"]["startDate"]) for l in exp["lines"] for h in l["conflicts"])
        assert short["proposedLastDay"] == (first - timedelta(days=1)).isoformat()
        assert (d(short["proposedLastDay"]) - d(window["startDate"])).days + 1 == short["additionalDays"]
        assert set(short["conditions"]) <= conditions
    for r in exp["replacements"]:
        assert r["noneFound"] == (not r["candidates"])


# ---------------------------------------------------------------- release evidence (EL-W05-02 review §4)

def _case(case_id: str) -> dict:
    return next(c for c in oracle()["cases"] if c["id"] == case_id)


def test_expired_period_alone_is_not_release_evidence():
    """C06: a Returned order whose period has ended, with no demobilization or later deployment, stays unverified."""
    c06 = _case("C06")
    assert c06["facts"]["commitments"][0]["status"] == "Returned"
    assert "mobilizations" not in c06["facts"]
    assert c06["facts"]["commitments"][0]["derived"]["holdClass"] == "release_unverified"
    assert c06["expected"]["outcome"] == "conditional"
    line = c06["expected"]["lines"][0]
    assert line["reasons"] == ["release_not_evidenced"] and line["nextCheck"] == "confirm_unit_return"
    assert line["otherHolds"] == [{"overlap": {"startDate": "2027-02-01", "endDateExclusive": "2027-02-16"},
                                   "days": 15, "holdClass": "release_unverified"}]


@pytest.mark.parametrize("case_id,evidence", [
    ("C14", lambda m: m["status"] == "Mobilized" and m["rentalOrder"] == "TP5-RO-23"
     and d(m["mobilizationDate"]) >= d("2026-11-20")),                       # subsequent handover to this order
    ("C15", lambda m: m["status"] == "Demobilized" and m["rentalOrder"] == "TP5-RO-26"
     and d(m["demobilizationDate"]) <= d("2027-02-01")),                     # completed return of that order
])
def test_release_only_with_source_evidence(case_id, evidence):
    case = _case(case_id)
    assert case["facts"]["commitments"][0]["status"] == "Returned"
    assert case["facts"]["commitments"][0]["derived"]["holdClass"] is None   # released, not sent
    assert any(evidence(m) for m in case["facts"]["mobilizations"])
    assert case["expected"]["outcome"] == "no_conflict_found"


def test_contract_states_release_evidence_rule():
    text = (REPO_ROOT / "docs" / "P05" / "P05_Order_Extension_Contract_v1.md").read_text(encoding="utf-8")
    assert "An expired order period alone is never release evidence" in text


# ---------------------------------------------------------------- unused evidence (EL-W05-05 review §6, G-P05-08)

def test_unreferenced_evidence_is_rejected():
    """C10 shape: a candidate that was not returned (and its booking) must not appear in the public evidence."""
    msg = example("02_order_extension_result.json")
    msg["alternatives"]["replacements"][0]["candidates"] = []
    msg["alternatives"]["replacements"][0]["noneFound"] = True
    with pytest.raises(ContractError) as e:
        check_extension_result_semantics(msg)
    assert any("E5 (unit) is not referenced" in err for err in e.value.errors)
    msg["evidence"].pop()                                  # remove the unused candidate entry -> valid again
    check_extension_result_semantics(msg)
