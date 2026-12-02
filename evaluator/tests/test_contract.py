"""EL-T03: both schema boundaries accept the 4 bundled examples and reject bad messages."""

import json

import pytest

from conftest import CONTRACTS, EXAMPLES, REPO_ROOT, load_example
from easylift_evaluator.contract import ContractError, check_input_semantics, check_shape, load_schema

KINDS = {
    "01_quotation_request.json": "quotation_assessment_request",
    "02_quotation_response.json": "assessment_result",
    "03_internal_input.json": "evaluation_input",
    "04_internal_result.json": "evaluation_result",
}


def test_packaged_schema_is_identical_to_repository_contract():
    assert load_schema() == json.loads((CONTRACTS / "assessment-v1.schema.json").read_text(encoding="utf-8"))


def test_repository_contract_is_identical_to_fde_pack_copy():
    pack = REPO_ROOT / "docs" / "EasyLift_Intelligence_FDE_Delivery_Pack_v1_0" / "03_Architecture"
    if not pack.exists():
        pytest.skip("FDE pack not present in this checkout")
    assert json.loads((pack / "contracts" / "assessment-v1.schema.json").read_text(encoding="utf-8")) == \
        json.loads((CONTRACTS / "assessment-v1.schema.json").read_text(encoding="utf-8"))
    for name in KINDS:
        assert json.loads((pack / "examples" / name).read_text(encoding="utf-8")) == load_example(name)


@pytest.mark.parametrize("name,kind", KINDS.items())
def test_all_four_examples_validate(name, kind):
    check_shape(load_example(name), kind)


def test_example_input_passes_semantic_checks(example_input):
    check_input_semantics(example_input)


def _expect_reject(message, kind="evaluation_input"):
    with pytest.raises(ContractError):
        check_shape(message, kind)
        check_input_semantics(message)


def test_rejects_unknown_field(example_input):
    example_input["unexpected"] = True
    _expect_reject(example_input)


def test_rejects_incompatible_schema_version(example_input):
    example_input["schemaVersion"] = "2.0"
    _expect_reject(example_input)


def test_rejects_unsupported_rule_version(example_input):
    example_input["policy"]["ruleVersion"] = "EL-QUOTE-9.9"
    _expect_reject(example_input)


@pytest.mark.parametrize("bad", ["2026-13-01T00:00:00Z", "2026-12-01T25:00:00Z", "not-a-dateZ", "2026-12-01T00:00:00+04:00"])
def test_rejects_malformed_dates(example_input, bad):
    example_input["serviceWindow"]["interval"]["startUtc"] = bad
    _expect_reject(example_input)


def test_rejects_arbitrary_url_in_result(example_result):
    example_result["plans"][0]["reasons"][0]["href"] = "https://evil.example.com"
    _expect_reject(example_result, "evaluation_result")


def test_rejects_free_text_in_internal_result(example_result):
    example_result["plans"][0]["reasons"][0]["text"] = "Unrestricted narrative"
    _expect_reject(example_result, "evaluation_result")


def test_rejects_unknown_evidence_reference(example_input):
    example_input["candidatePlans"][0]["coverageClaims"][0]["evidenceIds"].append("e-ghost")
    _expect_reject(example_input)


def test_rejects_start_not_before_end(example_input):
    example_input["serviceWindow"]["interval"]["endUtcExclusive"] = example_input["serviceWindow"]["interval"]["startUtc"]
    _expect_reject(example_input)


def test_rejects_duplicate_plan_key(example_input):
    example_input["candidatePlans"][1]["planKey"] = example_input["candidatePlans"][0]["planKey"]
    _expect_reject(example_input)


def test_rejects_claim_for_unknown_requirement(example_input):
    example_input["candidatePlans"][0]["coverageClaims"][0]["requirementKey"] = "line-99"
    _expect_reject(example_input)


def test_rejects_same_unit_with_different_capacity(example_input):
    claim = json.loads(json.dumps(example_input["candidatePlans"][0]["coverageClaims"][0]))
    claim["capacityUnits"] = 2
    example_input["requirements"].append({"requirementKey": "line-2", "requiredUnits": 1, "evidenceIds": ["e-req"]})
    claim["requirementKey"] = "line-2"
    example_input["candidatePlans"][0]["coverageClaims"].append(claim)
    _expect_reject(example_input)


def test_examples_folder_has_exactly_the_four_contract_examples():
    assert sorted(p.name for p in EXAMPLES.glob("*.json")) == sorted(KINDS)