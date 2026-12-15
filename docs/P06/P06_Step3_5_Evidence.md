# P06 — EL-W06-03 … EL-W06-05 implementation evidence (consolidated submission)

Submitted together as approved in the EL-W06-02 review, with the evidence of each work item kept separate. Disposable environment only (`easylift_intel_test`, grant 30, fixtures 31, local API and evaluator). Nothing deployed. EL-W06-06 (closure) follows.

**Baseline:** contract `portfolio-queue v1` rev 1.1 (accepted with two clarifications, public `a3a6e82`), P06-A5 option A; ERP reference `273a07b`; P05 accepted baseline `44e3184` / clone `0f37ae9`. P01 – P05 contracts, rules, services and views unchanged.

## EL-W06-03 — Scoped selection, source reuse, rules, validation

| Item | Evidence |
|---|---|
| Rules `EL-QUEUE-1.0` | `evaluator/src/easylift_evaluator/queue_engine.py`; private route `/internal/v1/portfolio-queue:evaluate` (token; shape + semantic checks of the input and of its own answer) |
| Independent oracle | Python: all 18 hand-calculated cases Q01 – Q18 equal the engine answer; example 03 → 04 exactly (`test_queue_engine.py`). Cross-language: .NET input → Python engine → .NET validator in `PortfolioQueueServiceTests` (Q01 – Q18, canned dated quotation results where contract §2.3 requires them) |
| Selection (§3.2) | `IntelligenceQueueReadStore`: open (Draft, Sent, PendingSalesReview, SalesApproved, Approved), latest, rental quotations with Valid Until ≥ the assessment day; billable orders; bound 20 per active source (40 with one). DB tests on fixture 31: S01 – S03 (Converted, Revised, older revision, Sales type, deleted, expired, Draft / deleted order excluded) |
| Source reuse (§2.1) | Each candidate through the accepted P01 / P02 quotation preview (no scenario, pinned revision) or the P04 order preview (default window) **as the same caller**; failure / 409 / degraded result → `not_assessed` with its reason, never a finding |
| Opaque input (§2.2) | `QueueSignalMapper` / `QueueInputBuilder`: anchor keys A1…, plan refs P1…, codes, periods; no number, id, customer, unit, amount, text or link (tests) |
| .NET validation (§7) | `QueueEvaluationValidator` (mirrors `check_queue_evaluation_semantics`); unsafe answers → 503 (tests) |
| Reader grant | One column: `Quotations.ValidUntil` (`30_reader_grants_p06_queue.sql`; 9 readable columns, no table-level privilege) — G-P06-03 |

## EL-W06-04 — Endpoint, permission, page

| Item | Evidence |
|---|---|
| Endpoint | `POST /api/intelligence/v1/portfolio-queue:query` (`IntelligencePortfolioQueueController`, `PortfolioQueueService`); feature flag; 4 KB body; `no-store`; source access built with the same rules as the P01 / P02 and P04 controllers |
| Paging (§6 rev 1.1) | `QueuePageTokens`: HMAC-SHA256, bound to user, source permissions / switches, normalized filters, rule version and assessment day; key derived from the reader connection string (server-only) |
| Permission | `Intelligence.PortfolioQueue.View`, default deny; host lines by `scripts/p06_host_lines.ps1`: map +1, catalog +5, `App.tsx` route + import +2, `AppLayout.tsx` navigation +1 (import path corrected once in the clone; script fixed — G-P06-05) |
| Page | `PortfolioQueuePage.tsx` at `/intelligence/review-queue`: filters, finding / next check / reviewer, server-built links, loading / partial / no-source / verified-empty / unavailable states, paging with restart on 400, limitations, "not saved" |

## EL-W06-05 — EL-T31, paging, failure, regression, EL-T17

| Item | Evidence |
|---|---|
| .NET tests | **465 passed, 0 failed** (402 P01 – P05 + 63 P06) |
| Python tests | **373 passed** (336 P01 – P06 Step 2 + 37 P06) |
| Live API checks | `docs/P06/evidence/step5_api_checks.md`: **43 / 43 Pass** — 401 / 403 (names `Intelligence.PortfolioQueue.View`) ; queue-only → `no_sources_in_scope`; broad: TP6-RO-02 `verified_gap` / Finance before TP6-QT-01 `dates_unverified` / Sales (basis `valid_until`), TP6-RO-01 omitted, latest revisions only, selection negatives absent, counts `assessed_candidate_set`, partial + `bound_reached`, no customer / amount / unit / invoice text, `no-store`; narrow: order source not queried or counted, TP6-QT-01 group identical to broad; Finance and Quotation filters; paging at 7 continuous with identical counts; token of another caller, other filters, narrow caller, modified and random token → 400; own token → page 2 at position 8; 400 cases; repeated queries identical; P01 / P02, P04, P05 regression 200; host lines present |
| Saved answers | `docs/P06/evidence/api_*.json` (6), each checked against the schema and `check_queue_result_semantics`: **6 / 6 Pass** |
| Regression + EL-T17 | `step5_regression_on.md` **22 / 22** (repeated + concurrent queries one identical list; P01 / P02, P04, P05 previews 200; 10 tables + write counters unchanged); `step5_regression_evaluator-down.md` **17 / 17** (every query 503 `temporarily_unavailable`, never an empty list); `step5_regression_feature-off.md` **16 / 16** (404); native rental order API 200 in every mode |

## Findings

- **G-P06-03 (fixed):** reader could not read `Quotations.ValidUntil` → one column granted.
- **G-P06-04 (accepted, by design):** stateless queue re-assesses up to 40 candidates per page; budget 25 s, later candidates `deadline_exceeded` (partial).
- **G-P06-05 (open until reconciliation):** client route / navigation host lines are copied from the rental-order lines; first run produced a wrong import path in the clone (fixed there; script corrected).
- Fixture correction during the run: `QuotationNumber` is unique in the ERP, so the TP6 revision rows have their own numbers (`TP6-QT-03-R1`, `TP6-QT-05-R1`); the chain is `OriginalQuotationId`. No code change.
- Business questions P06-A1 – C1 stay open; engineering fallbacks labelled `rules_unconfirmed`. Dated-quotation full-path verification stays outstanding (G-P06-01).

## Not done here (by design)

No staging / production deployment; no customer data; no stored queue, job, assignment, notification, severity score or ERP write.
