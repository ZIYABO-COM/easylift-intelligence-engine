# P06 — `portfolio-queue v1` contract (EL-W06-02)

**Status:** accepted in the EL-W06-02 review with two clarifications, recorded in this revision. P06-A5 **option A approved** as the conservative engineering fallback. No endpoint, read, rule or UI exists yet (EL-W06-03 … 05).
**Revision 1.1 (EL-W06-02 review §5, §6):** page tokens bound to the caller's authorization context and normalized filters (§6); count scope explicit — `counts.basis = assessed_candidate_set` (§4.6); oracle Q18 and API cases S09 – S15 added.
**Delivered in this step:** this document; JSON Schema `contracts/portfolio-queue-v1/portfolio-queue-v1.schema.json` (+ identical packaged copy in the evaluator); four examples; the independent oracle `contracts/portfolio-queue-v1/fixtures/EL-S12_oracle_cases.json` (18 evaluator cases Q01 – Q18, 15 selection / API cases S01 – S15, 2 differential pairs); contract checks `evaluator/src/easylift_evaluator/queue_contract.py` and tests `evaluator/tests/test_queue_contract.py`.
**Rules:** EL-R07 – EL-R09; scenario EL-S12; acceptance EL-T31 (EL-A06, EL-A07); permissions EL-P02, EL-P05. Fallbacks: entry review §5 – §7 (revised, see §2.3) and `docs/Customer_Validation_Queue/P06_Business_Questions.md` — **engineering fallbacks, not customer-approved policy** (limitation `rules_unconfirmed` on every result).
**Unchanged:** quotation `assessment v1` / `EL-QUOTE-1.0`; `order-performance v1` / `EL-ORDER-1.0`; `order-extension v1` / `EL-EXT-1.0`; their endpoints, views, permissions and behaviour; ERP transactional authority.

---

## 1. Endpoints

| Boundary | Endpoint | Messages | Owner |
|---|---|---|---|
| Browser → EasyLift API | `POST /api/intelligence/v1/portfolio-queue:query` | `portfolio_queue_request` → `portfolio_queue_result` or `problem` | .NET API |
| API → private evaluator | `POST /internal/v1/portfolio-queue:evaluate` (header `X-Service-Token`) | `portfolio_queue_input` → `portfolio_queue_evaluation` or sanitized `problem` | Python evaluator |

Synchronous, bounded, side-effect-free. HTTP 200 creates and changes no record (EL-T17). `Cache-Control: no-store`. Nothing is saved: no stored queue, no background job, no assignment (P06 §7).

## 2. Sources

### 2.1 Reuse as the same caller
For every candidate, .NET calls the **existing** services exactly as the caller's own detail page would:
- quotation: the P01 / P02 quotation preview, **without a scenario** (no user input exists in a queue);
- rental order: the P04 order-performance preview with `window: null` (the assessment month, P04 default).

The caller's permissions, approval switches and field scope apply unchanged. A finding exists for the caller only if the caller's own detail view would show it (EL-P05). The P05 extension preview is **not** a source (it needs a proposed day typed by a user); P03 adds no finding type.

### 2.2 What reaches the evaluator
Only **opaque keys and codes**: anchor key `A1…`, anchor type, a .NET-assigned tie-break rank, plan states and reason codes, next-action code, segment periods, states and next checks, and the quotation's Valid Until date as a fallback decision date. **No** document number, record id, customer, supplier, investor, unit, amount, rate, link or free text (schema `additionalProperties: false`; test `test_internal_input_carries_no_identifiers_names_or_amounts`).

### 2.3 Correction found in this step — quotations store no service dates
The entry review (§3) assumed a quotation could be assessed on its own requirement dates. **The ERP stores no quotation service dates:** `Quotation` has `QuotationDate` and `ValidUntil` only (Valid Until is not a rental period — P00), `QuotationLine` has no dates, and the linked `Enquiry.ExpectedDate` is a single undefined date. The P01 builder already records "No service dates are set" and every plan returns `insufficient_evidence` / `dates_unverified`, next action `confirm_requirements`.

**Consequence.** Through the real path the queue can list an open quotation only with the finding *"service dates not set → confirm requirements (Sales)"*. The EL-S12 quotation findings (*return unconfirmed*, *supplier unconfirmed*) need a **dated** quotation result. Without an approved date basis they are reproducible only with a **canned quotation result** in the .NET service tests (cases marked `service_level_canned_quotation`), the same technique as the P05 canned evaluation (C10Answer). Rental-order findings are fully end to end.

