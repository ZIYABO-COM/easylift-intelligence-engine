# P03 — Quotation Acceptance and Controlled Release: Entry Review (EL-W03-01) and Verification Plan

**Project:** EasyLift Intelligence Engine (FDE) · **Developer:** Nabeela · **Status:** entry review submitted; no behaviour changed
**Predecessor:** P02 ENGINEERING CLOSED — pass with accepted limitations (accepted commit `85e6d89cd749773eee6e3cb59ee3567c4cb56b34`, 7 Dec 2026)
**ERP reference:** `273a07b0d07cfd2f168c6cbc664336137bf72612` · private clone checkpoint `ccf2d3e14aa26ed282ee316743f32eadb4afcc4e` (local, never pushed; snapshot-based root `da9923dba564afde2358a2e9d5beb28eb2b57fe7`)
**Inputs read:** P03 phase post v1.0; P02 final review (closure acceptance and P03 entry authorization); P02 closure record `docs/P02/P02_Step6_Regression_and_Closure.md`; Gap Register; Customer Validation Queue; Delivery Pack v1.0: Release and Rollback Gates (EL-K01–K05, budgets, drill), Deployment and Operations, Acceptance and Regression Matrix (EL-T18–T27), Discovery and Decision Register (EL-D01–D10), Phase Delivery Map (P03); the current integration source in this repository.

---

## 1. Goal (from the P03 post)

The product owner can decide on the first release using **staged control evidence** and **one independently reproduced approved real quotation**, with a documented disablement path. P03 adds **no new features**: code changes are limited to reviewed release findings.

## 2. Reviewed baseline (candidate)

| Item | Value | State |
|---|---|---|
| Candidate source (public) | `85e6d89cd749773eee6e3cb59ee3567c4cb56b34` (`main`) | Accepted P02 checkpoint |
| Candidate integration (private clone) | `ccf2d3e14aa26ed282ee316743f32eadb4afcc4e` | Developer-reported, local; 35 intelligence-owned files + 4 P01 manifest host files |
| Evaluator | Same public commit (`evaluator/`), rule set `EL-QUOTE-1.0` | Unchanged since P02 closure |
| Contract | v1 (`contracts/v1`), unchanged since P01 | — |
| Tested provider | PostgreSQL 18, disposable `easylift_intel_test` | **Not** the staging or production provider until confirmed |
| Source provenance | Clone root is a snapshot of ERP `273a07b` (no ERP history) | Accepted limitation; must be reconciled with the deployment baseline (§5, item 1) |

**Drift check at entry:** no source change since `85e6d89`. Material drift against the real deployment baseline cannot be checked yet: the current deployed ERP branch / commit is not known to this work (input I-02).

## 3. Entry gate (P03 post §4)

| Entry requirement | State | Evidence / owner |
|---|---|---|
| Reviewed P02 closure | **Met** | P02 final review, 7 Dec 2026 |
| Pinned candidate | **Met** (engineering) | §2 |
| Approved staging environment | **Missing** | Environment owner |
| Approved provider (staging / production DB) | **Missing** | Product owner + repository owner (EL-D10) |
| Approved workload limits (budgets) | **Missing** | Product owner + environment owner (Release Gates §3) |
| Real-case data route (approved real quotation, access route) | **Missing** | Product owner + business reviewers (EL-K04) |
| Named reviewers (technical, environment, business) | **Partly** — technical reviewer known (Unni); environment owner and business reviewers not named | Product owner |
| Rollout authority | **Missing** (only needed for EL-K05) | Product owner + environment owner |

**Conclusion:** EL-K02 (engineering validation) can proceed now in the local disposable environment. EL-K03, EL-K04 and EL-K05 are **blocked** until the missing inputs in §6 are supplied. Nothing will be deployed, enabled or run on real data until then.

## 4. Gate-by-gate plan and current code facts

### EL-K02 — Engineering validation (EL-W03-02) · can start now (local)

