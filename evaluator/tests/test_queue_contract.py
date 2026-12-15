"""P06 EL-W06-02: portfolio-queue v1 contract - examples pass, malformed or leaking messages are rejected, the
reviewer-function table is complete, and the independent EL-S12 / EL-T31 oracle cases are internally consistent
(hand-calculated, no engine involved; the queue rules EL-QUEUE-1.0 come in EL-W06-03)."""

import copy
import json

import pytest

from conftest import REPO_ROOT
from easylift_evaluator.contract import ContractError
from easylift_evaluator.queue_contract import (
    NEXT_CHECK_FUNCTION, QUOTE_DEGRADED, QUOTE_REASON_NEXT_CHECK, check_queue_evaluation_semantics,
    check_queue_input_semantics, check_queue_result_semantics, check_queue_shape, load_queue_schema)

CONTRACT = REPO_ROOT / "contracts" / "portfolio-queue-v1"
EXAMPLES = {
    "01_portfolio_queue_request.json": "portfolio_queue_request",
    "02_portfolio_queue_result.json": "portfolio_queue_result",
    "03_portfolio_queue_input.json": "portfolio_queue_input",
    "04_portfolio_queue_evaluation.json": "portfolio_queue_evaluation",
}


def example(name: str) -> dict:
    return json.loads((CONTRACT / "examples" / name).read_text(encoding="utf-8"))


def oracle() -> dict:
    return json.loads((CONTRACT / "fixtures" / "EL-S12_oracle_cases.json").read_text(encoding="utf-8"))


def as_evaluation(case: dict) -> dict:
    return {"kind": "portfolio_queue_evaluation", "schemaVersion": "1.0", "ruleVersion": "EL-QUEUE-1.0",
            "correlationId": case["input"]["correlationId"], **copy.deepcopy(case["expected"])}


def case(case_id: str) -> dict:
    return next(c for c in oracle()["cases"] if c["id"] == case_id)


# ---------------------------------------------------------------- schema and examples

def test_packaged_queue_schema_is_identical_to_repository_contract():
    repo = json.loads((CONTRACT / "portfolio-queue-v1.schema.json").read_text(encoding="utf-8"))
    assert load_queue_schema() == repo


@pytest.mark.parametrize("name,kind", EXAMPLES.items())
def test_examples_match_the_schema(name, kind):
    check_queue_shape(example(name), kind)


def test_example_messages_meet_the_semantic_rules():
    msg = example("03_portfolio_queue_input.json")
    check_queue_input_semantics(msg)
    check_queue_evaluation_semantics(example("04_portfolio_queue_evaluation.json"), msg)
    check_queue_result_semantics(example("02_portfolio_queue_result.json"))


def test_example_result_is_the_public_form_of_the_example_evaluation():
    ev, res = example("04_portfolio_queue_evaluation.json"), example("02_portfolio_queue_result.json")
    assert [g["findings"] for g in res["groups"]] == [g["findings"] for g in ev["groups"]]
    assert [g["decisionDate"] for g in res["groups"]] == [g["decisionDate"] for g in ev["groups"]]
    assert res["counts"] == ev["counts"] and res["completeness"] == ev["completeness"]


def test_internal_input_carries_no_identifiers_names_or_amounts():
    text = json.dumps(example("03_portfolio_queue_input.json"))
    for forbidden in ("TP6-", "number", "customer", "supplier\"", "amount", "rate", "link", "61000000-",
                      "62000000-", "quotationId", "orderId"):
        assert forbidden not in text


# ---------------------------------------------------------------- reviewer-function table (contract section 5)

def test_every_finding_next_check_has_exactly_one_reviewer_function():
    s = load_queue_schema()["$defs"]
    next_checks = s["portfolio_queue_result"]["properties"]["groups"]["items"]["properties"]["findings"][
        "items"]["properties"]["nextCheck"]["enum"]
    assert set(next_checks) == set(NEXT_CHECK_FUNCTION)


def test_every_quotation_reason_is_classified():
    s = load_queue_schema()["$defs"]
    reasons = set(s["portfolio_queue_input"]["properties"]["candidates"]["items"]["properties"]["quotation"][
        "anyOf"][0]["properties"]["plans"]["items"]["properties"]["reasonCodes"]["items"]["enum"])
    informational = {"unsupported_supply_class", "commercial_basis_unconfirmed", "material_cost_missing"}
    assert reasons == set(QUOTE_REASON_NEXT_CHECK) | QUOTE_DEGRADED | informational
    assert not (set(QUOTE_REASON_NEXT_CHECK) & (QUOTE_DEGRADED | informational))


