# P06 — Portfolio Review Queue: Entry Review (EL-W06-01) and Plan

**Project:** EasyLift Intelligence Engine (FDE) · **Developer:** Nabeela · **Status:** accepted (EL-W06-01 review, 15 Dec 2026)
**Revision 1.1 (EL-W06-02):** source correction — ERP quotations store **no service dates** (§3 quotation row, §5 quotation candidates); see contract §2.3 and owner question P06-A5. Order candidates aligned with the P04 billable class.
**Predecessor:** P05 ACCEPTED — local engineering complete (EL-W05-06; public `44e318434a862b6cc823bc1cecae0329593f616e`, private clone `0f37ae982700c22e5ae1d31ee583782ccc7e5134`, local only)
**ERP reference:** `273a07b0d07cfd2f168c6cbc664336137bf72612`
**Inputs read:** P06 phase post v1.0; P05 final review (P05 accepted; direction P06 → P07 → integrated application verification → customer validation and release approval); Product Bible EL-C04; Requirements EL-FN07, EL-A06, EL-A07; Decision Rulebook §5 (EL-R07 – EL-R09); Identity, Permissions and Field Scope (EL-P02, EL-P05); Scenario EL-S12; Acceptance matrix EL-T31 (+ EL-T13 – EL-T17, EL-T20, EL-T23, EL-T24); Read Projections §3; Phase Delivery Map (P06); Discovery Register EL-D09, EL-D10; UI reference pack (EL-UI01, EL-UI02, EL-UI04); P01 – P05 contracts, closure records and registers; ERP source (read-only inspection of the reference exports; to be re-checked against the clone before code).

---

## 1. Goal (P06 post §2)

An authorized reviewer can find **actionable** decisions across quotations and rental orders, see **why** and **the next check**, and open the **exact** authorized quotation or rental order, in a stable and bounded list. The queue is read-only: it assigns no work, stores nothing and starts no ERP action. Decisions stay in the existing ERP workflows.

## 2. Baseline and entry gate

| Entry requirement (P06 §4) | State |
|---|---|
| Reviewed P05 closure | **Met** — P05 accepted, local engineering complete (EL-W05-06) |
| Current paired source and evaluator | Public `44e318434a862b6cc823bc1cecae0329593f616e`; private clone `0f37ae982700c22e5ae1d31ee583782ccc7e5134`; evaluator in the same public repository. Regression base: **402 .NET / 292 Python** (P05 closure evidence; not re-run for this documentation step) |
| Approved eligibility, grouping, priority, field scope and workload bounds | **Not yet approved** → proposed engineering fallbacks in §5 – §7 and questions P06-A1 … C1 in `docs/Customer_Validation_Queue/P06_Business_Questions.md` |
| Typed queue contract and examples reviewed before implementation | Outline in §6; the full typed contract, schema, examples and fixtures are Step 2 (EL-W06-02) and are reviewed **before** any code |
| Material drift | None found between the P05 checkpoint and the inspected ERP exports. Latest ERP source still not supplied (DV-03); reconciliation stays with integrated application verification |
| Earlier decisions pinned | Quotation `assessment v1` / `EL-QUOTE-1.0`, `order-performance v1` / `EL-ORDER-1.0`, `order-extension v1` / `EL-EXT-1.0` — **unchanged**; P01 – P05 tests are the regression base |

## 3. ERP and earlier-phase facts (read-only)

| Area | Fact | Consequence for P06 |
|---|---|---|
| Stored findings | P01 – P05 **persist nothing**: every result is computed on request and never saved (EL-T17). Scheduled persistence is **excluded** from P06 | The queue must compute findings **on request**, from the same services, for a **bounded** candidate set. No stored queue, no background job |
| Quotation findings (P01 / P02) | The quotation request's `scenario` is optional, **but the ERP stores no quotation service dates** (`Quotation`: `QuotationDate`, `ValidUntil` only; no dates on lines). Without a scenario every plan is `insufficient_evidence` / `dates_unverified`, next action `confirm_requirements` (rev 1.1 correction; the first version wrongly assumed the quote's own requirement dates) | Through the real path a quotation finding is only *service dates not set*; dated findings need an owner-approved date basis (P06-A5, contract §2.3) |
| Order findings (P04) | The default request (`window: null`) assesses the current month; segment states (`reconciliation_required`, `verified_gap`, `pending_draft`, `covered_alternate`, …) carry a `nextCheck` (`approve_timesheet`, `check_billing_record`, …) | An order can be assessed without user input; `nextCheck` is the next check |
| Extension (P05) | Needs a **proposed last day** typed by a user | **Not** a queue source (no proposal exists without a user) |
| Acceptance / release (P03) | Release gates only; no new finding type | Not a queue source |
| Quotation status | Draft, Sent, Revised, Approved, Rejected, Expired, Converted, Cancelled, PendingSalesReview, SalesApproved, SalesRejected. `ReviseQuotationCommand` sets the **older** revision to Revised and creates the new one | Open, current revisions only are candidates (§5); Revised = superseded |
| Record-level scope | ERP `273a07b` has **no record-level ownership filter** for quotations or orders: a user with `Sales.Quotations.View` / `Sales.RentalOrders.View` sees every non-deleted record (P01 record-scope tests). `RentalOrder.OperationsOwnerId` exists but is not used for access | The queue applies **the same rule** — never wider. A record-owner filter would be a new business rule (question P06-B2) |
| Known ERP exposure | `Quotations.GetAll` is mapped to `"*"` in the ERP (P00 finding, owner: core ERP) | The queue does **not** inherit it; it enforces its own permissions |
| UI | `src/layouts/AppLayout.tsx` (navigation), `src/components/ProtectedRoute.tsx`, quote detail `/quotations/:id`, order detail `/rental-orders/:id` already host the P01 / P02, P04 and P05 panels | One new page (the queue) linking to the existing detail pages; the detail pages recompute the decision when opened |