| Case | What the matrix requires | What exists today (code fact) | Plan in P03 |
|---|---|---|---|
| EL-T02–T17, T22, T23 | Cumulative P01 / P02 cases | Passed at P02 closure (177 .NET, 94 Python, runtime 13/4/4, UI S01–S10) | Build a **cumulative test index** mapping every K02 case to test names and evidence; rerun at the end |
| **EL-T18** private identity | Only the approved .NET identity and network path succeed; wrong identity / audience, unauthenticated and public-network callers fail; no ERP credentials or user tokens in the payload | Evaluator accepts a static shared secret in `X-Service-Token` (`service.py`); refuses all calls when the secret is unset; started on `127.0.0.1` locally. `EvaluatorHttpClient` never forwards the user's token. **No audience / workload identity.** | Local negative tests (no token, wrong token, token in the wrong header, non-loopback bind refused by run config) + payload inspection test (no bearer, no connection string). **Finding to record:** the deployment guide prefers platform workload identity with audience validation; a shared secret "requires review before release" (Deployment §1) → decision needed (input D-04) |
| **EL-T19** input bounds | Malformed payload, out-of-bounds dates, unsupported version, throttled workload → 400 / 429 with safe guidance; rejected requests do not call downstream | 400 for invalid body, body > 4 KB (`MaxBodyBytes`), end before start, window > 366 days (`MaxScenarioDays`), wrong `schemaVersion`. **No 429 / rate limit** (P01-Q3 fallback: none in the engineering slice; recommendation `docs/P01/G3-2_rate_limit_recommendation.md`) | Tests that each 400 case makes **no** read and **no** evaluator call. 429: **blocked on an approved rate / concurrency limit** (input D-03); implement only after the value is approved, as a reviewed release finding |
| **EL-T20** failure and recovery | Evaluator off, source read failure, deadline, restore → safe 503; fresh request works after recovery | 503 for evaluator down (runtime 4/4) and failed source reads (`EL_T12_*`); evaluator HTTP timeout from `Intelligence:EvaluatorTimeoutSeconds`. End-to-end deadline and DB query timeout **to be verified** | Add a recovery run (down → 503 → restore → 200, same decision) and a deadline test (slow evaluator > timeout → 503, no partial answer). If no DB command timeout exists, record it as a release finding |
| **EL-T24** native workflow regression | Quote detail, review / approval, conversion and order detail match baseline with intelligence off, on and evaluator unavailable; mutations only on isolated fixtures | Only GET quotation (R0 / R9) is checked so far | New fixture-based run on `easylift_intel_test`: approve and convert a **TST** quotation and open the resulting order in each of the three modes; compare status codes and role checks with intelligence off |
| **EL-T25** logs and traces | Correlation and useful metadata present; no payloads, secrets, financial facts or PII in logs or shared artifacts | Server logs correlation ID + error type on rejection / unavailability; evaluator uses the uvicorn access log | Capture API and evaluator logs for success, denial (403) and downstream failure (503); scan them for amounts, names, tokens and bodies; record a redacted sample |

**K02 decision owner:** independent technical reviewer.

### EL-K03 — Staging readiness (EL-W03-03) · blocked

Needs an approved staging environment, its DB provider, deployed identity and approved budgets. Then: version parity (deployed commits = candidate), staging reader grants and denied-write proof on the staging provider, **EL-T21** (normal and upper-bound workload, p95, timeout, cancellation against signed thresholds), **EL-T26** disablement / rollback drill (Release Gates §4), and a rerun of the environment-sensitive K02 cases. If the staging provider is SQL Server, **G-P02-10** must be closed first (missing scripts for `09`, `11`, `14`, then proofs).

**Known finding for EL-T26 (to verify in staging):** the client switch `VITE_INTELLIGENCE_ENABLED` is a **build-time** value, while the server switch `Intelligence:Enabled` is runtime. With the server off and the client built on, the panel shows "Rental Decision is not available for this quotation" (404 message) instead of the disabled experience. The drill must show the agreed behaviour; changing it would be a reviewed release finding.

### EL-K04 — Approved real case (EL-W03-04) · blocked

Needs one approved real quotation, an approved access route to its data, the business reviewer(s) and the product owner. Then pin the quote revision, service dates, inputs and rules; independently reproduce the material output (hand calculation as in the P02 oracles); record the reviewer's supported next action (**EL-T27**). Synthetic fixtures cannot close this gate.

### EL-K05 — Controlled enablement (EL-W03-05) · blocked

