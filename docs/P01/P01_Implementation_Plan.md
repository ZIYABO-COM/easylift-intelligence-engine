# P01 — Native Owned-Fleet Quotation Preview: Implementation Plan

**Project:** EasyLift Intelligence Center · **Developer:** Nabeela · **Status:** Plan, submitted for review before implementation
**Inputs:** P01 phase post v1.0, Feeder 07, Architecture Guide, API and Engine Contracts, Read Projections and Evidence, Deployment and Operations, P00 readiness record (accepted with recorded limitations, 30 Nov 2026)
**EasyLift reference version:** `feature/nabeela-net10-testing` @ `273a07b0d07cfd2f168c6cbc664336137bf72612` (private clone)
**Public intelligence repository:** `ZIYABO-COM/easylift-intelligence-engine` @ `83966761e78899ea7f64d9b4fa3343c7b5ad97e3`

---

## 1. Goal (from the P01 post)

An authorized reviewer opens an existing quotation, enters temporary From/To dates and sees whether the **owned** units cover the requirement: **Verified**, **Conditional**, **Infeasible** or **Insufficient Evidence**, with source evidence. Nothing is saved and no ERP record changes.

**In scope:** owned fleet only, one quotation revision, a date-only scenario, a gated native quote action, a scoped .NET read query, a dedicated reader, and the private Python evaluator round trip.
**Out of scope:** supplier, investor or mixed plans, financial comparison, staging rollout, real-quote acceptance, and order or queue screens.

## 2. Component-boundary diagram (Feeder 07 §2)

```mermaid
flowchart LR
  subgraph PUB["PUBLIC repo: easylift-intelligence-engine (intelligence-owned)"]
    EV["evaluator/ — Python, pure deterministic\n(no DB driver, no ERP credentials)"]
    CT["contracts/ — assessment-v1 schema + examples\n(versioned, tested on both sides)"]
    INT["integration/ — intelligence-owned .NET + React files\n(source of truth, synced into the clone)"]
    MAN["docs/ — change manifest, compatibility matrix"]
  end
  subgraph PRIV["PRIVATE repo: easylift-intelligence (EasyLift clone = test harness)"]
    UI["Quotation detail page\n+ gated 'Rental Decision' panel"]
    API["EasyLift API\n+ IntelligenceController (feature-gated)"]
    Q["MediatR read query\nPreviewOwnedFleetQuery"]
    RD["IntelligenceReadStore\n(separate read-only connection)"]
    ERP["Existing ERP: quotes, orders, allocation,\nmobilization — UNCHANGED"]
  end
  DB[("ERP database\nread-only role: easylift_intel_reader")]
  UI -->|"POST /api/intelligence/v1/quotations/{id}/assessments:preview"| API
  API --> Q --> RD -->|SELECT only| DB
  Q -->|"POST /internal/v1/quotation-assessments:evaluate\n(private, service token)"| EV
  INT -. "sync script copies" .-> UI & API & Q & RD
  ERP --- DB
```

| Component | Lives in | May do | Must not do |
|---|---|---|---|
| Python evaluator | Public `evaluator/` | Pure interval/coverage calculation; return outcome, segments, reason codes, evidence IDs | Connect to any DB; hold ERP credentials; build URLs; free narrative |
| Contracts | Public `contracts/` | Schema v1 + examples; contract tests in Python and .NET | Change without a version bump on both sides |
| .NET entry + query + reader | Public `integration/dotnet/` → synced into the clone | Authenticate, check permission and scope, read projections, call the evaluator, validate its response, build evidence links | Call existing business commands; use `IEasyLiftDbContext`; write anything |
| React panel | Public `integration/react/` → synced into the clone | Date inputs, call the preview API, show result and evidence | Save scenarios; change quote or order state |
| Host integration points | Private clone only (small, listed in the manifest) | Register services, add one route/button, add permission keys, feature flag | Edit quote, allocation, invoice, payroll or mobilization logic |

## 3. Intelligence-owned files and integration points (change manifest, first draft)

**New, intelligence-owned (kept in the public repo):**

| Planned path in the clone | Class | Purpose |
|---|---|---|
| `EasyLift.API/Controllers/Intelligence/IntelligenceQuotationController.cs` | new host integration | Public preview endpoint (`[Authorize]` + intelligence permission + feature gate) |
| `EasyLift.Application/Features/Intelligence/Quotations/PreviewOwnedFleetQuery.cs` (+ handler, validator, DTOs) | new host integration | Orchestration: revision check (409), scope check (403/404), projection, evaluator call, response validation |
| `EasyLift.Application/Features/Intelligence/Common/IIntelligenceReadStore.cs` | adapter/query | Narrow read interface. No `SaveChanges` |
| `EasyLift.Application/Features/Intelligence/Common/IIntelligenceEvaluatorClient.cs` | adapter/query | Private evaluator call interface |
| `EasyLift.Application/Features/Intelligence/Common/EvaluationResultValidator.cs` | new host integration | Semantic checks (correlation, ruleVersion, evidence membership, window containment, totals) |
| `EasyLift.Infrastructure/Intelligence/IntelligenceReadStore.cs` | adapter/query | Read-only queries (AsNoTracking) on a **separate** `IntelligenceReader` connection |
| `EasyLift.Infrastructure/Intelligence/EvaluatorHttpClient.cs` | adapter/query | HttpClient with timeout and service token |
| `src/features/intelligence/RentalDecisionPanel.tsx` (+ `intelligenceApi.ts`, types) | isolated UI | Panel inside the quote detail page |
| `EasyLift.Intelligence.Tests/` | test | Contract, authorization, revision, unsafe-response and denied-write tests |