## 4. Approach

- **Reuse, do not recompute differently.** For each candidate the queue calls the **existing** P01 / P02 quotation preview and the P04 order-performance preview **as the same caller**, with the same permissions and switches. A finding is shown only if the caller's own detail view would show it. This keeps the queue and the detail page consistent (EL-P05) and leaves P01 – P05 untouched.
- **Scope first.** Candidates are selected only from records the caller may view, and only for capabilities the caller holds. Counts, ordering, reasons and links are derived **after** this filtering, from the permitted findings only (EL-P02, EL-I02).
- **Bounded.** At most a fixed number of candidates per request (§7). If more exist, or a candidate cannot be assessed, the result says **partial** — never "nothing to review".

## 5. Proposed actionable eligibility (to confirm before implementation)

| Topic | Proposed rule (engineering fallback) | Basis | Question |
|---|---|---|---|
| Quotation candidates | Not deleted; rental type; status Draft, Sent, PendingSalesReview, SalesApproved or Approved (Revised = superseded revision, excluded — rev 1.1); latest revision; Valid Until null or ≥ assessment date (rev 1.1: no requirement-date window — quotations store no service dates) | "Needs a decision now" (EL-C04); workload bound | P06-A1, P06-A5 |
| Order candidates | Not deleted; P04 status class **billable** (Active, ReturnDue, Returned, FinalBilling — rev 1.1, as P04 classifies them) | P04 accepted semantics | P06-A1 |
| Quotation finding | A public reason on the caller's own result whose action is **not** `review_supported_plan`; one finding per (quote, reason code), de-duplicated across lines and plans | EL-R09 "only when it identifies an actionable issue" | P06-A2 |
| Order finding | A segment whose `nextCheck` is **not** `none` or `await_period_end`; one finding per (order, nextCheck) | P04 next-check codes | P06-A2 |
| Not actionable | Feasible quote with no reasons; order with only `covered_confirmed` / `period_open`; extension scenarios | EL-S12 "omit the unrelated order" | — |
| Unavailable | `source_unavailable` / `data_stale` / evaluator failure / 503 for a candidate → **not** a finding and **not** "nothing to do": counted as *not assessed* and the result is marked partial | EL-T20; P06 §16 "a failed read cannot establish an empty portfolio" | — |
| Grouping | One group per **anchor** (quotation revision or rental order); findings listed under it | EL-R09 "group by authorized anchor" | — |
| Reviewer function | Fixed mapping from the next check (Sales, Operations, Procurement, Finance, Commercial review) — table in Step 2 | EL-R09 "likely reviewer" | P06-A3 |
| Ordering | By **decision date** (quote: service window start, else Valid Until — rev 1.1; order: start of the earliest actionable period), then anchor type, document number, record ID (stable tie-breaker). **No severity score** | EL-R09 "documented basis"; P06 §16 tie-breaker | P06-A4 |

## 6. Proposed design (outline for review — no code yet)

**New typed contract `portfolio-queue v1`** (earlier contracts unchanged):

