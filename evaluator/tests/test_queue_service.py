"""P06 EL-W06-03: the private portfolio-queue route (same token rule; quotation, order and extension routes unchanged)."""

import json
from pathlib import Path

import pytest
from fastapi.testclient import TestClient

from easylift_evaluator.service import app

URL = "/internal/v1/portfolio-queue:evaluate"
TOKEN = "test-only-token"
CONTRACTS = Path(__file__).resolve().parents[2] / "contracts"
EXAMPLES = CONTRACTS / "portfolio-queue-v1" / "examples"


def load(name: str) -> dict:
    return json.loads((EXAMPLES / name).read_text(encoding="utf-8"))


@pytest.fixture
def client(monkeypatch):
    monkeypatch.setenv("EVALUATOR_SERVICE_TOKEN", TOKEN)
    return TestClient(app)


def test_queue_route_needs_the_token(client):
    assert client.post(URL, json=load("03_portfolio_queue_input.json")).status_code == 401


def test_queue_route_refuses_everything_without_a_configured_token(monkeypatch):
    monkeypatch.delenv("EVALUATOR_SERVICE_TOKEN", raising=False)
    r = TestClient(app).post(URL, json=load("03_portfolio_queue_input.json"), headers={"X-Service-Token": ""})
    assert r.status_code == 401


def test_queue_route_returns_the_example_evaluation(client):
    r = client.post(URL, json=load("03_portfolio_queue_input.json"), headers={"X-Service-Token": TOKEN})
    assert r.status_code == 200
    assert r.json() == load("04_portfolio_queue_evaluation.json")
    assert r.headers["cache-control"] == "no-store"


@pytest.mark.parametrize("other", [
    CONTRACTS / "v1" / "examples" / "03_internal_input.json",
    CONTRACTS / "order-performance-v1" / "examples" / "03_order_performance_input.json",
    CONTRACTS / "order-extension-v1" / "examples" / "03_order_extension_input.json",
])
def test_queue_route_rejects_other_contracts(client, other):
    r = client.post(URL, json=json.loads(other.read_text(encoding="utf-8")), headers={"X-Service-Token": TOKEN})
    assert r.status_code == 400 and r.json()["code"] == "invalid_request"


def test_queue_route_rejects_identifiers_and_bad_semantics(client):
    msg = load("03_portfolio_queue_input.json")
    msg["candidates"][0]["quotationNumber"] = "TP6-QT-01"
    assert client.post(URL, json=msg, headers={"X-Service-Token": TOKEN}).status_code == 400
    msg = load("03_portfolio_queue_input.json")
    msg["sources"]["quotation"]["candidatesSent"] = 2
    r = client.post(URL, json=msg, headers={"X-Service-Token": TOKEN})
    assert r.status_code == 400 and "candidatesSent" in r.json()["message"]


def test_other_routes_still_answer(client):
    for path, rel in (("/internal/v1/quotation-assessments:evaluate", "v1/examples/03_internal_input.json"),
                      ("/internal/v1/order-performance:evaluate", "order-performance-v1/examples/03_order_performance_input.json"),
                      ("/internal/v1/order-extension:evaluate", "order-extension-v1/examples/03_order_extension_input.json")):
        body = json.loads((CONTRACTS / rel).read_text(encoding="utf-8"))
        assert client.post(path, json=body, headers={"X-Service-Token": TOKEN}).status_code == 200