Needs K02–K04 decisions, product and environment approval, the approved user scope and excluded users. Then enable, verify enabled and excluded users and native behaviour, and record the first operational review (**EL-T26**). Until then the feature stays off (both switches default off; approval switches for costs / exposure stay off).

## 5. Carried items from P02 (accepted limitations)

| # | Item | P03 handling |
|---|---|---|
| 1 | Source provenance: clone has a snapshot root, not ERP history | Reconcile the clone's 4 host files + 35 intelligence files against the **intended deployment baseline** once its branch / commit is supplied (input I-02); record drift before K03 |
| 2 | G-P02-10 SQL Server prepared only | Blocks K03 only if the staging / production provider is SQL Server |
| 3 | G-P02-03 driver / certificate readiness not sourced | Fallback `pending` stays; business reviewers see it in the real case |
| 4 | Finance policies (P02-D5, D7; EL-D05, D06) | Costs / exposure switches stay **off** unless Finance approves field scope (P02-F4, F5) |
| 5 | Customer Validation Queue (P01 7 open, P02 30 open) | Kept separate; questions that block the declared release scope are listed in §6 |
| 6 | F-P02-01/02/03 ERP findings | Reported only; no Intelligence scope change |
| 7 | G-P02-08 | Recorded as **Closed — superseded** (historical documentation limitation) in this update, per the P02 final review |

## 6. Missing inputs and decisions (blockers)

| ID | Needed input or decision | Owner | Blocks |
|---|---|---|---|
| I-01 | Approved staging environment: topology, where the private evaluator runs, network path | Environment owner | K03, K05 |
| I-02 | Deployment baseline: ERP branch and commit to deploy onto, and access to compare the clone against it | Product owner + ERP repository owner (Mubashira) | Provenance reconciliation, K03 |
| I-03 | Staging / production DB provider (PostgreSQL or SQL Server) | Product owner + repository owner (EL-D10) | K03 (and G-P02-10) |
| D-03 | Approved budgets: p95 target, hard deadline, DB / evaluator timeouts, max window, payload, concurrency / rate limit | Product owner + environment owner | EL-T19 (429), EL-T21, K03 |
| D-04 | Private service identity mechanism: keep the shared secret (reviewed) or use platform workload identity with audience | Environment owner + technical reviewer | EL-T18 final, K03 |
| I-04 | Named reviewers: environment owner, business reviewer(s) (Commercial / Operations / Finance as applicable) | Product owner | K03, K04 |
| I-05 | One approved real quotation, its access route and data-handling rule for evidence | Product owner + business reviewer | K04 (EL-T27) |
| D-09 | Role-to-record and field scope for the release (who gets `Intelligence.QuotationPreview.View`; whether costs / exposure are in scope) | Product owner + access owner (EL-D09; P01-Q1, P02-F1…F6) | K04 scope, K05 |
| I-06 | Rollout authority and approved enablement scope (users / roles, excluded users) | Product owner + environment owner | K05 |

Business decisions EL-D01–D06 keep their approved fallbacks for the declared release scope; any that the real case shows would change the decision are recorded as a named blocker in K04.

## 7. Step plan

| Step | Work item | Content | Can start |
|---|---|---|---|
| 1 | EL-W03-01 | This entry review; Gap Register G-P02-08 disposition | Now (this commit) |
| 2 | EL-W03-02 | K02 cumulative index + new local cases EL-T18, T19 (except 429), T20 recovery / deadline, T24 native workflow, T25 log scan; findings fixed only if they affect the release | After this review is accepted |
| 3 | EL-W03-03 | K03 staging readiness, EL-T21, EL-T26 drill | After I-01, I-02, I-03, D-03, D-04, I-04 |
| 4 | EL-W03-04 | K04 real case, EL-T27 | After K03 and I-05, D-09 |
| 5 | EL-W03-05 | K05 controlled enablement | After K04 and I-06 |
| 6 | EL-W03-06 | Review and close: evidence, source checkpoint, next dependency | After the gates are decided (or recorded as pending) |

## 8. Boundaries kept

No new features, no autonomous ERP transactions, no financial ranking, no architecture change, no change to ERP code beyond reviewed release findings, no real customer data, no staging deployment and no enablement without the approvals above. The original ERP folder and shared databases are not touched; local work uses only `easylift_intel_test`.
