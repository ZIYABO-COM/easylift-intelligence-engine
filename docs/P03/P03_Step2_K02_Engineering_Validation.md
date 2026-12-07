# P03 Step 2 (EL-W03-02) — EL-K02 Engineering validation

**Status:** engineering validation complete in the local environment; **EL-K02 recommendation: PENDING** (owner-dependent criteria below). **Environment:** local only — API :5160, private evaluator on loopback :8090, disposable PostgreSQL `easylift_intel_test`; not staging, not production.
**Candidate:** accepted P02 checkpoint `85e6d89` + one corrective release change (F-P03-01, logging only) + test-only additions.

---

## 1. Results (final runs, 7 Dec 2026)

| Case | Evidence | Result |
|---|---|---|
| **EL-T18** private identity and path | `ReleaseK02Tests` (.NET): the private call carries only `X-Service-Token`; no `Authorization`, cookie, database credential or connection text in headers or payload; exactly one private call per accepted request. `k02_t18_t19_runtime.md`: evaluator without token / wrong token / real token in the wrong header → 401; right token → 200; loopback-only listener (Get-NetTCPConnection and netstat agree, with process ID); not reachable from the PC's network address; no public `/docs` or `/openapi.json` | Pass (runtime 11 / 11). Static shared secret recorded as a limitation (F-P03-04) |
| **EL-T19** input bounds | `ReleaseK02Tests`: 9 rejected bodies (empty, not JSON, wrong kind, unsupported version, negative revision, bad date, end before start, window > 366 days, out-of-range date) → 400 with **zero** database reads and **zero** evaluator calls (trap proxies count every call); out-of-scope caller → 404 with zero reads. Runtime: body > 4 KB, version 2.0, 367-day window → 400 | Pass. **429 open** (F-P03-03) |
| **EL-T20** failure, deadline, recovery | `ReleaseK02Tests`: hanging evaluator → 503 within the client timeout, no partial result; healthy 200 → outage 503 → recovered 200 with an identical decision; a cancelling caller gets a cancellation, not a 503. Failed source reads → 503 (P02 `EL_T12_*`). An unsuccessful evaluation cannot produce an apparently valid result: every non-200 path returns a problem body without plans, and the answer validator rejects unsafe evaluator answers (EL-T04). Runtime `k02_regression_evaluator-down.md` | Pass. End-to-end limits: F-P03-02 |
| **EL-T24** native workflow | `p03_k02_t24_workflow.ps1` on isolated fixtures TST-QT-0101 / 0102 / 0103: detail → submit for sales review → sales approve → final approve → convert to rental order → second conversion refused → order detail; users without the ERP permission try each action first. Off = baseline; on and evaluator-unavailable compared with it | **15 / 15** in each mode; on and unavailable **identical** to off |
| **EL-T25** logs and traces | `k02_t25_logs.md` after the F-P03-01 fix: success, 403, 404, 400 and evaluator-down 503; only lines written during the run were read; report holds counts only | **21 / 21**: every Intelligence outcome logged once with its correlation ID; failure with error type; **no** passwords, service token, bearer tokens, request body, amounts, customer name or e-mails in API or evaluator logs |
| EL-T17 / runtime regression (rerun after the fix) | `k02_regression_on.md`, `_evaluator-down.md`, `_feature-off.md` with the corrected state snapshot (F-P03-06) | **21 / 21, 12 / 12, 12 / 12**: snapshot 7 / 7 lines before and after; quotations, lines, equipment, rental orders, order lines, mobilizations and database write counters unchanged |
| Full .NET suite (rerun after the fix) | `k02_dotnet_tests.txt` | **193 passed** (177 + 16 new), 0 failed; `ReleaseK02Tests` 16 / 16 |

## 2. Corrective changes in this step

| ID | Change | Scope | Re-verified by |
|---|---|---|---|
| **F-P03-01** (EL-T25) | `QuotationPreviewService.PreviewAsync` now writes **one** Information log line per outcome: correlation ID, status, outcome code and duration (and one line for a caller cancellation). Nothing else is logged: no request body, amounts, names or tokens. The former method body is unchanged (`PreviewCoreAsync`) | Logging only; no contract, decision, access or data change | 2 new tests (400 / 404 / 503 and 200 logged with their own ID and no request content); EL-T25 21 / 21; full suite 193; runtime regression 21 / 12 / 12 |
| **F-P03-06** (EL-T17, self-found) | The regression's EL-T17 state snapshot ran as the reader. Since the G-P02-09 column grants (P02 Step 3) the reader cannot read whole rows, the query failed inside psql (exit code still 0) and the script compared two **empty** snapshots, so the EL-T17 rows were silently omitted. This affected the P02 Step 6 runtime regression reports (13 / 4 / 4 rows, no EL-T17 rows). Fix: snapshot as `postgres` in a **read-only session** (`default_transaction_read_only=on`), `ON_ERROR_STOP`, refuse anything but 7 lines, and a visible row `T17n` | Test script only | Reruns above show 7 / 7 snapshot lines and all EL-T17 rows. P02 records are not altered; this register carries the correction |

## 3. EL-K02 cumulative test index (P01 + P02 + P03)

