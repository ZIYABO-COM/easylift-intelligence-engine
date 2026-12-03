# P01 Step 4 - Follow-up to the Step 3 review

- **Date:** 2026-12-03 (IST)
- **Environment:** local laptop; PostgreSQL 18, disposable database `easylift_intel_test` (TST fixtures); private clone (ERP reference `273a07b0d07cfd2f168c6cbc664336137bf72612`); Python evaluator on `127.0.0.1:8090`.
- **Covers:** (1) quotation record-scope verification, (2) R2-F behaviour under concurrent ERP changes, (3) implementation variation: plain application service instead of a MediatR query.

## 1. Quotation record scope (security acceptance item)

### 1.1 What the ERP does today (verified in the private clone at `273a07b`, read-only search)

| Check | Result |
|---|---|
| Quotation queries and controller (`EasyLift.Application/Features/Quotations`, `QuotationsController.cs`): any filter by current user, owner, team, branch, company or tenant | **None.** `GetUserId()` is used only to record **who** approves or rejects (`RejectQuotationCommand`, `SalesApproveQuotationCommand`, `SalesRejectQuotationCommand`, `AdminFinalApproveQuotationCommand`). `OperationsOwnerId` is only passed on conversion to an order. Neither filters which quotations are visible. |
| Global query filters (`HasQueryFilter`) in `EasyLift.Infrastructure` (migrations excluded) | **None.** |
| `EndpointPermissionMap` | `Quotations.GetAll = "*"`, `Quotations.GetById = "*"`, `Quotations.DownloadPdf = "*"` (any signed-in user). |
| ERP detail query `GetQuotationByIdQuery` | Reads by `Id` and `!IsDeleted` only. |

**Conclusion:** EasyLift has **no record-level quotation scope**. The access model is global: a quotation that is not deleted is visible to every user who can open quotations. The ERP API itself allows any signed-in user (`"*"`); the screen is protected by `Sales.Quotations.View` (P00 non-Sales denial check).

### 1.2 Decision for the intelligence preview

- The preview applies the **same record rule** as the ERP detail screen (any non-deleted quotation) and is **stricter** at the permission level: it requires `Intelligence.QuotationPreview.View` (endpoint) **and** `Sales.Quotations.View` (service check before any read). Without `Sales.Quotations.View` the answer is the same `404 not_found` as for a quotation that does not exist.
- Order and equipment details and links additionally require `Sales.RentalOrders.View` and `Operations.Equipment.View` (step 3).
- **No ERP access rule or business handler was changed.** If EasyLift later introduces record-level scope (owner, branch, customer or tenant), the preview must apply the same predicate before reading; this is recorded in the gap register (R3-A) as a re-check condition.
- **ERP finding (not changed, reported only):** `Quotations.GetById`, `GetAll` and `DownloadPdf` are `"*"`, so any signed-in user can read any quotation through the ERP API even without `Sales.Quotations.View` (already noted in P00 for EL-D09).

### 1.3 Tests (`RecordScopeAndConcurrencyTests.cs`, real reader + real evaluator)

Each test creates its own temporary TST rows (another customer `TST Other Customer`, quotation `TST-QT-0099` prepared by another user if one exists, unit `TST-CR-99`) through an admin connection to the **disposable** database only (guard: `current_database() = 'easylift_intel_test'`), and removes them afterwards.

| Test | Expected | Result |
|---|---|---|
| **Positive:** quotation of another customer and preparer, user may view quotations | 200 for this quotation; with quotation view only, the only link is the quotation link (no order or equipment links) | Pass |
| **Negative:** same quotation, user without `Sales.Quotations.View` | 404 with exactly the same code and message as a quotation that does not exist | Pass |
| **Negative:** same quotation after it is soft-deleted (`IsDeleted = true`) | 404 `not_found`, like the ERP detail query | Pass |

## 2. R2-F under concurrent ERP changes

