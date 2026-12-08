"""P04 EL-W04-02: order-performance v1 contract — the 4 examples pass; malformed messages are rejected."""

import copy
import json

import pytest

from conftest import REPO_ROOT
from easylift_evaluator.contract import ContractError
from easylift_evaluator.order_contract import check_order_input_semantics, check_order_shape, load_order_schema

ORDER_CONTRACT = REPO_ROOT / "contracts" / "order-performance-v1"
EXAMPLES = {
    "01_order_performance_request.json": "order_performance_request",
    "02_order_performance_result.json": "order_performance_result",
    "03_order_performance_input.json": "order_performance_input",
    "04_order_performance_evaluation.json": "order_performance_evaluation",
}


def example(name: str) -> dict:
    return json.loads((ORDER_CONTRACT / "examples" / name).read_text(encoding="utf-8"))


def test_packaged_order_schema_is_identical_to_repository_contract():
    repo = json.loads((ORDER_CONTRACT / "order-performance-v1.schema.json").read_text(encoding="utf-8"))
    assert load_order_schema() == repo


@pytest.mark.parametrize("name,kind", EXAMPLES.items())
def test_examples_match_their_definition(name, kind):
    check_order_shape(example(name), kind)


def test_example_input_passes_semantic_checks():
    check_order_input_semantics(example("03_order_performance_input.json"))


def test_quotation_contract_is_not_an_order_message():
    quotation_request = {"kind": "quotation_assessment_request", "schemaVersion": "1.0", "expectedRevision": 0}
    with pytest.raises(ContractError):
        check_order_shape(quotation_request, "order_performance_request")


@pytest.mark.parametrize("mutate", [
    lambda m: m.update(schemaVersion="2.0"),
    lambda m: m.update(expectedStamp="2027-01-01T00:00:00"),           # no Z: not UTC
    lambda m: m.update(unitRate="30000"),                               # no rates or overrides accepted
    lambda m: m["window"].update(startDate="01/01/2027"),
])
def test_bad_requests_are_rejected(mutate):
    msg = example("01_order_performance_request.json")
    mutate(msg)
    with pytest.raises(ContractError):
        check_order_shape(msg, "order_performance_request")


@pytest.mark.parametrize("mutate", [
    lambda m: m["segments"][0].update(state="not_due"),                 # old name: not a contract state
    lambda m: m["segments"][0].update(state="covered"),
    lambda m: m["segments"][0]["reasonCodes"].append("text_match"),
    lambda m: m.update(ruleVersion="EL-QUOTE-1.0"),
    lambda m: m["quantification"].update(reason="guessed"),
    lambda m: m["segments"][0].update(note="free text is not allowed"),
])
def test_bad_evaluations_are_rejected(mutate):
    msg = example("04_order_performance_evaluation.json")
    mutate(msg)
    with pytest.raises(ContractError):
        check_order_shape(msg, "order_performance_evaluation")


@pytest.mark.parametrize("mutate", [
    lambda m: m["evidence"][0].update(href="https://example.com/x"),     # only permitted EasyLift routes
    lambda m: m["evidence"][0].update(href="/mobilizations/43000000-0000-4000-8000-000000000001"),
    lambda m: m["order"].update(termsBasis="historical_terms"),
    lambda m: m["billingSummary"]["counts"].pop("verified_gap"),
    lambda m: m.update(limitations=["customer_approved_schedule"]),
])
def test_bad_results_are_rejected(mutate):
    msg = example("02_order_performance_result.json")
    mutate(msg)
    with pytest.raises(ContractError):
        check_order_shape(msg, "order_performance_result")


@pytest.mark.parametrize("mutate,expected", [
    (lambda m: m["obligations"][0]["evidenceKeys"].append("ev-99"), "unknown evidence ev-99"),
    (lambda m: m["work"][0].update(deploymentKey="dep-9"), "unknown deployment dep-9"),
    (lambda m: m["invoices"][0].update(sourceMatch="work:work-9", pathType="timesheet", obligationCopies=[]), "unknown work work-9"),
    (lambda m: m["invoices"][0].update(obligationCopies=["obl-9"]), "unknown obligation obl-9"),
    (lambda m: m["invoices"][0].update(pathType="timesheet"), "cannot match the order directly"),
    (lambda m: m["obligations"][0]["segments"].append({"startDate": "2027-01-15", "endDateExclusive": "2027-01-20"}), "overlapping segments"),
    (lambda m: m["obligations"][0]["segments"][0].update(endDateExclusive="2027-03-01"), "outside the window"),
    (lambda m: m["deployments"].append(copy.deepcopy(m["deployments"][0])), "duplicate deploymentKey"),
])
def test_input_semantic_errors_are_reported(mutate, expected):
    msg = example("03_order_performance_input.json")
    mutate(msg)
    check_order_shape(msg, "order_performance_input")          # still the right shape ...
    with pytest.raises(ContractError) as e:
        check_order_input_semantics(msg)                       # ... but semantically wrong
    assert any(expected in err for err in e.value.errors)
