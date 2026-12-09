"""P04 EL-W04-03: the private order-performance route (same token rule; quotation route unchanged)."""

import json
from pathlib import Path

import pytest
from fastapi.testclient import TestClient

from easylift_evaluator.service import app

URL = "/internal/v1/order-performance:evaluate"
TOKEN = "test-only-token"
EXAMPLES = Path(__file__).resolve().parents[2] / "contracts" / "order-performance-v1" / "examples"


def load(name: str) -> dict:
    return json.loads((EXAMPLES / name).read_text(encoding="utf-8"))


@pytest.fixture
def client(monkeypatch):
    monkeypatch.setenv("EVALUATOR_SERVICE_TOKEN", TOKEN)
    return TestClient(app)


def test_order_route_needs_the_token(client):
    assert client.post(URL, json=load("03_order_performance_input.json")).status_code == 401


def test_order_route_refuses_everything_without_a_configured_token(monkeypatch):
    monkeypatch.delenv("EVALUATOR_SERVICE_TOKEN", raising=False)
    r = TestClient(app).post(URL, json=load("03_order_performance_input.json"), headers={"X-Service-Token": ""})
    assert r.status_code == 401


def test_order_route_returns_the_example_evaluation(client):
    r = client.post(URL, json=load("03_order_performance_input.json"), headers={"X-Service-Token": TOKEN})
    assert r.status_code == 200
    assert r.json() == load("04_order_performance_evaluation.json")
    assert r.headers["cache-control"] == "no-store"


def test_order_route_rejects_a_quotation_message(client):
    quotation = json.loads((EXAMPLES.parents[1] / "v1" / "examples" / "03_internal_input.json").read_text(encoding="utf-8"))
    r = client.post(URL, json=quotation, headers={"X-Service-Token": TOKEN})
    assert r.status_code == 400 and r.json()["code"] == "invalid_request"


def test_order_route_rejects_unknown_fields(client):
    msg = load("03_order_performance_input.json")
    msg["customerName"] = "not allowed"
    r = client.post(URL, json=msg, headers={"X-Service-Token": TOKEN})
    assert r.status_code == 400


def test_quotation_route_still_rejects_an_order_message(client):
    r = client.post("/internal/v1/quotation-assessments:evaluate", json=load("03_order_performance_input.json"),
                    headers={"X-Service-Token": TOKEN})
    assert r.status_code == 400
