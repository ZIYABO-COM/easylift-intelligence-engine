# P03 Step 3 — EL-K02 follow-up (Step 2 review §4–§5) and EL-K03 preparation (§7)

**Status:** review items completed in the local environment; EL-K03 **preparation only** — nothing executed in staging. **EL-K02 remains PENDING** on owner decisions D-03, D-04 and the operational trace setting below.
**Candidate:** unchanged since `6034bb9` (no product code change in this step; documentation, scripts and one SQL comment only).

---

## 1. Step 2 review §4 — snapshot comment aligned

`integration/db/postgres/04_state_snapshot.sql` now states the corrected execution identity: run as `postgres` in a **read-only session** (`default_transaction_read_only=on`) with `ON_ERROR_STOP`, never as `easylift_intel_reader`; it explains why (G-P02-09 column grants) and records that the P02 Step 6 runtime reports contain **no** EL-T17 rows. The P02 reports are preserved unchanged; the corrected P03 runs (`k02_regression_on.md` 21 / 21, `_evaluator-down.md` 12 / 12, `_feature-off.md` 12 / 12) are the EL-T17 proof.

## 2. Step 2 review §5 — trace for 403 / 401 denials

**Finding from the ERP source (read only):** the ERP's `EndpointPermissionFilter` refuses a caller without the required permission with 403 and a `requiredPermission` body, but writes **no** log line for an ordinary denial (it logs only actions missing from the permission map). The standard ASP.NET Core request log (category `Microsoft.AspNetCore.Hosting.Diagnostics`, Information) would record every finished request, but the ERP `appsettings.json` sets `Microsoft.AspNetCore` to `Warning`, so it is **off by default**. Denials of the Intelligence preview therefore leave no trace in the default configuration.

**Mechanism verified (configuration only, no code and no authorization change):** `Logging:LogLevel:Microsoft.AspNetCore.Hosting.Diagnostics = Information` (here set by the environment variable `Logging__LogLevel__Microsoft.AspNetCore.Hosting.Diagnostics` through `scripts/dev_start_api.ps1 -RequestLog`).

| Check | Result |
|---|---|
| D1 statuses: quote-only user / not signed in / admin | 403 / 401 / 200 |
| D2 one "Request finished" line for the 403 (method, path, status, duration) | 1 — Pass |
| D3 one line for the 401 | 1 — Pass |
| D4 one line for the allowed 200 (contrast) | 1 — Pass |
| D5 Intelligence outcome line only for the request that reached Intelligence | 1 — Pass |
| S1–S5 no passwords, bearer tokens or request body in the log lines | 0 — Pass |

Evidence: `docs/P03/evidence/k02_t25_denial_trace.md` (10 / 10). **Limit of this mechanism:** the request line gives time, method, path (with the quotation ID), status and duration; it does not name the user and carries no Intelligence correlation ID (the request never reaches Intelligence). Matching a reported denial is by time and quotation. Enabling it in staging / production is an **environment configuration decision** (T-P03-01); it also logs all other ERP requests at Information, so log volume and retention belong to the environment owner.

## 3. Step 2 review §7 — EL-K03 preparation (not staging verification)

| Item | Delivered | Executed? |
|---|---|---|
| Staging validation runbook, compatibility checklist, budget-configuration plan, disablement / rollback drill | `docs/P03/P03_K03_Preparation_Runbooks.md` | **No** — preparation only |
| Workload measurement procedure and tool (EL-T21) | `scripts/p03_k03_t21_measure.ps1` | Local **tool check** only: `docs/P03/evidence/k03_t21_measure_local-tool-check.md` (labelled "not staging evidence"; no budget comparison) |

Tool-check observation: the local preview completed in about 15 ms (p50), faster than the 50 ms caller-cancellation timer, so the cancellation step was **not exercised** in that run; the tool now says so explicitly and advises choosing the cancellation time below the measured p50. Cancellation behaviour itself is proved by the .NET test `Cancelled_request_is_cancelled_not_turned_into_503` (Step 2).

**Prepared approach for F-P03-03 (no values, nothing implemented):** the ERP already runs the ASP.NET Core rate limiter (`UseRateLimiter`, 429 rejection, used for login and password reset). Once D-03 gives the limit, a named Intelligence policy can be added from the Intelligence registration (`Configure<RateLimiterOptions>`) and applied with `[EnableRateLimiting]` to the Intelligence controller only — no host file change.

## 4. EL-K02 status after this step (aligned with the revised Step 2 review)

The revised Step 2 review accepted F-P03-01 and F-P03-06 and states that **no additional middleware-logging enhancement is required** and that the snapshot comment was routine maintenance. Therefore:

| Criterion | State |
|---|---|
| EL-T17 / T18 / T19 / T20 / T24 / T25 engineering evidence | Accepted (Step 2 review) |
| EL-T25 denial trace (§2) | Kept as evidence; recorded as an **optional** operational gap T-P03-01 for later assessment — **not** an EL-K02 criterion |
| EL-T19 429 / workload limit; EL-T20 deadline and timeouts | Open — D-03 |
| EL-T18 final identity | Open — D-04 |

**EL-K02 remains PENDING on D-03 and D-04 only**, followed by the affected revalidation (EL-T18, T19, T20, T25 and the full regression). Accepted engineering work is not reopened unless that validation reveals a material defect.

## 5. Further EL-K03 preparation

`docs/P03/P03_K03_Environment_Compatibility_Review.md` — components and runtimes, configuration inventory (names only), interface compatibility rules and the known compatibility risks to check first. Preparation only.
