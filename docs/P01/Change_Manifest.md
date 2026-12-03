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
| `integration/dotnet/EasyLift.Application/Features/Intelligence/Contracts/AssessmentContracts.cs` | contract | C# shapes of the v1 messages + intelligence-only JSON settings | ✅ Step 3 |
| `integration/dotnet/EasyLift.Application/Features/Intelligence/Quotations/OwnedFleetProjectionBuilder.cs` | adapter/query | P00 business rules: EasyLift facts -> evaluator input; evidence labels and permitted links | ✅ Step 3 |
| `integration/dotnet/EasyLift.Application/Features/Intelligence/Quotations/QuotationPreviewService.cs` | new host integration | Request checks, 404/409/400/503, read, evaluate, echo check | ✅ Step 3 |
| `integration/dotnet/EasyLift.Application/Features/Intelligence/Quotations/AssessmentResultMapper.cs` | new host integration | Public answer; fixed .NET text templates | ✅ Step 3 |
| `integration/dotnet/EasyLift.Application/Features/Intelligence/Quotations/IIntelligenceEvaluatorClient.cs` | adapter/query | Evaluator call interface | ✅ Step 3 |
| `integration/dotnet/EasyLift.Infrastructure/Intelligence/EvaluatorHttpClient.cs` | adapter/query | Private evaluator call: service token, timeout, size limit | ✅ Step 3 |
| `integration/dotnet/EasyLift.Infrastructure/Intelligence/IntelligenceServiceCollectionExtensions.cs` | new host integration | `AddIntelligence(...)`: read access + evaluator client + preview service; fail closed without URL or token | ✅ Step 3 (updated) |
| `integration/dotnet/EasyLift.API/Controllers/Intelligence/IntelligenceQuotationsController.cs` | new host integration | `POST /api/intelligence/v1/quotations/{id}/assessments:preview`; feature flag; 4 KB body limit; no-store | ✅ Step 3 |
| `integration/dotnet/EasyLift.Intelligence.Tests/ProjectionBuilderTests.cs`, `PreviewServiceTests.cs` | test | 19 builder + 21 preview tests | ✅ Step 3 |
| `scripts/sync_to_clone.ps1` | docs/tooling | Copies `integration/dotnet` into the clone | ✅ Step 3 |
| `evaluator/src/easylift_evaluator/engine.py` | evaluator | R4-A: a partial fleet list cannot prove `infeasible` (→ `insufficient_evidence` + `incomplete_coverage`); no contract change | ✅ Step 5 (updated) |
| `evaluator/tests/test_partial_fleet.py` | test | 5 tests for R4-A | ✅ Step 5 |
| `integration/dotnet/EasyLift.Application/Features/Intelligence/Quotations/EvaluationResultValidator.cs` | new host integration | R4-A: reject `infeasible` with a partial fleet list; R4-B: physical-unit max-flow check per time segment | ✅ Step 5 (updated) |
| `integration/dotnet/EasyLift.Application/Features/Intelligence/Quotations/OwnedFleetProjectionBuilder.cs` | new host integration | R4-A: evidence `e-fleet-partial` on the `fleet` projection when the candidate list is cut | ✅ Step 5 (updated) |
| `integration/dotnet/EasyLift.Intelligence.Tests/ReviewR4Tests.cs` | test | 8 tests for R4-A and R4-B (no database) | ✅ Step 5 |
| `integration/react/src/features/intelligence/RentalDecisionPanel.tsx` | isolated UI | R5-A: result cleared when a date changes; answer must match the submitted dates; "First / Last rental day (included)" labels; periods shown as UAE days | ✅ Step 6 (updated) |
| `integration/db/postgres/04_state_snapshot.sql` | test (read-only) | EL-T17 snapshot as the reader: row counts + MD5 of 6 tables + database-wide write counters | ✅ Step 6 |
| `integration/db/postgres/05_effective_privileges.sql` | test (read-only) | R2-D effective privileges of the reader | ✅ Step 6 |
| `scripts/p01_step6_regression.ps1` | tooling / test | EL-T02 / EL-T17 regression in modes on, evaluator-down, feature-off; secrets from environment variables only | ✅ Step 6 |
| `integration/db/sqlserver/01_reader_user.sql`, `02_readonly_proof.sql`, `03_effective_permissions.sql`, `04_snapshot_isolation.sql`, `README.md` | environment scripts (not executed) | R2-C, for the authorized SQL Server environment owner | ✅ Step 6 (prepared) |
| `docs/P01/G3-2_rate_limit_recommendation.md` | documentation | G3-2 disposition and recommendation | ✅ Step 6 |
| `integration/dotnet/EasyLift.Application/Features/Intelligence/Quotations/EvaluationResultValidator.cs` | new host integration | EL-T04/EL-T15 answer validation | ✅ Step 4 |
| `integration/dotnet/EasyLift.Application/Features/Intelligence/Common/IIntelligenceReadStore.cs`, `EasyLift.Infrastructure/Intelligence/IntelligenceReadStore.cs` | adapter/query | `InSnapshotAsync`: one read-only REPEATABLE READ / SNAPSHOT transaction per preview (R2-F) | ✅ Step 4 (updated) |
| `integration/dotnet/EasyLift.Application/Features/Intelligence/Quotations/QuotationPreviewService.cs` | new host integration | Uses the answer validator and the snapshot | ✅ Step 4 (updated) |
| `integration/dotnet/EasyLift.Intelligence.Tests/AnswerValidationTests.cs`, `SnapshotTests.cs` | test | 17 tampering + 2 snapshot tests | ✅ Step 4 |
| `integration/dotnet/EasyLift.Intelligence.Tests/RecordScopeAndConcurrencyTests.cs` | test | Record scope (1 positive, 2 negative) and concurrent-change snapshot tests; temporary TST rows on the disposable database only | ✅ Step 4 |
| `integration/react/src/features/intelligence/intelligenceTypes.ts`, `intelligenceApi.ts`, `RentalDecisionPanel.tsx` | isolated UI | Rental Decision panel: v1 types, one preview POST via the existing apiClient, gated by `VITE_INTELLIGENCE_ENABLED` + `Intelligence.QuotationPreview.View` + `Sales.Quotations.View` | ✅ Step 5 |
| `integration/dotnet/EasyLift.Application/Features/Intelligence/Quotations/OwnedFleetProjectionBuilder.cs` | new host integration | Evidence wording for a draft hold when the order number is hidden (text only) | ✅ Step 5 (updated) |
| `scripts/sync_to_clone.ps1` | tooling | Also syncs `integration/react` into `EasyLift-Client` | ✅ Step 5 (updated) |
| `evaluator/src/easylift_evaluator/engine.py` | evaluator | Order-independent allocation (R1-A); stale/unavailable critical sources never verified (R1-B); no contract change | ✅ Step 4 (updated) |
| `evaluator/tests/test_review_fixes.py` | test | 11 tests for R1-A and R1-B | ✅ Step 4 |
| `integration/react/…` (planned) | isolated UI | Rental Decision panel | ⏳ Step 5 |