| Test | What happens | Expected | Result |
|---|---|---|---|
| Store level | Inside one snapshot: read unit `TST-CR-99` (Available); **another connection commits** `Status = UnderMaintenance`; read the unit again | Second read inside the snapshot still shows Available; the next snapshot shows UnderMaintenance | Pass |
| Preview level | A full preview runs while **another connection** puts the selected unit under maintenance right after the quotation was read (before units, orders and mobilizations are read) | The decision (state, requirements, plans, limitations) equals the decision with no change; a new preview afterwards gives a different decision | Pass |

This shows that one preview never mixes facts from before and after a concurrent change, and that the next preview uses the committed change. Together with `SnapshotTests.cs` (isolation `repeatable read`, `transaction_read_only = on`, one transaction) this completes the R2-F evidence for PostgreSQL. SQL Server (`SNAPSHOT`) remains part of R2-C.

## 3. Implementation variation: plain application service instead of a MediatR query (for review, not self-approved)

| | Approved plan (P01 implementation plan §2-3) | Implemented |
|---|---|---|
| Orchestration | MediatR read query `PreviewOwnedFleetQuery` (+ handler, validator, DTOs) | Plain scoped service `IQuotationPreviewService` / `QuotationPreviewService`, called by the controller |
| Controller name | `IntelligenceQuotationController` | `IntelligenceQuotationsController` (naming only) |
| Answer validator location | `.../Intelligence/Common/EvaluationResultValidator.cs` | `.../Intelligence/Quotations/EvaluationResultValidator.cs` (location only) |
| `appsettings.json` | `Intelligence` section with empty secrets | Not changed; the feature is off when the section is absent (`Intelligence:Enabled` defaults to false); settings come from configuration or environment variables |

**Rationale.** EasyLift registers MediatR handlers by scanning the whole Application assembly (`RegisterServicesFromAssembly(...)` in `Program.cs`). A `PreviewOwnedFleetQuery` handler in that assembly would be registered **even when the feature is off**, while its dependencies (read store, evaluator client) are registered only when the feature is on. The host's service-provider validation (`ValidateOnBuild`, on by default in Development) would then fail at start-up, or the intelligence services would have to be registered while the feature is off. A plain service registered only inside `AddIntelligence(...)` keeps "feature off = no intelligence service exists", with no change to the host's MediatR set-up. EasyLift has no MediatR pipeline behaviours (no `IPipelineBehavior` registrations), so no validation, logging or transaction behaviour is skipped.

**Impact assessment.**

| Area | Changed? | Detail |
|---|---|---|
| API contract (route, request, response, status codes) | No | Same `POST /api/intelligence/v1/quotations/{id}/assessments:preview`, same v1 JSON. |
| Evaluator contract | No | Same schema 1.0, rule `EL-QUOTE-1.0`. |
| Dependency boundaries | No | Controller (API) -> Application interface -> Infrastructure (read store on the separate reader connection, evaluator HTTP client). No ERP handler, `IEasyLiftDbContext` or business command is used. |
| Responsibilities | No | Request validation (400), quotation permission and scope (404), revision (409), snapshot reads, evaluator call, answer validation (503) are all inside the service, as planned for the handler. |
| Host integration points | No | Still one `Program.cs` block, `PermissionCatalog`, `EndpointPermissionMap` (manifest). |
| Tests | No requirement removed | The planned tests target the service directly (`PreviewServiceTests`, `AnswerValidationTests`, `RecordScopeAndConcurrencyTests`) and the controller over HTTP (step 3 evidence). |

**Request:** review and approve or reject this variation under the FDE process. Recorded as R3-B (open until the lead decides).

## 4. Totals

| Suite | Result | Evidence |
|---|---|---|
| .NET (read store 11, builder 19, preview 21, answer validation 17, snapshot 2, record scope and concurrency 5) | **75/75** | `step4_dotnet_tests_output.txt` |
| Python evaluator | 62/62 | `step4_evaluator_pytest_AFTER_fix.txt` |