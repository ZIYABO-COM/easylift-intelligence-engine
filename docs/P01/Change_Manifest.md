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
| `integration/db/postgres/01_test_fixtures.sql` | test | Synthetic TST data for the disposable DB `easylift_intel_test` (guarded) | ✅ Step 2 |
| `integration/db/postgres/02_reader_role.sql` | adapter/query | SELECT-only role `easylift_intel_reader` on 7 tables; password placeholder | ✅ Step 2 |
| `integration/db/postgres/03_readonly_proof.sql` | test | EL-T16 denied-write proof (run as the reader) | ✅ Step 2 |
| `integration/dotnet/EasyLift.Application/Features/Intelligence/Common/IntelligenceReadModels.cs` | adapter/query | Read-only snapshots (quotation, lines, equipment, orders, mobilizations) | ✅ Step 2 |
| `integration/dotnet/EasyLift.Application/Features/Intelligence/Common/IIntelligenceReadStore.cs` | adapter/query | Narrow read interface, no Save | ✅ Step 2 |
| `integration/dotnet/EasyLift.Infrastructure/Intelligence/IntelligenceReadDbContext.cs` | adapter/query | Separate read-only EF context, own connection, no tracking, Save blocked | ✅ Step 2 |
| `integration/dotnet/EasyLift.Infrastructure/Intelligence/IntelligenceReadStore.cs` | adapter/query | Read queries (soft-delete aware, UTC dates) | ✅ Step 2 |
| `integration/dotnet/EasyLift.Infrastructure/Intelligence/IntelligenceServiceCollectionExtensions.cs` | new host integration | Registration; refuses to start without the reader connection or with the main ERP connection | ✅ Step 2 |
| `integration/dotnet/EasyLift.Intelligence.Tests/*` | test | Read store + start-up safety tests (11); run directly, not added to `EasyLift.sln` | ✅ Step 2 |
| `integration/dotnet/…` (query, controller, validator) | new host integration | Preview query, endpoint, response validator | ⏳ Steps 3–4 |
| `integration/react/…` (planned) | isolated UI | Rental Decision panel | ⏳ Step 5 |

## B. Existing EasyLift files to touch (private clone only; minimal, additive)

| Existing file | Planned change | Change class | Status |
|---|---|---|---|
| `EasyLift.API/Program.cs` | One block before `// ── MediatR`: call `AddIntelligenceReadAccess(...)` only when `Intelligence:Enabled` is true (off by default) | config/flag | ✅ Step 2 (read access only) |
| `EasyLift.Application/Common/Permissions/PermissionCatalog.cs` | Add `Intelligence.QuotationPreview.View` | config/flag | ⏳ Step 3 |
| `EasyLift.Application/Common/Permissions/EndpointPermissionMap.cs` | Map the new endpoint to that key (never `"*"`) | config/flag | ⏳ Step 3 |
| `src/pages/quotations/QuotationDetailPage.tsx` | Render the panel when feature + permission allow | isolated UI | ⏳ Step 5 |
| `appsettings.json` | `Intelligence` section, empty secrets | config/flag | ⏳ Step 3 |

**Sync rule:** the files in `integration/dotnet/` are the source of truth. They are copied into the private clone (`EasyLift-Server/…`, same relative paths); they are never edited only in the clone.

**Configuration (not committed):** `Intelligence:Enabled` (default off) and `ConnectionStrings:IntelligenceReader` (reader login), set by environment variables only.

**Protected ERP changes:** none. No quotation, order, allocation, mobilization, invoice or payroll handler is modified.