## B. Existing EasyLift files to touch (private clone only; minimal, additive)

| Existing file | Planned change | Change class | Status |
|---|---|---|---|
| `EasyLift.API/Program.cs` | One block before `// ── MediatR`: call `AddIntelligence(...)` only when `Intelligence:Enabled` is true (off by default) | config/flag | ✅ Step 2, updated Step 3 |
| `EasyLift-Client/src/pages/quotations/QuotationDetailPage.tsx` | +2 lines: `import { RentalDecisionPanel } ...` and `<RentalDecisionPanel quotationId={quotation.id} revisionNumber={quotation.revisionNumber ?? 0} />` above the sub-rental panel; renders nothing unless the UI switch and permissions allow | isolated UI | ✅ Step 5 |
| `EasyLift.Application/Common/Permissions/PermissionCatalog.cs` | New module "Intelligence" > screen "Rental Decision (quotation preview)" (view-only, no route) > `Intelligence.QuotationPreview.View` (8 lines) | config/flag | ✅ Step 3 |
| `EasyLift.Application/Common/Permissions/EndpointPermissionMap.cs` | `IntelligenceQuotations.Preview` -> `Intelligence.QuotationPreview.View` (1 line, never `"*"`) | config/flag | ✅ Step 3 |
| `src/pages/quotations/QuotationDetailPage.tsx` | Render the panel when feature + permission allow | isolated UI | ⏳ Step 5 |
| `appsettings.json` | Not changed: configuration by environment variables only (`Intelligence__Enabled`, `Intelligence__EvaluatorBaseUrl`, `Intelligence__EvaluatorToken`, `ConnectionStrings__IntelligenceReader`) | config/flag | ✅ Not needed |

**Sync rule:** the files in `integration/dotnet/` are the source of truth. They are copied into the private clone (`EasyLift-Server/…`, same relative paths); they are never edited only in the clone.

**Configuration (not committed):** `Intelligence:Enabled` (default off), `Intelligence:EvaluatorBaseUrl`, `Intelligence:EvaluatorToken`, `Intelligence:EvaluatorTimeoutSeconds` (default 5) and `ConnectionStrings:IntelligenceReader` (reader login), set by environment variables only.

**Protected ERP changes:** none. No quotation, order, allocation, mobilization, invoice or payroll handler is modified.

## Decisions

- **R3-B (2026-12-03, Product Lead, Step 4 review): APPROVED / CLOSED.** `IQuotationPreviewService` / `QuotationPreviewService` instead of a MediatR query is a non-material implementation variation for the Intelligence preview: EasyLift scans the Application assembly for MediatR handlers, and intelligence dependencies must not be required while the feature is off; the service is registered only when intelligence is enabled; API, evaluator, database and integration boundaries are unchanged; ERP handlers untouched. Naming and file-location differences accepted. Does not authorize broader changes to EasyLift's architecture.