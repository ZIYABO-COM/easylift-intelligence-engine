# P05 — Extension and Renewal: Entry Review (EL-W05-01) and Plan

**Project:** EasyLift Intelligence Engine (FDE) · **Developer:** Nabeela · **Status:** entry review submitted; no behaviour changed
**Inputs read:** P05 phase post v1.0 (Discussion #6); P04 final review (EL-W04-06 accepted, P05 authorized); Product Bible EL-C03 / EL-FN06; Requirements EL-A03, EL-A05, EL-A07; Decision Rulebook EL-R01 – EL-R04, EL-R07 – EL-R09; Scenario EL-S11; Acceptance matrix EL-T30; Discovery Register EL-D02 – EL-D05, EL-D08 – EL-D10; UI reference EL-UI02; API contract note on typed order / extension messages; P01 – P04 records; ERP source (read-only inspection of the private P02-entry Server / Client exports; to be re-checked against the clone before code).

---

## 1. Goal (P05 post §2)

A reviewer can compare a **proposed additional window** for an existing rental order with **confirmed commitments**, readiness and the order's **known performance (P04)**, and see the permitted next decision or the missing prerequisite — read-only, as a **separate scenario** on the rental order detail. The order itself, its terms and all ERP actions stay unchanged.

## 2. Baseline and entry gate

| Entry requirement (P05 §4) | State |
|---|---|
| Reviewed P04 closure | **P04 accepted — local engineering closed** (EL-W04-06, final review); P05 authorized |
| Current paired source and evaluator evidence | Public `b54c28f2995be4563148f339ce319af87bf10421` (final P04 checkpoint); private clone `5e0e8969b649f7a9884efec48cf7db372456379f`; ERP reference `273a07b0d07cfd2f168c6cbc664336137bf72612`; evaluator in the same public repository. Regression base: **301 .NET / 167 Python** (P04 closure evidence; not re-run for this documentation step) |
| Verified order terms | P04 effective-obligation projection (`current_known_terms`, EL-D08 fallback) is reused as the baseline; no historical terms exist |
| Approved date, commitment and visibility rules | **Not yet confirmed for extensions** → proposed fallbacks in §5 and business questions in `docs/Customer_Validation_Queue/P05_Business_Questions.md`. The lead's P05 direction asks to confirm the additional-window and commitment rules **before** implementation; §5 is that proposal |
| Typed extension contract and fixtures reviewed before implementation | Outline in §4; the full typed contract, schema, examples and fixtures are Step 2 (EL-W05-02) and are reviewed **before** any code |
| Material drift | None found between the P04 checkpoint and the inspected ERP exports. Latest ERP source still not supplied (DV-03); reconciliation stays a post-P06 item |
| Quote and order behaviour pinned | Quotation contract v1 / `EL-QUOTE-1.0` and order-performance v1 / `EL-ORDER-1.0` unchanged; P01 – P04 tests are the regression base |

## 3. ERP source facts (read-only)

| Area | Fact | Consequence for P05 |
|---|---|---|
| Extension in the ERP | **No extension, renewal or "extend order" feature** exists (searched commands, controllers and pages). `UpdateRentalOrder` edits **Draft orders only**; a confirmed order's dates cannot be changed in the ERP | An extension can only be a **labelled scenario** with explicit proposed dates (EL-D08 fallback). How an approved extension is later recorded (new order? cancelled-and-reissued order?) is a business question (P05-A3); Intelligence never writes it |
| Current term | `RentalOrder.RentalStartDate`, `RentalEndDate` (last rental day, inclusive), `PlannedReturnDate`, `Status`, `RateBasis`; lines with `EquipmentId`, `Quantity`, `UnitRate`, `TaxPercent` (P04 grants 20) | Baseline = current known end (`RentalEndDate`, else `PlannedReturnDate`, else not assessable). Additional window = **day after the current last day** → **proposed last day** |
| Other commitments of the same unit | Other orders' lines with the same `EquipmentId`; order status Draft / Confirmed / EquipmentReserved / Dispatched / Active / ReturnDue (Returned, FinalBilling, Closed, Cancelled release under P01 rules); `Mobilization` of the unit (Mobilized, no demobilization) linked to another order or to none; P01 already reads exactly these facts (`OwnedFleetProjectionBuilder`, grants 06 / 09) | Reuse the **P01 commitment window semantics** (UAE business days, half-open intervals, same-day handover without buffer, draft = provisional hold, open-ended / overdue = blocks until verified return). No new booking concept |
| Supplier and investor units | A line's unit can be owned, investor-owned (P02), or a supplier unit (SourceType Supplier / sub-rental); sub-rental windows and statuses are read in P02 | Investor unit: same commitment check, owner identity hidden. Supplier unit: staying longer needs the **supplier's** commitment for the additional window → conditional unless a confirmed sub-rental covers it (EL-D04) |
| Readiness | Equipment `Status` (UnderMaintenance, UnderService, Damaged, Retired …) is current status only; **no dated maintenance schedule**; certification / driver / site data as in P01 / P02 | Readiness for the additional window stays a **pending condition** (EL-D03 fallback), never "ready" |
| Replacement candidates | Other owned units of the same category (P01 candidates, fit pending) | An "eligible replacement" is shown only as a **conditional** alternative with its evidence (EL-T30: "only with evidence") |
| Performance and commercial facts | P04 order-performance result (states, collections, known costs, limitations) behind `Intelligence.OrderPerformance.View` and the P04 field scope; P02 customer exposure behind its switch | Reused, not recomputed differently; shown **separately** from the conflict result; incomplete history / costs labelled |
| UI | `src/pages/orders/RentalOrderDetailPage.tsx` (`/rental-orders/:id`) already hosts the P04 panel | One more panel on the same page (EL-UI02), visibly separate from the order's own data and from the P04 panel |

## 4. Proposed design (outline for review — no code yet)

**Separate typed contract `order-extension v1`** (P04 pattern; quote and order contracts unchanged):

- Public: `POST /api/intelligence/v1/rental-orders/{orderId}/extension:preview`, request `{kind, schemaVersion, expectedStamp, proposedLastDay}` (one proposed new last rental day for the whole order; UAE date, inclusive, as the ERP's own end date).
- Internal: `POST /internal/v1/order-extension:evaluate` (opaque keys only), rule version `EL-EXT-1.0`.
- **Grain:** per order line with a selected unit × the additional window `[currentLastDay + 1, proposedLastDay + 1)`.
- **Per line result (proposed):** `no_conflict_found` (no verified or provisional commitment of that unit in the window — still *conditional* on readiness), `conflict_confirmed` (a confirmed commitment overlaps: conflicting interval shown), `conditional` (provisional draft hold, open-ended / overdue commitment, supplier unit without confirmed supplier cover), `not_assessable` (no unit, unsupported order status, unknown current end, proposed day not after the current end, window over 366 days).
- **Alternatives (EL-R07, only with evidence):** (a) *shortened extension* — the last day before the earliest confirmed conflict, when that day is after the current end (conditional on turnaround, EL-D02); (b) *replacement unit* — owned units of the same category free for the conflicting interval (P01 rules; fit pending → conditional). No ranking.
- **History (EL-W05-04):** the P04 result for the order's current term (state counts, collections and known costs **only within the P04 field scope**), labelled "current term only — not a forecast for the extension"; missing costs named.
- **Authorization:** proposed new permission `Intelligence.OrderExtension.View` (default deny) plus `Sales.RentalOrders.View`; commitment details of **other** orders (order number, customer) only with `Sales.RentalOrders.View`, otherwise "another commitment" without identity (P01 rule); history only with `Intelligence.OrderPerformance.View`. Question P05-B1 asks whether the P04 permission should be reused instead.
- **Transient:** proposed dates are never saved; no ERP write; 409 on a changed order stamp (P04 rule).

## 5. Proposed additional-window and commitment rules (to confirm before implementation)

| Topic | Proposed rule (engineering fallback) | Basis | Business question |
|---|---|---|---|
| Dates | UAE business date; the order's `RentalEndDate` is the **last** rental day (inclusive); additional window starts the next day and ends after the proposed last day (exclusive end) | P01 / P04 accepted semantics | — |
| Same-day turnaround | A commitment starting on day D does **not** conflict with an extension whose last day is D − 1; a commitment starting on the proposed last day **does** conflict. No buffer added. Shown as conditional where the unit must move between sites | P00 / P01 decision "same-day handover needs no buffer"; P05 §16 risk | P05-A1 |
| What is a conflict | Confirmed / reserved / dispatched / active / return-due order of the **same unit** overlapping the additional window, or an open mobilization of the unit to another order → `conflict_confirmed` | EL-T30 "independent confirmed booking"; P01 commitment rules | — |
| Draft orders | Provisional hold → `conditional` (shown, never treated as a confirmed conflict and never as free) | P01 rule; EL-D02 | P05-A2 |
| Open-ended / overdue commitments | Block until a verified return (P01 rule) → `conditional` with "release not evidenced" | P05 §16 "uncertain return does not establish release" | — |
| Own order's open state | The order itself must be in a billable state (Active, ReturnDue) or Confirmed / reserved / dispatched; Draft → not assessable (edit the order instead); Returned / FinalBilling / Closed / Cancelled → not assessable ("the rental has ended") | ERP status semantics | P05-A3 |
| Supplier unit | Conditional unless a confirmed sub-rental of that unit covers the additional window | EL-D04, P02 | P05-A4 |
| Replacement | Same category, owned, free for the conflicting interval (P01 checks); class fit pending → conditional; never "verified" | EL-R07, EL-D03 | P05-A5 |
| History | Current term only (P04); no extrapolation, no forecast of extension revenue, no profit | EL-D05, EL-D08 | — |

## 6. Independent oracle (EL-S11 / EL-T30), hand-calculated

Order O1, unit U1, current last day **31 Jan 2027**; proposed last day **15 Feb 2027** → additional window 1 – 15 Feb (exclusive end 16 Feb). Order O2 (another customer) **confirmed**, same unit U1, 10 – 28 Feb 2027.

- Result: `conflict_confirmed`, conflicting interval **10 – 15 Feb 2027** (6 days); 1 – 9 Feb free of commitments (readiness pending).
- Alternative (a): shortened extension to **9 Feb 2027** (conditional: same-day turnaround, P05-A1).
- Alternative (b): replacement unit only if an owned unit of the same category is free 10 – 15 Feb (conditional, fit pending); otherwise "no eligible replacement found".
- History: O1's P04 result for January (known billing; costs incomplete → named missing components); clearly separate from the conflict.
- Negatives to cover: O2 is **draft** → conditional, not conflict; O2 starts **16 Feb** → no conflict; O2 starts **15 Feb** → conflict on 15 Feb only; O2 **cancelled** → ignored; O2 **returned** and unit Available → ignored; O2 open-ended mobilization → conditional; unit on O1 is a **supplier** unit → conditional; proposed day ≤ current last day → not assessable; narrow caller → no other-order identity, no history amounts; changed order stamp → 409; evaluator down → 503; repeated previews → identical answer and **no ERP write** (EL-T17).

## 7. Steps (P05 §12)

| Work item | Content | Review point |
|---|---|---|
| EL-W05-01 | This entry review | Review |
| EL-W05-02 | Typed contract `order-extension v1` (request, input, evaluation, result), schema, examples, baseline trace, fixtures — **reviewed before code** | Mandatory contract review (as P04 Step 2a) |
| EL-W05-03 | Commitment reads (reuse P01 / P02 reads; grants only if a new column is needed), evaluator rules `EL-EXT-1.0`, .NET validation, EL-S11 oracle and negatives | Continue without pause after the contract is accepted (if the lead agrees, as in P04) |
| EL-W05-04 | History reuse from P04 within its field scope; labels for incomplete history / costs | ″ |
| EL-W05-05 | Endpoint, permission host lines, extension panel on the order page, API checks, UI evidence, regression (P01 – P04 + EL-T17) | ″ |
| EL-W05-06 | Evidence, closure summary, deferred items | Final review |

## 8. Out of scope (P05 §7)

Scheduling or reservation actions, writing an extension to the order, automated renewal or repricing, pricing suggestions, forecasting extension revenue or profit, portfolio queue (P06), changes to the quotation or order-performance contracts and views.

## 9. Deferred (post-P06, to be added to the register at closure)

Business approval of the §5 rules (EL-D02, EL-D08), real-order reproduction of EL-T30, role assignment of the extension permission (EL-D09), host-line reconciliation with the latest ERP source (DV-03), HTTPS UI check (as DV-P04-07).