**Existing files touched (host integration points, minimal, additive):**

| Existing file | Planned change | Class |
|---|---|---|
| `EasyLift.API/Program.cs` | Register the intelligence services, HttpClient and reader connection, only when `Intelligence:Enabled` is set | config/flag |
| `EasyLift.Application/Common/Permissions/PermissionCatalog.cs` | Add `Intelligence.QuotationPreview.View` (appears automatically in Admin → Roles) | config/flag |
| `EasyLift.Application/Common/Permissions/EndpointPermissionMap.cs` | Map the new endpoint to that key (**never `"*"`**) | config/flag |
| `src/pages/quotations/QuotationDetailPage.tsx` | Render `<RentalDecisionPanel>` when the feature and permission allow it | isolated UI |
| `appsettings.json` | `Intelligence` section (Enabled, EvaluatorUrl, timeouts) with **empty** secrets | config/flag |

No existing quote, order, allocation, mobilization, invoice or payroll handler is modified. Any need to do so → separate change request.

## 4. How the evaluator stays independent (G-PLUGIN-01)

- A separate Python package with its own `pyproject.toml`, `pytest` tests and a small HTTP service (FastAPI or similar), started on its own (`uvicorn`) without EasyLift.
- **No database driver** in its dependencies; a test asserts that no DB library is installed or imported.
- Contract tests run the 4 bundled examples (`01_quotation_request` … `04_internal_result`) plus negative fixtures.
- Versioned: `schemaVersion` (contract) and `ruleVersion` (rules), both echoed and checked by .NET.
- Private call only: listens on localhost/private network; requires a service token from .NET; never receives user tokens.

## 5. How ERP read-only access is enforced (G-PLUGIN-02)

1. **Database role:** a dedicated reader identity with `SELECT` only on the needed tables (quotations, quotation lines, equipment, rental orders and lines, mobilizations).
   - PostgreSQL: `CREATE ROLE easylift_intel_reader LOGIN …; GRANT SELECT ON <tables>;` with no other grants.
   - SQL Server: a contained user with `GRANT SELECT` on those tables and `db_denydatawriter`.
   (Local and disposable DBs only. Scripts kept in `integration/db/`, reviewed before any shared use.)
2. **Separate connection string** `IntelligenceReader`, used only by `IntelligenceReadStore`. The intelligence code never receives `IEasyLiftDbContext`.
3. **Code shape:** read interface without `SaveChanges`; `AsNoTracking` queries; a test fails if the intelligence code references any MediatR command or write method.
4. **Negative tests (EL-T16):** with the reader connection, `INSERT`, `UPDATE`, `DELETE` and DDL attempts must fail with permission denied. Results recorded.
5. **Unchanged state (EL-T17):** row counts and checksums of the key tables before and after repeated and concurrent previews must match.
6. **Safe start-up:** intelligence tests run the evaluator standalone; ERP seeder and background jobs are not started (`EASYLIFT_DIAGNOSTICS=true` plus the locked-down reader).

## 6. Business rules applied (from P00)

S1 Allocated/Rented with no date clash → Conditional ("after release"). S2 release = order Returned and unit `Available`. S3 same-day handover only when `Available`, with no 1-day buffer. Draft = provisional with a warning and the ERP block shown. Open `Mobilized` = commitment (not proof of location). `ValidUntil` is never a rental window. Quantity 3 with one `EquipmentId` → 1 identified unit and 2 required. Charge lines (`ChargeType`) are excluded. Owned = `SourceType = Own`, plus `IsActive` and status. UAE time; half-open intervals.

## 7. Execution order and tests

| Step | Work item | Tests |
|---|---|---|
| 1 | Evaluator skeleton + contract tests (public repo) | EL-T03, EL-T04 (Python side) |
| 2 | Reader role + read store + projections (clone) | EL-T16, EL-T13 (scope) |
| 3 | Query + controller + permission key + feature flag | EL-T05 (409), EL-T06, EL-T13 (401/403/404/200) |
| 4 | .NET response validator + evidence links | EL-T04, EL-T15 |
| 5 | React panel on quote detail | EL-T02 (feature off/on), EL-T06 |
| 6 | Regression: feature off, on, evaluator down; repeated and concurrent | EL-T02, EL-T17 |

## 8. Questions for the lead before implementation

1. **Host patches in public:** the 5 small edits to existing EasyLift files contain a few lines of ERP code. May they be published (as a patch), or should the public repo list only the file names and reasons, keeping the patch in the private clone?
2. **Python runtime:** is Python 3.12 + FastAPI acceptable for the evaluator?
3. **Reader setup:** may I create the read-only role on my local PostgreSQL test database (and can the lead do the same on SQL Server)?
4. **Permission name:** is `Intelligence.QuotationPreview.View` acceptable?