- Public: `POST /api/intelligence/v1/portfolio-queue:query`, request `{kind, schemaVersion, filters {anchorTypes?, reviewerFunctions?}, pageSize (≤ 20), pageToken?}`.
- Internal: `POST /internal/v1/portfolio-queue:evaluate` (opaque keys only), rule version `EL-QUEUE-1.0` — the evaluator applies eligibility, grouping and ordering to the scoped findings; .NET validates the answer (P04 / P05 pattern).
- **Result:** `groups[] {anchor {type, number, status, link}, decisionDate, findings[] {source, code, nextCheck, reviewerFunction}}`; scoped `counts {groups, findings, byReviewerFunction}`; `completeness {state: complete | partial, notAssessed, boundReached}`; `nextPageToken`; `limitations`.
- **Field scope (proposal):** document number, status, finding codes and next checks only. **No amounts, no customer, no supplier or investor identity** in the queue — the reviewer sees those on the detail page under its own rules (question P06-B1).
- **Links:** server-built only (`/quotations/{id}`, `/rental-orders/{id}`), never from the evaluator (EL-T15).
- **Permission:** new `Intelligence.PortfolioQueue.View` (default deny). Quotation findings additionally need `Intelligence.QuotationPreview.View` + `Sales.Quotations.View`; order findings need `Intelligence.OrderPerformance.View` + `Sales.RentalOrders.View`. Without a source capability that source is simply not queried — its findings do not exist for the caller and are not counted (question P06-B2).
- **Paging:** keyset token over the ordering key `(decisionDate, anchorType, documentNumber, id)` plus the queue rule version; an invalid or foreign token → 400.
- **Transient:** nothing is stored; no ERP write; same no-store headers as P04 / P05.

## 7. Proposed workload bounds (to confirm)

| Bound | Fallback | Question |
|---|---|---|
| Candidates assessed per request | **40** (quotations and orders together, in decision-date order) | P06-C1 |
| Page size | 20 groups (maximum) | P06-C1 |
| Time budget | Same per-call evaluator deadline as P01 – P05; a candidate over the deadline → not assessed (partial) | P06-C1 |
| Over the bound | `boundReached = true`, result partial; filters narrow the set | — |

## 8. Independent oracle (EL-S12 / EL-T31), hand-calculated

Fixtures (synthetic, disposable DB only):

- **Q1** quotation, status Sent, requirement 5 – 20 Jan 2027: line A needs a unit whose current order is ReturnDue with no verified return → `return_unconfirmed` / `confirm_return` (Operations); line B is covered only by a supplier plan without a confirmed sub-rental → `supplier_unconfirmed` / `confirm_supplier` (Procurement).
- **O1** rental order, Active, every period `covered_confirmed` → **not actionable**.
- **O2** rental order, Active, one verified unbilled period → `verified_gap` / `check_billing_record` (Finance).

| Caller | Expected groups | Findings | Counts |
|---|---|---|---|
| Broad (queue + quotation + order capabilities) | Q1, O2 (decision-date order) | Q1: 2, O2: 1 | groups 2, findings 3 |
| Narrow (queue + quotation only) | Q1 | 2 | groups 1, findings 2 — **no trace of O1 or O2** in counts, order, text, links or tokens |
| Queue permission only | none, state **complete** with zero capabilities explained as "no review sources in your access" | 0 | 0 |

Negatives to cover: O1 never appears; Q1 converted → disappears; Q1's restricted supplier detail never in the queue text; evaluator down → partial / 503, never "empty"; bound reached → partial; repeated and concurrent queries → identical order and pages; guessed page token / link → rejected; feature off → 404; no ERP write (EL-T17).

## 9. Steps (P06 §12)

| Work item | Content | Review point |
|---|---|---|
| EL-W06-01 | This entry review | Review |
| EL-W06-02 | Typed contract `portfolio-queue v1`, schema, examples, reviewer-function table, EL-S12 fixtures — **reviewed before code** | Mandatory contract review |
| EL-W06-03 | Scoped candidate selection, reuse of the P01 / P02 / P04 services as the caller, evaluator rules `EL-QUEUE-1.0`, .NET validation, negative cross-role proof (EL-T14 style) | Continue after the contract is accepted (if the lead agrees, as in P04 / P05) |
| EL-W06-04 | Endpoint, permission host lines, native queue page and navigation, loading / empty / partial / unavailable / restricted states | ″ |
| EL-W06-05 | EL-T31, paging and concurrency, dependency failure, P01 – P05 regression, EL-T17 checksums | ″ |
| EL-W06-06 | Evidence, closure summary, programme handover, deferred items | Final review |

## 10. Out of scope (P06 §7)

Task assignment, saved or scheduled queues, notifications, external actions, a general dashboard, severity scores, extension scenarios in the queue, any change to P01 – P05 contracts, rules or views.

## 11. After P06 (lead direction, 14 Dec 2026)

The P06 post includes no ERP integration step. Integration and verification against **Mubashira's latest authorized ERP source** therefore follow **P07** (contextual lightbulb / user experience), as the lead directed: P06 → P07 → integrated application verification → customer validation and release approval. No staging or production deployment is authorized.

## 12. Deferred (post-P06, to be added to the register at closure)

Business approval of §5 – §7 (EL-D09), role assignment of the queue permission, real-portfolio reproduction of EL-T31, host-line reconciliation with the latest ERP source (DV-03), workload budgets in a real environment (EL-K03).