| Case | Where it is proved | Latest result |
|---|---|---|
| EL-T01 source and provider reconciliation | P02 `step6_source_checkpoint.md` (clone vs ERP snapshot baseline) | Partly: deployment baseline and target provider not yet supplied (entry inputs I-02, I-03) |
| EL-T02 build and start backend, frontend, evaluator | P02 Step 6 build; this step's builds, suite and runtime runs | Pass (local) |
| EL-T03 contract schema boundaries | Contract example tests (Python 94, .NET suite) | Pass |
| EL-T04 unsafe evaluator answer | .NET answer-validation tests | Pass (193 / 193) |
| EL-T05 exact revision / stale 409 | `k02_regression_on.md` R7; .NET tests | Pass |
| EL-T06 missing dates or equipment | `k02_regression_on.md` R6, R8 | Pass |
| EL-T07 – T12 P02 dimensions | P02 closure record §2 (tests + S01–S10) | Accepted at P02 closure; tests rerun in 193 / 193 |
| EL-T13 authorization cases | P02 `step6_endpoint_authz.md` A–E, M | 8 / 8 (P02 Step 6) |
| EL-T14 restricted-field differential | `ScopeDifferentialTests` | Pass (193 / 193) |
| EL-T15 guessed evidence IDs / source links | P01 / P02 tests in the .NET suite | Pass (193 / 193) |
| EL-T16 reader grants, denied writes | P02 `step6_proof_*.txt` | Exact expected counts (P02 Step 6) |
| EL-T17 repeat, concurrent, invalid, dependency failure, ERP state unchanged | `k02_regression_on.md`, `_evaluator-down.md`, `_feature-off.md` | 21 / 12 / 12 (this step, snapshot corrected) |
| **EL-T18** | `ReleaseK02Tests` (T18), `k02_t18_t19_runtime.md` | Pass; identity mechanism decision open (D-04) |
| **EL-T19** | `ReleaseK02Tests` (T19 ×10), `k02_t18_t19_runtime.md` A1–A3 | Pass except 429 (F-P03-03) |
| **EL-T20** | `ReleaseK02Tests` (T20 ×2, cancellation), `k02_regression_evaluator-down.md`, P02 `EL_T12_*` | Pass; budgets open (F-P03-02) |
| EL-T22 / T23 UI | P02 S01–S10 | Accepted at P02 closure |
| **EL-T24** | `k02_t24_workflow_off.md`, `_on.md`, `_unavailable.md` | 15 / 15 ×3 |
| **EL-T25** | `k02_t25_logs.md` | 21 / 21 |
| EL-T21, EL-T26 | staging (EL-K03) | Blocked (I-01, I-03, D-03) |
| EL-T27 | approved real case (EL-K04) | Blocked (I-05) |

## 4. Findings

| ID | Finding | Status / owner |
|---|---|---|
| F-P03-01 | Success / 404 / 400 outcomes were not logged with a correlation ID | **Fixed and re-verified** (§2) |
| F-P03-02 | The evaluator call is bounded by `Intelligence:EvaluatorTimeoutSeconds` (5 s). There is no Intelligence-specific end-to-end deadline; database commands use the provider default of 30 s (the API log shows `CommandTimeout='30'`). | Open — values from approved budgets (D-03), measured in EL-T21 · product owner + environment owner |
| F-P03-03 | No 429 / rate or concurrency limit (EL-T19). No threshold has been invented. | Open — blocked on an approved workload policy (D-03) · product owner + environment owner |
| F-P03-04 | Private identity is a static shared secret (`X-Service-Token`); no audience / workload identity. No replacement introduced. | Open — decision D-04 · environment owner + technical reviewer |
| F-P03-05 | Client switch is build-time, server switch is runtime (disabled-experience mismatch) | Open — validate in the EL-T26 drill (EL-K03) |
| F-P03-06 | EL-T17 snapshot silently skipped since G-P02-09 | **Fixed and re-verified** (§2) |
| O-P03-01 | Unattributed `0.0.0.0` listing on port 8090 in two early runs; not reproduced with process IDs; evaluator never reachable from the network address | Observation — recheck in staging |
| O-P03-02 | The ERP's own `HrExpiryAlertBackgroundService` writes to the database on a schedule (`UPDATE "HrAlertSettings"`). If it runs during a regression, the EL-T17 write counter changes although Intelligence wrote nothing. It did not affect these runs. | Observation — first check if `db_write_counters` alone ever differs |
| E-P03-01 | ERP: `RentalOrders.GetById` open to any signed-in user (same in all modes) | Reported to the ERP owner |

## 5. EL-K02 gate recommendation

**PENDING.** All EL-K02 engineering cases that can be executed locally pass, and the two defects found in this step are fixed and re-verified. EL-K02 cannot be accepted yet because three criteria depend on owner decisions that must not be invented by engineering:

1. EL-T19 429 / workload limit — approved rate / concurrency policy (D-03).
2. EL-T20 end-to-end deadline and database / evaluator timeouts — approved budgets (D-03).
3. EL-T18 final service-identity mechanism — decision D-04 (shared secret reviewed and accepted, or a platform identity).

When these values are approved, the remaining work is small and bounded: configure or implement within the existing architecture, rerun EL-T18 / T19 / T20 and the full regression.

## 6. Test data and local helpers

- `18_test_fixture_workflow_quotes.sql` — three Draft TST quotations (no equipment, so no P01 / P02 case is affected); rerunning it resets them and removes only the rental orders created from them. Disposable database only (guarded). After this step all three are Converted.
- `scripts/dev_test_env.ps1`, `dev_start_api.ps1`, `dev_start_evaluator.ps1` — local helpers that ask for the test values at run time (nothing stored), start the services from the right folders (evaluator on 127.0.0.1 only) and append console output to local log files in `%TEMP%` (not evidence, not committed).
