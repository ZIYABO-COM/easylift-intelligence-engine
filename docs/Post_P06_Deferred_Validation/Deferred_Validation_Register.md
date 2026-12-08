# Deferred Validation Register

Status as of 8 Dec 2026. Candidate for P03 items: public `a852b8f` (code unchanged since `6034bb9`), private clone `40e1d07` (developer-reported). Statuses: see [README](README.md). Planned validation "M" = local integration on Mubashira's machine after P06; "S" = later authorized staging / customer / release step.

## 1. P03 — quotation capability (EL-C01)

| ID | Phase · gate · acceptance | Already validated | Remaining (untested / unapproved) | Why deferred | Owner | Dependency · evidence | Planned after P06 | Status |
|---|---|---|---|---|---|---|---|---|
| DV-01 | P03 · EL-K02 · EL-T19, EL-T20 (D-03) | Rejection before reads / evaluator calls; failure, deadline at client timeout, recovery, cancellation (`ReleaseK02Tests`, `k02_t18_t19_runtime.md`, `k02_regression_*.md`) | Approved rate / concurrency limit (429), end-to-end deadline, DB and evaluator timeout values; implement / configure; rerun EL-T19, T20, T25 and full regression | Values are an owner decision (F-P03-02, F-P03-03) | Product owner + environment owner | D-03 · `docs/P03/P03_Step2_K02_Engineering_Validation.md` | M (with approved values), then S | BLOCKED — EXTERNAL DEPENDENCY |
| DV-02 | P03 · EL-K02 · EL-T18 (D-04) | Shared-secret identity, loopback path, no forwarded user token or DB credential (local) | Decision on the identity mechanism for the target topology; revalidate EL-T18 | Owner decision (F-P03-04) | Environment owner + technical reviewer | D-04 · same record | M, then S | BLOCKED — EXTERNAL DEPENDENCY |
| DV-03 | P03 · EL-K03 · EL-T01 (source baseline) | Clone vs ERP **snapshot** root: only 4 P01 host files changed (`step6_source_checkpoint.md`) | Reconcile with the **latest authorized ERP source**; record drift | Clone has no ERP history; latest source not yet supplied | Product owner + ERP owner (Mubashira) | I-02 | M | DEFERRED |
| DV-04 | P03 · EL-K03 · EL-T16 (provider, reader grants) | PostgreSQL reader grants and proofs on disposable DB (`step6_proof_*.txt`) | Provider confirmation; grants + proofs on the integration DB; **if SQL Server:** G-P02-10 scripts (09 / 11 / 14) and proofs | Provider not confirmed | Product owner + repository owner | I-03, G-P02-10 | M, then S | DEFERRED (SQL Server part conditional) |
| DV-05 | P03 · EL-K03 · EL-T21 (workload, timing) | Measurement tool prepared; local **tool check only** (`k03_t21_measure_local-tool-check.md`) | Measurement against approved budgets in an authorized environment | Needs D-03 and an approved environment | Environment owner | D-03, I-01 · `P03_K03_Preparation_Runbooks.md` §4 | S (M only as a tool rehearsal) | BLOCKED — EXTERNAL DEPENDENCY |
| DV-06 | P03 · EL-K03 · EL-T26 (disablement, recovery, rollback) | Server switch off → 404 and evaluator down → 503 with ERP unchanged (`k02_regression_*.md`, `k02_t24_workflow_*.md`) | Full drill D1–D9 incl. client build switch (F-P03-05), grant revoke, code rollback, timings | Needs the integration / target environment | Developer (execution) + environment owner (approval) | `P03_K03_Preparation_Runbooks.md` §5 | M (D1–D8 locally), then S | DEFERRED |
| DV-07 | P03 · EL-K03 · compatibility | Compatibility review and configuration inventory prepared | Runtime / config / interface checks on the integration environment | Needs the latest ERP source and environment | Developer + Mubashira | `P03_K03_Environment_Compatibility_Review.md` | M | DEFERRED |
| DV-08 | P03 · EL-K04 · EL-T27, EL-A01 | Synthetic oracles only (P02 closure §3) — **cannot** close EL-K04 | Approved real quotation, independent reproduction, business reviewer decision, product-owner acceptance | No approved real case, data route or reviewer | Product owner + business reviewer | I-05, D-09 | S | BLOCKED — EXTERNAL DEPENDENCY |
| DV-09 | P03 · EL-K05 · EL-T26 (controlled enablement) | — | Rollout authorization and scope; enabled / excluded user verification; first operational review; recovery evidence | Release authority not given | Product owner + environment owner | I-06, K02–K04 | S | NOT AUTHORIZED |

## 2. Carried conditional items

| ID | Item | Validated | Remaining | Owner | Status |
|---|---|---|---|---|---|
| DV-10 | G-P02-10 SQL Server grants and proofs (only if SQL Server is selected) | Step 2 grant script prepared, not run | Scripts for 09 / 11 / 14; run all proofs on a disposable SQL Server | Repository owner + developer | DEFERRED (conditional on I-03) |
| DV-11 | F-P03-05 client (build-time) vs server (runtime) switch behaviour | Server-off behaviour validated locally | Agreed disabled experience verified in the EL-T26 drill; fix only if release-blocking, within release scope | Developer + product owner | DEFERRED |
| DV-12 | Restricted financial fields (costs, customer exposure) | Default-off; scope tests (EL-T14) | Finance / access approval before enabling (P02-F2 … F5) | Finance + access owner | BLOCKED — EXTERNAL DEPENDENCY |

## 3. Observations (not gates)

| ID | Observation | Note |
|---|---|---|
| T-P03-01 | Optional request-log setting traces 403 / 401 denials (`k02_t25_denial_trace.md`, 10 / 10) | Optional operational observation, **not** a mandatory gate |
| O-P03-01 | Unattributed `0.0.0.0` listing on port 8090 in two early local runs | Recheck when the evaluator runs in the integration environment |
| O-P03-02 | ERP background job writes (`HrExpiryAlertBackgroundService`) can change the EL-T17 write counter | Account for it in integration regressions |
| E-P03-01 | ERP: `RentalOrders.GetById` open to any signed-in user | Reported to the ERP owner; no Intelligence change |

## 4. Accepted local evidence (preserved, not deferred)

P03 Step 2 local engineering (EL-T17, T18, T19, T20, T24, T25; 193 tests; regression 21 / 12 / 12) — **ACCEPTED** (Step 2 review). P01 and P02 closures — **ACCEPTED**. Business questions stay in `docs/Customer_Validation_Queue/`.

## 5. P04 – P06 items

See [P04_P06_Deferred_Items.md](P04_P06_Deferred_Items.md).
