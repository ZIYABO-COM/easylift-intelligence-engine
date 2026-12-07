# P03 EL-K03 — Staging readiness: preparation runbooks

> **PREPARATION ONLY — NOT STAGING VERIFICATION.** Authorized by the Step 2 review §7. Nothing in this document has been executed in a staging environment. EL-K03 execution needs the approved environment, provider, deployment baseline, budgets (D-03), service-identity decision (D-04) and named reviewers (entry review §6). Local "tool check" runs only prove that a script works.

---

## 1. Pre-conditions (all must be recorded before any staging step)

| # | Input | Owner | Recorded as |
|---|---|---|---|
| 1 | Approved staging environment: hosts, network path API → private evaluator, who may deploy | Environment owner | K03 record §1 |
| 2 | Deployment baseline: ERP branch + commit to integrate with (replaces the snapshot root of the private clone) | Product owner + ERP repository owner | K03 record §2 |
| 3 | Provider: PostgreSQL or SQL Server. If SQL Server: G-P02-10 closed first (scripts for 06/09/11/14 + proofs on a disposable SQL Server) | Product owner + repository owner | K03 record §2 |
| 4 | Approved budgets (D-03): p95, hard deadline, evaluator timeout, DB command timeout, max window, payload, rate / concurrency per user | Product owner + environment owner | K03 record §3 |
| 5 | Service identity decision (D-04): reviewed shared secret, or platform workload identity with audience | Environment owner + technical reviewer | K03 record §3 |
| 6 | Named environment owner and technical reviewer for the K03 decision | Product owner | K03 record §1 |
| 7 | Staging data route: disposable or masked data only; no real customer data before EL-K04 approval | Product owner | K03 record §1 |

**Stop rule:** if any line is missing, the affected runbook below is not started and the gap is reported.

## 2. Version parity and compatibility checklist

| Check | How | Pass when |
|---|---|---|
| Source reconciliation | Compare the 4 P01 host files and 35+ intelligence-owned files of the candidate against the deployment baseline (input 2); list every drift | Drift listed and reviewed; host changes still only the P01 manifest files |
| Deployed revisions | Record deployed API commit, client build commit, evaluator commit and image / package hashes | Each equals the reviewed candidate (or a reviewed correction) |
| Contract and rules | `GET` evaluator health + a contract example call; rule version in a preview | Contract v1, rule set `EL-QUOTE-1.0` |
| Switches at deploy | Server `Intelligence:Enabled`, client `VITE_INTELLIGENCE_ENABLED`, `FieldScope:CostsApproved`, `FieldScope:ExposureApproved` | All **off** at deploy; costs / exposure stay off until approved |
| Reader identity | Effective privileges + read-only proofs on the staging provider (equivalents of 05 / 07 / 10 / 12 / 15) | Exact expected denied reads / blocked writes |
| Permission map | Staging `EndpointPermissionMap` line for `IntelligenceQuotations.Preview`; direct-API A–E checks (`p02_step6_endpoint_authz.ps1` adapted) | 401 / 403 / 404 / 200 as in P02 Step 6 |
| Evaluator exposure | Listener address, network path, no public docs (`p03_k02_t18_t19_runtime.ps1` adapted) | Reachable only through the approved private path |

## 3. Budgets: what will be configured once D-03 is approved (no values invented)

| Budget | Where it is set | Change type |
|---|---|---|
| Evaluator timeout | `Intelligence:EvaluatorTimeoutSeconds` (today 5 s) | Configuration |
| DB command timeout | `Command Timeout=` in the reader connection string (today the provider default, 30 s) | Configuration |
| End-to-end deadline | A deadline token around the preview inside `QuotationPreviewService` (none today, F-P03-02) | Small reviewed release change |
| Rate / concurrency per user (429) | Reuse the ERP's existing ASP.NET Core rate limiter (`UseRateLimiter` already runs; `RejectionStatusCode = 429`): add a named policy from the Intelligence registration (`Configure<RateLimiterOptions>`) and `[EnableRateLimiting]` on the Intelligence controller only. No host file change (F-P03-03) | Small reviewed release change |
| Max window / payload | Already enforced (366 days, 4 KB); change only if D-03 differs | Configuration / none |

After any of these: rerun EL-T18, T19, T20, T25, the full suite and the runtime regression (Step 2 review §6).

## 4. EL-T21 workload measurement procedure

Tool: `scripts/p03_k03_t21_measure.ps1 -Environment staging -BudgetP95Ms <approved>`.

1. Confirm §1 and §2 are complete and the feature is enabled **only** for the test identity.
2. Use the approved staging quotation and service window (disposable / masked data).
3. Warm-up request (not measured).
4. Normal workload: the approved sequential count → p50 / p95 / max and statuses.
5. Upper-bound workload: the approved concurrency × rounds → round times, statuses; 429 counted separately once the limit exists.
6. Cancellation: caller cancels early; the next request must succeed.
7. Record API / evaluator CPU and memory from the platform monitor during steps 4–5.
8. Compare p95 and the deadline with the **signed** budgets; report "over budget" as a finding, never re-tune silently.

A local tool check (`-Environment local-tool-check`) may be run to prove the script; its numbers are labelled as not staging evidence.

## 5. EL-T26 disablement and rollback drill

| Step | Action | Expected | Evidence |
|---|---|---|---|
| D1 | Baseline: feature on for the test identity; one preview | 200 | status + correlation ID |
| D2 | Server switch off (`Intelligence:Enabled=false`), restart | Preview 404; native quotation / order routes unchanged (`p03_k02_t24_workflow.ps1` adapted) | report |
| D3 | UI with the client switch still on (F-P03-05) | Record exactly what the user sees; compare with the agreed disabled experience | screenshot |
| D4 | Client switch off (rebuild / redeploy client) | Panel not shown; quotation page unchanged | screenshot |
| D5 | Evaluator stopped with the server switch on | Preview 503 within the deadline; native routes unchanged | report |
| D6 | Reader grants revoked (rollback lines of 06 / 09 / 11 / 14) | Preview 503; ERP unaffected | report |
| D7 | Code rollback to the previous release | ERP works; no Intelligence routes | report |
| D8 | Re-enable in reverse order; fresh preview | 200 with the same decision as D1 | report |
| D9 | Time each step | Within the approved recovery time (D-03) | timings |

## 6. Evidence expected for the K03 decision

Pre-condition record (§1), parity checklist (§2), budget configuration (§3), EL-T21 measurement (§4), EL-T26 drill (§5), staging runs of EL-T18 / T19 / T20 / T24 / T25, sanitized Repomix of any changed component, and the technical reviewer's and environment owner's decision.

## 7. What this preparation does **not** do

No staging deployment, no real customer data, no enablement for real users, no new features, no change to the ERP authorization architecture, and no invented budget values.