# ---------------------------------------------------------------- independent oracle

def test_oracle_cases_are_valid_inputs_and_evaluations():
    cases = oracle()["cases"]
    assert [c["id"] for c in cases] == [f"Q{i:02d}" for i in range(1, len(cases) + 1)]
    for c in cases:
        check_queue_shape(c["input"], "portfolio_queue_input")
        check_queue_input_semantics(c["input"])
        ev = as_evaluation(c)
        check_queue_shape(ev, "portfolio_queue_evaluation")
        check_queue_evaluation_semantics(ev, c["input"])


def test_el_s12_one_quote_with_two_findings_one_group_and_the_unrelated_order_omitted():
    c = case("Q01")
    groups = {g["anchorKey"]: g for g in c["expected"]["groups"]}
    assert set(groups) == {"A1", "A3"}                      # O1 (A2) omitted
    assert [(f["code"], f["reviewerFunction"]) for f in groups["A1"]["findings"]] == [
        ("return_unconfirmed", "operations"), ("supplier_unconfirmed", "procurement")]
    assert all(f["code"] != "equipment_conflict" for f in groups["A1"]["findings"])   # not the decision plan


def test_narrow_caller_sees_the_same_quotation_group_and_nothing_derived_from_orders():
    broad, narrow = case("Q01"), case("Q02")
    q_broad = next(g for g in broad["expected"]["groups"] if g["anchorKey"] == "A1")
    assert narrow["expected"]["groups"] == [q_broad]
    assert narrow["expected"]["counts"]["groups"] == 1 and narrow["expected"]["counts"]["byReviewerFunction"][
        "finance"] == 0
    assert all(c["anchorType"] == "quotation" for c in narrow["input"]["candidates"])


def test_failed_or_bounded_reads_are_never_an_empty_portfolio():
    for cid in ("Q08", "Q09", "Q10"):
        assert case(cid)["expected"]["completeness"]["state"] == "partial"
    assert case("Q03")["expected"]["completeness"]["state"] == "no_sources_in_scope"
    assert case("Q04")["expected"]["completeness"]["state"] == "complete" and not case("Q04")["expected"]["groups"]


def test_every_case_names_its_path():
    assert {c["path"] for c in oracle()["cases"]} == {"end_to_end", "service_level_canned_quotation"}
    assert [s["id"] for s in oracle()["selectionCases"]] == [f"S{i:02d}" for i in range(1, 16)]


# ---------------------------------------------------------------- negative cases: shape

@pytest.mark.parametrize("mutate", [
    lambda m: m.update(customerId="x"),
    lambda m: m.update(pageSize=21),
    lambda m: m.update(pageToken="abc/def"),
    lambda m: m.update(schemaVersion="2.0"),
    lambda m: m["filters"].update(reviewerFunctions=["everyone"]),
    lambda m: m.update(sort="amount_desc"),
])
def test_request_rejects_unknown_or_unsafe_fields(mutate):
    msg = example("01_portfolio_queue_request.json")
    mutate(msg)
    with pytest.raises(ContractError):
        check_queue_shape(msg, "portfolio_queue_request")


@pytest.mark.parametrize("mutate", [
    lambda m: m["groups"][0]["anchor"].update(customerName="ACME"),
    lambda m: m["groups"][0].update(amount={"value": "100.00"}),
    lambda m: m["groups"][0]["findings"][0].update(text="Invoice INV-1 of 6,000 missing"),
    lambda m: m["groups"][0].update(severity=3),
    lambda m: m["groups"][0]["anchor"].update(link="https://evil.example/x"),
])
def test_result_cannot_carry_amounts_identities_free_text_or_foreign_links(mutate):
    msg = example("02_portfolio_queue_result.json")
    mutate(msg)
    with pytest.raises(ContractError):
        check_queue_shape(msg, "portfolio_queue_result")


def test_input_rejects_identifiers():
    msg = example("03_portfolio_queue_input.json")
    msg["candidates"][0]["quotationNumber"] = "TP6-QT-01"
    with pytest.raises(ContractError):
        check_queue_shape(msg, "portfolio_queue_input")


# ---------------------------------------------------------------- negative cases: semantics

def _input_error(mutate):
    msg = example("03_portfolio_queue_input.json")
    mutate(msg)
    with pytest.raises(ContractError):
        check_queue_input_semantics(msg)