**Owner decision (P06-A5): option A approved for engineering** (EL-W06-02 review §4). Valid Until is used **only** as an explicitly labelled queue-ordering fallback (`decisionDateBasis = valid_until`), never as rental-availability evidence. Dated-quotation full-path verification is an outstanding source-dependent limitation (G-P06-01). No new ERP date derivation; quotation rules unchanged; quotation capability stays in P06.

| Option | Effect | Change type |
|---|---|---|
| **A — approved** | Quotation findings through the real path = what an undated assessment shows (`dates_unverified`, `requirement_unresolved`); EL-S12 quotation half proven at service level with typed canned results; orders end to end. Limitation `quotation_dates_not_stored` on the result | None — no new rule, no new read |
| B — approve a read-only date basis (for example the linked enquiry's Expected Date as a start) | Dated quotation findings end to end | **New business rule** — needs owner approval and a defined end date; not proposed by engineering |
| C — defer quotation findings until the ERP stores service dates | Queue lists rental orders only in P06 | Scope reduction — needs owner approval |

The contract shape is **the same for A, B and C** (`serviceWindowStart` is nullable); only the candidate data changes.

## 3. Public request — `portfolio_queue_request`

| Field | Type | Rule |
|---|---|---|
| `kind` | `"portfolio_queue_request"` | required |
| `schemaVersion` | `"1.0"` | required; anything else → 400 |
| `filters.anchorTypes` | subset of `quotation`, `rental_order` | optional; empty = both |
| `filters.reviewerFunctions` | subset of `sales`, `operations`, `procurement`, `finance`, `commercial_review` | optional; empty = all |
| `pageSize` | 1 – 20 | optional; default 20 |
| `pageToken` | opaque URL-safe string ≤ 512 | optional; from the previous page; invalid, altered or from another rule version → 400 |

Nothing else is accepted (`additionalProperties: false`): no sort field, search text, customer, date range or "include hidden" flag → 400.

### 3.1 Authorization
| Capability | Needs | Without it |
|---|---|---|
| Queue | `Intelligence.PortfolioQueue.View` (new, default deny) | 403 |
| Quotation source | + `Intelligence.QuotationPreview.View` and `Sales.Quotations.View` | source `not_in_scope`: not queried, not counted |
| Order source | + `Intelligence.OrderPerformance.View` and `Sales.RentalOrders.View` | source `not_in_scope`: not queried, not counted |
| Feature switch off | — | 404 (P01 – P05 pattern) |

Record scope = the ERP's own rule at `273a07b`: every non-deleted record the caller may view (no owner filter exists; P06-B2). Scope is resolved **before** selecting, assessing, grouping, counting, ordering, paging and linking.

### 3.2 Candidate selection (.NET, bounded read)
| Source | Candidate | Pre-assessment order (for the bound) |
|---|---|---|
| Quotation | Not deleted; `QuotationType = Rental`; status Draft, Sent, PendingSalesReview, SalesApproved or Approved (**Revised** is excluded: the ERP sets an older revision to Revised when a new revision is created, so it is superseded); the **latest** revision of its chain; Valid Until null or ≥ assessment date | Valid Until (null last), quotation number, id |
| Rental order | Not deleted; P04 status class **billable** (Active, ReturnDue, Returned, FinalBilling) | Rental start date, order number, id |

**Bound (P06-C1):** 40 candidates per request — 20 per source when both sources are active, 40 when one is. `candidatesFound > candidatesSent` → `boundReached`, result **partial**. The tie-break rank is the candidate's position by (document number, id) within its type.

**Not assessed:** a candidate whose source preview fails (503, deadline, 409) or whose quotation result carries `data_stale` / `source_unavailable` is sent as `not_assessed` with its reason. It is never a finding and never "nothing to do"; the result is **partial**.

## 4. Rules EL-QUEUE-1.0 (evaluator, implemented in EL-W06-03)

### 4.1 Actionable
A candidate is listed only when it has at least one finding after the filters.

### 4.2 Quotation findings
1. No next action → not actionable.
2. Next action `review_supported_plan` (a feasible plan exists) → not actionable.
3. Next action names a plan → the **decision plan**. Each of its reasons in the table below is a finding; reasons of other plans are **not** findings (Q01: the owned plan's `equipment_conflict` is not listed).
4. Next action names no plan (`review_alternatives`, every plan infeasible) → the mapped reasons of all plans; none mapped → one finding `no_feasible_plan`.
5. Decision plan with no mapped reason → one finding `plan_conditions_unconfirmed` with the result's own next action (Q12).
6. One finding per (quotation, code).

| Quotation reason | Next check | Reviewer function |
|---|---|---|
| `dates_unverified`, `requirement_unresolved` | `confirm_requirements` | Sales |
| `equipment_conflict`, `incomplete_coverage` | `review_alternatives` | Sales |
| `return_unconfirmed` | `confirm_return` | Operations |
| `equipment_fit_unconfirmed`, `maintenance_unconfirmed`, `driver_readiness_unconfirmed`, `site_clearance_unconfirmed` | `verify_operations` | Operations |
| `supplier_unconfirmed` | `confirm_supplier` | Procurement |
| `unsupported_supply_class`, `commercial_basis_unconfirmed`, `material_cost_missing` | — information only, never a finding (no financial findings in the queue) | — |
| `data_stale`, `source_unavailable` | — candidate `not_assessed` (`source_degraded`) | — |

### 4.3 Rental-order findings
A segment is actionable when its next check is **not** `none` or `await_period_end`. One finding per (order, segment state, next check); the finding code is the segment state. `covered_confirmed` and `period_open` are never findings; `covered_alternate` only with an actionable next check (Q17).

### 4.4 Reviewer-function table (complete; depends only on the next check)
| Next check | Function |
|---|---|
| `confirm_requirements`, `review_alternatives` | `sales` |
| `confirm_return`, `verify_operations`, `select_unit_on_order`, `link_deployment_to_order`, `approve_timesheet` | `operations` |
| `confirm_supplier` | `procurement` |
| `confirm_draft_invoice`, `review_overlapping_invoices`, `verify_alternate_coverage`, `check_billing_record` | `finance` |
| `verify_commercial_terms` | `commercial_review` |

These assignments are **engineering fallbacks** (P06-A3). Test `test_every_finding_next_check_has_exactly_one_reviewer_function` keeps the table complete.

### 4.5 Decision date and ordering (no severity score)
| Anchor | Decision date | Basis |
|---|---|---|
| Quotation with a service window | window start | `service_window_start` |
| Quotation without (the real path, §2.3) | Valid Until | `valid_until` |
| Quotation without either | none | `none` |
| Rental order | start of the earliest actionable segment | `earliest_actionable_period` |

Groups are ordered by **decision date (missing last), then quotation before rental order, then tie-break rank** (document number, then id). Findings inside a group: reviewer function (Sales, Operations, Procurement, Finance, Commercial review), then code. Ordering basis = "earliest decision first" (P06-A4); no priority, rank or severity is computed or shown.

### 4.6 Counts, completeness, limitations
- **Counts** are computed from the **permitted, filtered** findings of the **assessed candidate set** only: `basis` (always `assessed_candidate_set`), `groups`, `findings`, `byReviewerFunction`. Identical on every page of the same evaluated set.
- **Count scope (review §6).** Counts and positions describe the authorized candidates actually assessed in this request (at most 40). When `boundReached` is true they are **not** totals for the ERP portfolio, and the result is `partial`. The UI labels them accordingly ("N items among the records checked") and never shows a partial or failed result as an empty portfolio (Q08 – Q10, Q18).
- **Completeness:** `no_sources_in_scope` (neither source in scope — distinct from an empty queue); `partial` (a bound was reached or a candidate was not assessed); otherwise `complete`. Only `complete` with zero groups is a **verified empty** queue.
- `candidatesAssessed` and `notAssessed` count only candidates in the caller's own scope.
- **Limitations:** `rules_unconfirmed` (always), `source_not_in_scope`, `bound_reached`, `candidates_not_assessed`, `quotation_dates_not_stored` (an assessed quotation without service dates).

## 5. Public result — `portfolio_queue_result` (one page)
Per group: `position` (1-based over the whole queue), `anchor {type, number, revision (quotation only), status, link}`, `decisionDate`, `decisionDateBasis`, `findings[] {source, code, nextCheck, reviewerFunction}`. Plus `counts`, `completeness`, `page {pageSize, returned, nextPageToken}`, `limitations`, `assessedAt`, `assessmentDate`, `timezone: Asia/Dubai`.

**Field scope (P06-B1 fallback):** document number, revision, status, codes and next checks only. **No** customer, amount, rate, supplier or investor identity, unit, plate, evidence text or free text — the schema has no such field, so a leak is a contract failure (negative tests). The UI turns codes into fixed labels.

**Links:** built by the server from the anchor id only — `/quotations/{id}`, `/rental-orders/{id}`. Never from the evaluator. Opening the link runs the detail page's own checks again.

## 6. Paging (rev 1.1 — authorization-safe, stateless)
- **Token content:** the last group's ordering key (decision date, anchor type, document number, id), the rule version, the assessment date, a hash of the **normalized filters** (sorted anchor types and reviewer functions) and a hash of the **caller's authorization context** — user id, the queue and source permissions of §3.1, and the approval switches / permissions that change what a source shows (P02 scope switches, `Purchase.SubRentalOrders.View`, P04 finance scope). Signed by the server (HMAC-SHA256, key derived from existing server configuration; never sent to the evaluator). No server-side state, no stored queue, no new service.
- **On every use** the server recomputes both hashes for the current caller and request and verifies the signature, rule version and assessment date. Any mismatch → **400 `invalid_request`** ("the list changed — start again"), and nothing from the token's queue is returned. Covered: another caller (S09), different filters (S10), a changed permission or switch (S11), modified / random / old tokens (S12). The token never carries findings, counts or anything not already on the caller's page, and the API never echoes its contents.
- **Stable within an evaluated set:** with unchanged data, permissions and filters, the same 40 candidates are selected and evaluated in the same order, so page *n + 1* starts exactly after the last key of page *n* — no group is skipped or repeated (Q18 / S13). Positions continue from the token.
- **No frozen snapshot is claimed:** a record changed between requests may move or disappear. The UI handles a 400 by restarting at page 1 with a short notice; native ERP pages are unaffected (S15).

## 7. Validation (.NET, before anything is shown)
The evaluation is rejected (safe 503, P04 / P05 pattern) unless: every anchor key is known and assessed; every finding is supported by that candidate's own signals and matches the reviewer-function table; decision dates follow §4.5; the order follows §4.5; counts, completeness and limitations equal the values recomputed from the input; filters are respected (`check_queue_evaluation_semantics`, mirrored in .NET in EL-W06-03).

## 8. Errors
`problem` codes as P01 – P05: 400 `invalid_request`, 401, 403, 404 (feature off), 429, 503 `temporarily_unavailable` (evaluator answer invalid or unavailable for the whole request). A failure of one candidate's source is **not** a 503: that candidate is `not_assessed` and the page is partial.

## 9. Independent oracle (hand-calculated)
`fixtures/EL-S12_oracle_cases.json`, assessment date 20 Jan 2027. Main cases:

| Case | What it proves | Path |
|---|---|---|
| Q01 | EL-S12 / EL-T31: Q1 = one group, two findings (Operations, Procurement); O1 omitted; O2 verified gap (Finance); order O2 → Q1 | canned quotation |
| Q02 | Narrow caller (no order capability): Q1 group identical to Q01; nothing derived from O1 / O2 | canned quotation |
| Q03 / Q04 | No source in scope vs verified empty | end to end |
| Q05 / Q06 | Real undated quotation: `dates_unverified` (Sales), decision date = Valid Until / none (last) | end to end |
| Q08 – Q10 | Degraded result, evaluator failure, bound reached → partial, never empty | end to end |
| Q11 – Q17 | Infeasible plans, summary finding, order de-duplication, tie-breaks, filters, alternate coverage | mixed |
| Q18 | Bound reached with 20 actionable groups: counts = assessed set, partial; paging 7 / 7 / 6 without skip or repeat | end to end |

S01 – S15 (status / type / revision selection, restricted-value differential, links and tokens, EL-T17, 401 / 403 / 404, paging, token binding to caller / filters / permissions, bound-reached and restricted-caller paging, stale tokens) are API / database cases for EL-W06-03 – 05; the database fixtures are delivered with the reads in EL-W06-03 because order findings depend on the P04 default window and the assessment clock.

## 10. Not in this contract
Severity, scoring, assignment, notifications, saved views, search, export, amounts, extension scenarios, and any change to the P01 – P05 contracts.
