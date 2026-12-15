"""Private HTTP service for the evaluator.

Only the EasyLift .NET API calls this. It must never be exposed to browsers.

Security (fail closed):
- Every evaluate call needs the header `X-Service-Token`, matching the
  environment variable EVALUATOR_SERVICE_TOKEN.
- If EVALUATOR_SERVICE_TOKEN is not set, every evaluate call is refused.

Run:  uvicorn easylift_evaluator.service:app --host 127.0.0.1 --port 8090
"""

from __future__ import annotations

import hmac
import json
import os
import uuid
from typing import Any

from fastapi import FastAPI, Request
from fastapi.responses import JSONResponse

from . import ENGINE_VERSION, SCHEMA_VERSION, SUPPORTED_RULE_VERSIONS
from .contract import ContractError, check_input_semantics, check_result_semantics, check_shape
from .engine import evaluate
from .order_contract import check_order_evaluation_semantics, check_order_input_semantics, check_order_shape
from .order_engine import evaluate_order
from .extension_contract import (check_extension_evaluation_semantics, check_extension_input_semantics,
                                 check_extension_shape)
from .extension_engine import evaluate_extension
from .queue_contract import check_queue_evaluation_semantics, check_queue_input_semantics, check_queue_shape
from .queue_engine import evaluate_queue

MAX_BODY_BYTES = 256 * 1024  # bounded request size

app = FastAPI(title="EasyLift Intelligence Evaluator", version=ENGINE_VERSION,
              docs_url=None, redoc_url=None, openapi_url=None)


def _problem(status: int, code: str, message: str, correlation_id: str | None = None) -> JSONResponse:
    try:
        cid = str(uuid.UUID(str(correlation_id)))
    except (ValueError, TypeError):
        cid = "00000000-0000-0000-0000-000000000000"
    body = {"kind": "problem", "schemaVersion": SCHEMA_VERSION, "correlationId": cid, "code": code, "message": message}
    return JSONResponse(status_code=status, content=body, headers={"Cache-Control": "no-store"})


def _token_ok(request: Request) -> bool:
    expected = os.environ.get("EVALUATOR_SERVICE_TOKEN", "")
    given = request.headers.get("X-Service-Token", "")
    return bool(expected) and hmac.compare_digest(expected.encode(), given.encode())


@app.get("/health")
def health() -> dict[str, Any]:
    return {"status": "ok", "engineVersion": ENGINE_VERSION, "schemaVersion": SCHEMA_VERSION,
            "ruleVersions": sorted(SUPPORTED_RULE_VERSIONS)}


async def _read_json(request: Request) -> tuple[Any, JSONResponse | None]:
    if not _token_ok(request):
        return None, _problem(401, "unauthenticated", "Service token missing or invalid.")
    raw = await request.body()
    if len(raw) > MAX_BODY_BYTES:
        return None, _problem(400, "invalid_request", "Request body too large.")
    try:
        return json.loads(raw), None
    except (json.JSONDecodeError, UnicodeDecodeError):
        return None, _problem(400, "invalid_request", "Body is not valid JSON.")


@app.post("/internal/v1/quotation-assessments:evaluate")
async def evaluate_endpoint(request: Request) -> JSONResponse:
    message, problem = await _read_json(request)
    if problem is not None:
        return problem

    correlation_id = message.get("correlationId") if isinstance(message, dict) else None
    try:
        check_shape(message, "evaluation_input")
        check_input_semantics(message)
    except ContractError as exc:
        return _problem(400, "invalid_request", "; ".join(exc.errors)[:2000], correlation_id)

    try:
        result = evaluate(message)
        check_shape(result, "evaluation_result")      # our own output must obey the contract
        check_result_semantics(result, message)
    except ContractError:
        return _problem(503, "temporarily_unavailable", "Evaluator produced an invalid result.", correlation_id)

    return JSONResponse(status_code=200, content=result, headers={"Cache-Control": "no-store"})


# P04 (EL-W04-03): order performance. Separate route and contract; the quotation route above is unchanged.
@app.post("/internal/v1/order-performance:evaluate")
async def evaluate_order_endpoint(request: Request) -> JSONResponse:
    message, problem = await _read_json(request)
    if problem is not None:
        return problem

    correlation_id = message.get("correlationId") if isinstance(message, dict) else None
    try:
        check_order_shape(message, "order_performance_input")
        check_order_input_semantics(message)
    except ContractError as exc:
        return _problem(400, "invalid_request", "; ".join(exc.errors)[:2000], correlation_id)

    try:
        result = evaluate_order(message)
        check_order_shape(result, "order_performance_evaluation")   # our own output must obey the contract
        check_order_evaluation_semantics(result, message)
    except ContractError:
        return _problem(503, "temporarily_unavailable", "Evaluator produced an invalid result.", correlation_id)

    return JSONResponse(status_code=200, content=result, headers={"Cache-Control": "no-store"})


# P05 (EL-W05-03): order extension. Separate route and contract; the quotation and order routes above are unchanged.
@app.post("/internal/v1/order-extension:evaluate")
async def evaluate_extension_endpoint(request: Request) -> JSONResponse:
    message, problem = await _read_json(request)
    if problem is not None:
        return problem

    correlation_id = message.get("correlationId") if isinstance(message, dict) else None
    try:
        check_extension_shape(message, "order_extension_input")
        check_extension_input_semantics(message)
    except ContractError as exc:
        return _problem(400, "invalid_request", "; ".join(exc.errors)[:2000], correlation_id)

    try:
        result = evaluate_extension(message)
        check_extension_shape(result, "order_extension_evaluation")   # our own output must obey the contract
        check_extension_evaluation_semantics(result, message)
    except ContractError:
        return _problem(503, "temporarily_unavailable", "Evaluator produced an invalid result.", correlation_id)

    return JSONResponse(status_code=200, content=result, headers={"Cache-Control": "no-store"})


# P06 (EL-W06-03): portfolio review queue. Separate route and contract; the quotation, order and extension routes above
# are unchanged.
@app.post("/internal/v1/portfolio-queue:evaluate")
async def evaluate_queue_endpoint(request: Request) -> JSONResponse:
    message, problem = await _read_json(request)
    if problem is not None:
        return problem

    correlation_id = message.get("correlationId") if isinstance(message, dict) else None
    try:
        check_queue_shape(message, "portfolio_queue_input")
        check_queue_input_semantics(message)
    except ContractError as exc:
        return _problem(400, "invalid_request", "; ".join(exc.errors)[:2000], correlation_id)

    try:
        result = evaluate_queue(message)
        check_queue_shape(result, "portfolio_queue_evaluation")   # our own output must obey the contract
        check_queue_evaluation_semantics(result, message)
    except ContractError:
        return _problem(503, "temporarily_unavailable", "Evaluator produced an invalid result.", correlation_id)

    return JSONResponse(status_code=200, content=result, headers={"Cache-Control": "no-store"})
