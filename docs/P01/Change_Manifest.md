# P01 — Intelligence change manifest (Feeder 07 §3)

Every intelligence-owned file, and every change to an existing EasyLift file, is listed here so it can be
extracted and re-integrated into a newer EasyLift release without copying the cloned ERP.

**EasyLift reference:** `feature/nabeela-net10-testing` @ `273a07b0d07cfd2f168c6cbc664336137bf72612`

## A. Intelligence-owned files (public repository `ZIYABO-COM/easylift-intelligence-engine`)

| Path | Change class | Reason | Status |
|---|---|---|---|
| `contracts/v1/assessment-v1.schema.json` | contract | v1 message contract (copied unchanged from FDE pack) | ✅ Step 1 |
| `contracts/v1/examples/01–04 *.json` | contract | Bundled contract examples (unchanged) | ✅ Step 1 |
| `evaluator/pyproject.toml` | evaluator | Independent Python package; no DB drivers | ✅ Step 1 |
| `evaluator/src/easylift_evaluator/__init__.py` | evaluator | Engine, schema and rule versions | ✅ Step 1 |
| `evaluator/src/easylift_evaluator/contract.py` | evaluator | Shape + semantic contract checks | ✅ Step 1 |
| `evaluator/src/easylift_evaluator/engine.py` | evaluator | Deterministic owned-fleet coverage (`EL-QUOTE-1.0`) | ✅ Step 1 |
| `evaluator/src/easylift_evaluator/service.py` | evaluator | Private HTTP endpoint, service token, fail closed | ✅ Step 1 |
| `evaluator/src/easylift_evaluator/schema/assessment-v1.schema.json` | evaluator | Packaged schema copy (test keeps it identical) | ✅ Step 1 |
| `evaluator/tests/*` | test | Contract, engine, service, independence tests | ✅ Step 1 |
| `evaluator/README.md` | docs | How to build, test and run | ✅ Step 1 |
| `integration/dotnet/…` (planned) | adapter/query, new host integration | Read store, query, controller, validator | ⏳ Steps 2–4 |
| `integration/react/…` (planned) | isolated UI | Rental Decision panel | ⏳ Step 5 |
| `integration/db/…` (planned) | adapter/query | SELECT-only reader role scripts (local DBs) | ⏳ Step 2 |

## B. Existing EasyLift files to touch (private clone only; minimal, additive)

| Existing file | Planned change | Change class | Status |
|---|---|---|---|
| `EasyLift.API/Program.cs` | Register intelligence services only when `Intelligence:Enabled` | config/flag | ⏳ Step 3 |
| `EasyLift.Application/Common/Permissions/PermissionCatalog.cs` | Add `Intelligence.QuotationPreview.View` | config/flag | ⏳ Step 3 |
| `EasyLift.Application/Common/Permissions/EndpointPermissionMap.cs` | Map the new endpoint to that key (never `"*"`) | config/flag | ⏳ Step 3 |
| `src/pages/quotations/QuotationDetailPage.tsx` | Render the panel when feature + permission allow | isolated UI | ⏳ Step 5 |
| `appsettings.json` | `Intelligence` section, empty secrets | config/flag | ⏳ Step 3 |

**Protected ERP changes:** none. No quotation, order, allocation, mobilization, invoice or payroll handler is modified.