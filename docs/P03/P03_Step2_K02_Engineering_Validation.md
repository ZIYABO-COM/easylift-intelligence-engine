# P03 Step 2 (EL-W03-02) — EL-K02 Engineering validation

**Status:** engineering evidence submitted for the EL-K02 technical decision · **Environment:** local only (API :5160, private evaluator :8090 on loopback, disposable PostgreSQL `easylift_intel_test`) — not staging, not production.
**Candidate:** accepted P02 checkpoint `85e6d89` + this step's test-only additions. **No product behaviour changed in this step** (new tests, scripts and isolated fixtures only).

---

## 1. What this step adds

| Case | New evidence | Result |
|---|---|---|
| **EL-T18** private identity and path | `ReleaseK02Tests` (.NET): the private call carries only `X-Service-Token`; no `Authorization`, no cookie, no database credential or connection text in headers or payload; exactly one private call per accepted request. Runtime `k02_t18_t19_runtime.md`: evaluator without token / wrong token / real token in the wrong header → 401; right token → 200; listening on loopback only (two tools agree, with process ID); not reachable from the PC's network address; no public `/docs` or `/openapi.json` | **14 / 14** .NET; **11 / 11** runtime |
| **EL-T19** input bounds | `ReleaseK02Tests`: 9 rejected bodies (empty, not JSON, wrong kind, unsupported version, negative revision, bad date, end before start, window > 366 days, out-of-range date) → 400 and **zero** database reads and **zero** evaluator calls (trap proxies count every call); out-of-scope caller → 404 with zero reads. Runtime: body > 4 KB, version 2.0, 367-day window → 400 | Pass. **429 not implemented** (F-P03-03) |
| **EL-T20** failure, deadline, recovery | `ReleaseK02Tests`: hanging evaluator → 503 within the client timeout, no partial result; healthy 200 → outage 503 → recovered 200 with an identical decision; a caller who cancels gets a cancellation (not a 503). Earlier: evaluator down 503 and failed source reads 503 (P02 `EL_T12_*`, runtime 4 / 4) | Pass. Deadline scope: F-P03-02 |
| **EL-T24** native workflow | `p03_k02_t24_workflow.ps1` on isolated fixtures TST-QT-0101 / 0102 / 0103 (`18_test_fixture_workflow_quotes.sql`): detail → submit for sales review → sales approve → final approve → convert to rental order → second conversion refused → order detail, with users lacking the ERP permission trying each action first. Off = baseline; on and evaluator-unavailable compared with it | **15 / 15** in each mode; on and unavailable **identical** to off |
| **EL-T25** logs and traces | `p03_k02_t25_logs.ps1`: success, 403, 404, 400 and evaluator-down 503; only log lines written during the run were read; logs kept on the test PC, report holds counts only | **19 / 21**: correlation IDs in every Intelligence response; failure logged with correlation ID and error type; **no** passwords, service token, bearer tokens, request body, amounts, customer name or e-mails in API or evaluator logs. **Success / 404 / 400 not logged** (F-P03-01) |
| Full suite | `k02_dotnet_tests.txt` | **191 passed** (177 + 14), 0 failed |

## 2. EL-K02 cumulative test index

