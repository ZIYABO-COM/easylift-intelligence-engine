# P03 EL-K03 — Environment compatibility review (preparation)

> **PREPARATION ONLY — NOT STAGING VERIFICATION.** Authorized by the Step 2 review §7. This lists what a staging environment must provide for the reviewed candidate. Each line is checked and recorded when EL-K03 execution is authorized (runbook §2). Values marked "from D-03 / D-04" are not chosen by engineering.

Candidate: public `6034bb9` (code) + `5475b44` (documentation and scripts only); private clone `40e1d07` (developer-reported).

---

## 1. Components and runtimes

| Component | Tested locally with | Staging must provide | Check at K03 |
|---|---|---|---|
| EasyLift API (ERP host + Intelligence integration) | .NET 10 (`net10.0`), launch profile `http`, port 5160 | The ERP's own .NET runtime for the deployment baseline (input I-02) | Runtime version equals the baseline; API starts with the Intelligence switch off and on |
| EasyLift client (React / Vite) | ERP client build with `VITE_INTELLIGENCE_ENABLED` set at build time | The ERP's own client build pipeline | Two builds or a documented single build per switch value (F-P03-05) |
| Private evaluator | Python 3.13 (`requires-python >= 3.12`), FastAPI + uvicorn, `jsonschema`, `rfc3339-validator`; **no database driver** (enforced by a test) | A private host or container reachable only from the API | Python version ≥ 3.12; dependency set equals `evaluator/pyproject.toml`; no DB driver installed |
| Database | PostgreSQL 18, disposable `easylift_intel_test` | The provider chosen in I-03 | If **SQL Server**: G-P02-10 must be closed first (no SQL Server equivalents yet for grant scripts 09 / 11 / 14; Step 2 script prepared only) |

## 2. Configuration inventory (names only, never values)

| Where | Key | Purpose | Staging value comes from |
|---|---|---|---|
| API | `Intelligence:Enabled` | Server switch (404 when false; Intelligence services not registered) | Rollout plan (off at deploy) |
| API | `ConnectionStrings:IntelligenceReader` | Separate read-only reader login; start-up refuses the main ERP connection string | Environment owner (secret store) |
| API | `DatabaseSettings:Provider` | `PostgreSQL` or `SqlServer` | I-03 |
| API | `Intelligence:EvaluatorBaseUrl` | Private evaluator address | I-01 network path |
| API | `Intelligence:EvaluatorToken` | Service secret sent as `X-Service-Token` | D-04 (and the secret store) |
| API | `Intelligence:EvaluatorTimeoutSeconds` | Evaluator call budget (today 5 s) | D-03 |
| API | `Command Timeout=` in the reader connection string | DB command budget (today provider default 30 s) | D-03 |
| API | `Intelligence:FieldScope:CostsApproved`, `Intelligence:FieldScope:ExposureApproved` | Restricted financial fields; **default off** | Finance / access approval only |
| API | `Logging:LogLevel:Microsoft.AspNetCore.Hosting.Diagnostics` | Optional request log that also traces 403 / 401 denials (T-P03-01) | Environment owner (optional) |
| Client (build) | `VITE_INTELLIGENCE_ENABLED` | Client switch (build-time) | Rollout plan |
| Evaluator | `EVALUATOR_SERVICE_TOKEN` | Expected service secret; every call refused when unset | Same secret as the API (D-04) |
| Evaluator | host / port of the uvicorn process | Listener; must not be public | I-01 (private path only) |

## 3. Interfaces that must stay compatible

| Interface | Version | Compatibility rule |
|---|---|---|
| API ↔ evaluator | Contract v1 (`contracts/v1`), rule set `EL-QUOTE-1.0` | Deployed API and evaluator from the same reviewed candidate; otherwise gated off (EL-T26) |
| Client ↔ API | Public preview response v1 | Client build from the same candidate |
| API ↔ ERP | 4 host files from the P01 manifest (`Program.cs`, `PermissionCatalog.cs`, `EndpointPermissionMap.cs`, `QuotationDetailPage.tsx`) | Reconciled against the deployment baseline (I-02) before any staging step |
| API ↔ database | Reader grants (column level since G-P02-09) | Re-proved on the staging provider with the denied-read / blocked-write proofs |

## 4. Known compatibility risks to check first

1. **Source provenance** — the private clone has a snapshot root; drift against the real deployment baseline is unknown until I-02 is supplied.
2. **SQL Server** — no verified grant scripts beyond the Step 2 preparation (G-P02-10).
3. **Client switch** — build-time; the server-off / client-on combination shows "not available" (F-P03-05).
4. **Background writes** — the ERP's scheduled jobs (e.g. `HrExpiryAlertBackgroundService`) write to the database; staging EL-T17 comparisons must account for them (O-P03-02).
