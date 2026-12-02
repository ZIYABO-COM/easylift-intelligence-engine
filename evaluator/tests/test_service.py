"""Private service: token required (fail closed), contract enforced at the HTTP boundary."""

import pytest
from fastapi.testclient import TestClient

from easylift_evaluator.service import app

URL = "/internal/v1/quotation-assessments:evaluate"
TOKEN = "test-only-token"


@pytest.fixture
def client(monkeypatch):
    monkeypatch.setenv("EVALUATOR_SERVICE_TOKEN", TOKEN)
    return TestClient(app)


def test_health_is_available(client):
    body = client.get("/health").json()
    assert body["status"] == "ok" and body["schemaVersion"] == "1.0"


def test_missing_token_is_rejected(client, example_input):
    r = client.post(URL, json=example_input)
    assert r.status_code == 401 and r.json()["code"] == "unauthenticated"


def test_wrong_token_is_rejected(client, example_input):
    r = client.post(URL, json=example_input, headers={"X-Service-Token": "wrong"})
    assert r.status_code == 401


def test_service_refuses_everything_when_no_token_is_configured(monkeypatch, example_input):
    monkeypatch.delenv("EVALUATOR_SERVICE_TOKEN", raising=False)
    r = TestClient(app).post(URL, json=example_input, headers={"X-Service-Token": ""})
    assert r.status_code == 401


def test_valid_call_returns_example_result(client, example_input, example_result):
    r = client.post(URL, json=example_input, headers={"X-Service-Token": TOKEN})
    assert r.status_code == 200
    assert r.json() == example_result
    assert r.headers["cache-control"] == "no-store"


def test_invalid_input_returns_problem_400(client, example_input):
    example_input["unexpected"] = 1
    r = client.post(URL, json=example_input, headers={"X-Service-Token": TOKEN})
    assert r.status_code == 400
    body = r.json()
    assert body["kind"] == "problem" and body["code"] == "invalid_request"
    assert body["correlationId"] == example_input["correlationId"]


def test_non_json_body_returns_400(client):
    r = client.post(URL, content=b"not json", headers={"X-Service-Token": TOKEN, "Content-Type": "application/json"})
    assert r.status_code == 400


def test_oversized_body_returns_400(client):
    r = client.post(URL, content=b"{" + b" " * (300 * 1024) + b"}", headers={"X-Service-Token": TOKEN})
    assert r.status_code == 400


def test_no_public_api_docs_are_exposed(client):
    assert client.get("/docs").status_code == 404
    assert client.get("/openapi.json").status_code == 404