| Case | Where it is proved | Latest result |
|---|---|---|
| EL-T01 source and provider reconciliation | P02 `step6_source_checkpoint.md` (clone vs ERP snapshot baseline) | Partly: deployment baseline and target provider not yet supplied (entry inputs I-02, I-03) |
| EL-T02 build and start backend, frontend, evaluator | P02 Step 6 build / test / runtime; this step: full suite and runtime runs | Pass (local) |
| EL-T03 contract schema boundaries | Contract example tests (Python 94, .NET suite) | Pass |
| EL-T04 unsafe evaluator answer | .NET answer-validation tests | Pass (191 / 191) |
| EL-T05 exact revision / stale 409 | `step6_regression_on.md` R7; .NET tests | Pass |
| EL-T06 missing dates or equipment | `step6_regression_on.md` R6, R8 | Pass |
| EL-T07 – T12 P02 dimensions | P02 closure record §2 (tests + S01–S10) | Accepted at P02 closure |
| EL-T13 authorization cases | `step6_endpoint_authz.md` A–E, M | 8 / 8 (P02 Step 6) |
| EL-T14 restricted-field differential | `ScopeDifferentialTests` | Pass |
| EL-T15 guessed evidence IDs / source links | P01 / P02 tests in the .NET suite | Pass (191 / 191) |
| EL-T16 reader grants, denied writes | `step6_proof_*.txt` | Exact expected counts (P02 Step 6) |
| EL-T17 repeat, concurrent, invalid, dependency failure | `step6_regression_on.md`, `_evaluator-down.md`, `_feature-off.md` | 13 / 4 / 4 (P02 Step 6) |
| **EL-T18** | `ReleaseK02Tests` (T18), `k02_t18_t19_runtime.md` V1–V8 | Pass (identity mechanism decision open: D-04) |
| **EL-T19** | `ReleaseK02Tests` (T19 ×10), `k02_t18_t19_runtime.md` A1–A3 | Pass except 429 (F-P03-03) |
| **EL-T20** | `ReleaseK02Tests` (T20 ×2, cancellation), `step6_regression_evaluator-down.md`, P02 `EL_T12_*` | Pass |
| EL-T22 / T23 UI | P02 S01–S10 | Accepted at P02 closure |
| **EL-T24** | `k02_t24_workflow_off.md`, `_on.md`, `_unavailable.md` | 15 / 15 ×3 |
| **EL-T25** | `k02_t25_logs.md` | 19 / 21 (F-P03-01) |
| EL-T21, EL-T26 | staging (EL-K03) | Blocked (entry inputs I-01, I-03, D-03) |
| EL-T27 | approved real case (EL-K04) | Blocked (I-05) |

## 3. Findings

| ID | Case | Finding | Proposed handling |
|---|---|---|---|
| **F-P03-01** | EL-T25 | The Intelligence service writes a log line only when the evaluator fails or its answer is rejected (503). A successful (200), out-of-scope (404) or invalid (400) preview returns its correlation ID to the caller but writes **no** log line, so these outcomes cannot be traced in the logs. | Release fix, **awaiting review**: one Information line per preview outcome with correlation ID, status, outcome code and duration only (no body, amounts, names or tokens); rerun EL-T25 and the full suite. |
| **F-P03-02** | EL-T20 | The evaluator call is bounded by `Intelligence:EvaluatorTimeoutSeconds` (5 s); there is no Intelligence-specific end-to-end deadline or database command timeout (the provider default applies). | Set the values from the approved budgets (D-03) in EL-K03; record measured values in EL-T21. |
| **F-P03-03** | EL-T19 | No 429 / rate or concurrency limit (P01-Q3 fallback). | Implement only after the limit is approved (D-03), as a reviewed release finding. |
| **F-P03-04** | EL-T18 | Private identity is a reviewed shared secret; no audience / workload identity. | Decision D-04 (environment owner + technical reviewer) before EL-K03. |
| O-P03-01 | EL-T18 | In the first two runtime runs one Windows listing showed an extra `0.0.0.0` entry on port 8090; it could not be tied to a process and was absent in every later check (Get-NetTCPConnection and netstat, with process ID). The evaluator process was started with `--host 127.0.0.1` and was never reachable from the network address (V7). | Observation only; the check now records the process ID of every listener and cross-checks with netstat. Recheck in staging. |
| E-P03-01 | EL-T24 | ERP observation (not Intelligence): `RentalOrders.GetById` is open to any signed-in user (ERP permission map); a user with only `Sales.Quotations.View` can open a rental order. Identical in all three modes. | Report to the ERP owner; no Intelligence change. |

## 4. Test data

`18_test_fixture_workflow_quotes.sql` creates three Draft TST quotations (no equipment selected, so no P01 / P02 case is affected) and, when run again, removes only the rental orders created from them and resets the quotations. Disposable database only (guarded). After this step each of the three quotations is Converted with one Draft rental order; rerun the script before repeating EL-T24.

## 5. EL-K02 status

Engineering evidence for EL-T18, T19, T20, T24 and T25 is in place. **Open for the technical decision:** F-P03-01 (fix proposed), F-P03-02 / 03 / 04 (depend on owner inputs D-03, D-04). EL-K03 – K05 remain blocked by the entry inputs listed in the entry review §6.