def test_input_candidate_counts_must_match_the_bound():
    _input_error(lambda m: m["sources"]["quotation"].update(bound=40))
    _input_error(lambda m: m["sources"]["rental_order"].update(candidatesSent=1))
    _input_error(lambda m: m["candidates"][2].update(tieBreakRank=3))


def test_input_degraded_quotation_cannot_be_sent_as_assessed():
    _input_error(lambda m: m["candidates"][0]["quotation"].update(limitationCodes=["data_stale"]))


def test_input_not_assessed_candidate_carries_no_result():
    _input_error(lambda m: m["candidates"][1].update(assessment="not_assessed", notAssessedReason=None))
    _input_error(lambda m: m["candidates"][1].update(assessment="not_assessed",
                                                     notAssessedReason="evaluator_unavailable"))


def test_input_source_out_of_scope_has_no_candidates():
    _input_error(lambda m: m["sources"].update(rental_order={"scope": "not_in_scope", "candidatesFound": 2,
                                                             "candidatesSent": 2, "bound": 20}))


def _evaluation_error(mutate, case_id="Q01"):
    c = case(case_id)
    ev = as_evaluation(c)
    mutate(ev, c["input"])
    with pytest.raises(ContractError):
        check_queue_evaluation_semantics(ev, c["input"])


def test_evaluation_rejects_a_wrong_reviewer_function():
    _evaluation_error(lambda e, i: e["groups"][0]["findings"][0].update(reviewerFunction="sales"))


def test_evaluation_rejects_grouping_a_non_actionable_order():
    def add_o1(e, i):
        e["groups"].append({"anchorKey": "A2", "decisionDate": "2027-01-01",
                            "decisionDateBasis": "earliest_actionable_period",
                            "findings": [{"source": "order_performance", "code": "verified_gap",
                                          "nextCheck": "check_billing_record", "reviewerFunction": "finance"}]})
    _evaluation_error(add_o1)


def test_evaluation_rejects_wrong_order_counts_completeness_and_limitations():
    _evaluation_error(lambda e, i: e["groups"].reverse())
    _evaluation_error(lambda e, i: e["counts"].update(findings=4))
    _evaluation_error(lambda e, i: e["completeness"].update(state="partial"))
    _evaluation_error(lambda e, i: e.update(limitations=["rules_unconfirmed", "bound_reached"]))


def test_evaluation_rejects_a_wrong_decision_date_or_a_duplicate_finding():
    _evaluation_error(lambda e, i: e["groups"][1].update(decisionDate="2027-01-31", decisionDateBasis="valid_until"))
    _evaluation_error(lambda e, i: e["groups"][1]["findings"].append(copy.deepcopy(e["groups"][1]["findings"][1])))


def test_evaluation_rejects_findings_outside_the_filter_and_findings_of_unassessed_candidates():
    _evaluation_error(lambda e, i: e["groups"].append(
        {"anchorKey": "A1", "decisionDate": "2027-01-25", "decisionDateBasis": "service_window_start",
         "findings": [{"source": "quotation_assessment", "code": "return_unconfirmed",
                       "nextCheck": "confirm_return", "reviewerFunction": "operations"}]}), "Q15")
    _evaluation_error(lambda e, i: e["groups"].insert(0, {
        "anchorKey": "A1", "decisionDate": "2027-01-31", "decisionDateBasis": "valid_until",
        "findings": [{"source": "quotation_assessment", "code": "dates_unverified",
                      "nextCheck": "confirm_requirements", "reviewerFunction": "sales"}]}), "Q08")


def test_evaluation_rejects_a_finding_the_result_does_not_contain():
    _evaluation_error(lambda e, i: e["groups"][1]["findings"].insert(0, {
        "source": "quotation_assessment", "code": "dates_unverified", "nextCheck": "confirm_requirements",
        "reviewerFunction": "sales"}))


def _result_error(mutate):
    res = example("02_portfolio_queue_result.json")
    mutate(res)
    with pytest.raises(ContractError):
        check_queue_result_semantics(res)


def test_result_page_rules():
    _result_error(lambda r: r["page"].update(nextPageToken="abc"))
    _result_error(lambda r: r["page"].update(returned=1))
    _result_error(lambda r: r["groups"][1].update(position=3))
    _result_error(lambda r: r["groups"].reverse())
    _result_error(lambda r: r["counts"]["byReviewerFunction"].update(sales=1))


