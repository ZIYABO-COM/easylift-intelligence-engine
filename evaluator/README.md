# EasyLift Intelligence — Evaluator (P01 step 1)

A private, deterministic Python service. It receives scoped facts from the EasyLift .NET API and
returns an owned-fleet coverage result (`feasible`, `conditional`, `insufficient_evidence`, `infeasible`).

**It never touches EasyLift:** no database driver, no ERP credentials, no outbound calls, no stored results.
It can be built, tested and run **without starting EasyLift** (Feeder 07, gate G-PLUGIN-01).

## Layout

| Path | What it is |
|---|---|
| `src/easylift_evaluator/engine.py` | The pure calculation (rule version `EL-QUOTE-1.0`) |
| `src/easylift_evaluator/contract.py` | Schema (shape) checks + semantic (cross-record) checks |
| `src/easylift_evaluator/service.py` | Private HTTP endpoint `POST /internal/v1/quotation-assessments:evaluate` and `GET /health` |
| `src/easylift_evaluator/schema/` | Packaged copy of `contracts/v1/assessment-v1.schema.json` (a test keeps them identical) |
| `tests/` | Contract, engine, service and independence tests |

## Setup and test (Windows PowerShell)

```powershell
cd evaluator
py -m venv .venv   # Python 3.12 or newer
.\.venv\Scripts\Activate.ps1
pip install -e ".[test]"
pytest -v
```

## Run the service locally

```powershell
$env:EVALUATOR_SERVICE_TOKEN = "<choose-a-local-token>"
uvicorn easylift_evaluator.service:app --host 127.0.0.1 --port 8090
```

- `GET http://127.0.0.1:8090/health` shows the engine, schema and rule versions.
- Every evaluate call needs the header `X-Service-Token`. With no token configured, every call is refused (fail closed).
- Bind to `127.0.0.1` only. Never expose this service to browsers.

## Rules applied (from P00, approved to proceed)

- Half-open intervals; a booking ending at a time does not overlap a rental starting at that time (no 1-day buffer).
- One physical unit (`supplyKey`) counts at most once per time segment, even across requirements.
- Gate `pending` → conditional; gate `unknown` or unknown release window → insufficient evidence; gate `blocked` or booking conflict → verified constraint.
- Quantity 3 with one identified unit → 1 verified, 2 still required.
- No service window → insufficient evidence (`ValidUntil` is never used as a rental window).
- Owned-only previews have no economics (`state: unavailable`).