def test_result_anchor_rules():
    _result_error(lambda r: r["groups"][0]["anchor"].update(link="/quotations/62000000-0000-4000-8000-000000000002"))
    _result_error(lambda r: r["groups"][1]["anchor"].update(status="Converted"))
    _result_error(lambda r: r["groups"][0]["anchor"].update(revision=0))


def test_result_completeness_and_limitations_must_agree():
    _result_error(lambda r: r.update(limitations=[]))
    _result_error(lambda r: r["completeness"].update(notAssessed=1))
    _result_error(lambda r: r.update(limitations=["rules_unconfirmed", "source_not_in_scope"]))


# ---------------------------------------------------------------- review clarifications (EL-W06-02 review sections 5, 6)

def test_counts_always_name_their_scope_the_assessed_candidate_set():
    for c in oracle()["cases"]:
        assert c["expected"]["counts"]["basis"] == "assessed_candidate_set"
    res = example("02_portfolio_queue_result.json")
    del res["counts"]["basis"]
    with pytest.raises(ContractError):
        check_queue_shape(res, "portfolio_queue_result")


def test_bound_reached_counts_are_the_assessed_set_and_the_result_is_partial_not_a_total():
    c = case("Q18")
    src = c["input"]["sources"]["quotation"]
    assert src["candidatesFound"] == 25 and src["candidatesSent"] == 20
    assert c["expected"]["counts"]["groups"] == 20                       # not 25: never a portfolio total
    assert c["expected"]["completeness"] == {"state": "partial", "candidatesAssessed": 20, "notAssessed": 0,
                                             "boundReached": True, "sourcesNotInScope": []}
    assert "bound_reached" in c["expected"]["limitations"]


def test_bound_reached_paging_neither_skips_nor_repeats_within_the_evaluated_set():
    groups = case("Q18")["expected"]["groups"]
    pages = [groups[i:i + 7] for i in range(0, len(groups), 7)]
    assert [len(p) for p in pages] == [7, 7, 6]
    seen = [g["anchorKey"] for p in pages for g in p]
    assert len(seen) == len(set(seen)) == 20
    keys = [(g["decisionDate"], int(g["anchorKey"][1:])) for g in groups]
    assert keys == sorted(keys)                                            # same-day tie: lower rank first


def test_token_binding_cases_are_defined_for_the_api_tests():
    sel = {s["id"]: s["expect"] for s in oracle()["selectionCases"]}
    assert "other user" in sel["S09"] and "filters" in sel["S10"] and "permission" in sel["S11"]
    assert "modified" in sel["S12"] and "skipped" in sel["S13"]


# ---------------------------------------------------------------- EL-W06-05 review: findings only from the decision plan

def _q01_with_first_quote_finding(finding: dict, sales: int, operations: int) -> tuple[dict, dict]:
    c = case("Q01")
    ev = as_evaluation(c)
    q_group = next(g for g in ev["groups"] if g["anchorKey"] == "A1")
    q_group["findings"][0] = finding                                     # was return_unconfirmed (operations)
    ev["counts"]["byReviewerFunction"].update(sales=sales, operations=operations)
    return ev, c["input"]


def test_reason_found_only_in_an_unselected_plan_is_rejected():
    # Q1: decision plan P2 (next action confirm_return); equipment_conflict exists only in P1 (not selected).
    ev, msg = _q01_with_first_quote_finding({"source": "quotation_assessment", "code": "equipment_conflict",
                                             "nextCheck": "review_alternatives", "reviewerFunction": "sales"}, 1, 0)
    with pytest.raises(ContractError) as err:
        check_queue_evaluation_semantics(ev, msg)
    assert any("decision plan P2" in e for e in err.value.errors)


def test_summary_finding_outside_its_case_is_rejected():
    ev, msg = _q01_with_first_quote_finding({"source": "quotation_assessment", "code": "no_feasible_plan",
                                             "nextCheck": "review_alternatives", "reviewerFunction": "sales"}, 1, 0)
    with pytest.raises(ContractError) as err:
        check_queue_evaluation_semantics(ev, msg)
    assert any("summary finding no_feasible_plan" in e for e in err.value.errors)


def test_all_plans_and_summary_cases_are_still_accepted():
    for cid in ("Q11", "Q12"):                                           # every plan infeasible / summary finding
        c = case(cid)
        check_queue_evaluation_semantics(as_evaluation(c), c["input"])
