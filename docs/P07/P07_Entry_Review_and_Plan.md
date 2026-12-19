# P07 — Contextual Insight Experience: Entry Review (EL-W07-01) and Plan

**Developer:** Nabeela · **Status:** entry review submitted; documentation only, no application code changed
**Predecessor:** P06 PASS WITH ACCEPTED LIMITATIONS (final closure `1dfb9de`, tested source `5a83b56`, private clone `347cc3a`, local only)
**ERP reference:** `273a07b0d07cfd2f168c6cbc664336137bf72612`
**Inputs:** P07 phase post (Discussion #8, §1 – §4 and §10 – §16 as published); lead clarification of 17 Dec 2026 (sequence EL-W07-01 … 06 approved); P06 final acceptance; P01 – P06 closure records; current React components; ERP client export at `273a07b`.

---

## 1. Goal (P07 §1, §2, §16)
The accepted P01 – P06 capabilities become reachable from the ERP page the user is already on, through one small, neutral **lightbulb** control that opens a **contextual panel** only when clicked. Nothing opens or loads by itself; when there is nothing meaningful to say, Intelligence stays quiet. No new engine, rule, contract, permission, dashboard or navigation section.

## 2. Baseline and entry gate

| Item | State |
|---|---|
| P06 reviewed closure | **Met** — all EL-W06 items accepted / closed |
| Paired source | Public `5a83b56` (closure `1dfb9de`), private clone `347cc3a`; regression base **Python 376, .NET 467**, P06 API 43 / 43, EL-T17 22 / 17 / 16, browser B1 – B6 |
| Contracts and rules (unchanged in P07) | `assessment v1` / `EL-QUOTE-1.0` (P01 / P02), `order-performance v1` / `EL-ORDER-1.0` (P04), `order-extension v1` / `EL-EXT-1.0` (P05), `portfolio-queue v1` rev 1.1 / `EL-QUEUE-1.0` (P06) |
| Latest ERP source | Not supplied (DV-03 / DV-P06-03); reconciled during integrated verification with Mubashira after P07 |

## 3. Reconciliation with the published post (lead instruction: raise only material discrepancies)

| # | Finding | Handling |
|---|---|---|
| R1 | Published post lacks §5 – §9; the §4 table does not render | Work-item sequence approved by the lead (17 Dec); §4 read as P01 / P02 → quotation detail, P04 / P05 → rental-order detail, P06 → existing review context. Recorded as G-P07-01 (documentation) |
| R2 | P03 (acceptance / controlled release) is not in §4 | P03 adds no user-facing finding; no P07 presentation. Its release gates stay deferred |
| R3 | **Quotations store no service dates** (G-P06-01). P01 / P02 need dates to assess availability | The quotation panel keeps the accepted "temporary dates" input. Without dates the panel states plainly that dates are not set (§3.4 wording — incomplete, not a risk). No date is derived |
| R4 | P05 needs a **user-proposed** last day | The extension check stays inside the order panel with its existing date input; nothing runs until the user asks |
| R5 | **P06 standalone page and menu entry** (`/intelligence/review-queue`, menu "Review queue") vs §2 "no new Intelligence navigation section" and P07-VA-10 "reconcile the existing route explicitly, not remove without evidence" | **Material — owner decision P07-D1.** Engineering fallback: add the lightbulb to the **existing** Quotations and Rental Orders **list** pages (management / review context), opening the same accepted P06 queue results filtered to that record type; **keep** the route and its menu entry unchanged until the owner decides (no removal without evidence) |

No other discrepancy requires an owner decision.

## 4. Current state (read-only inspection)

| Context | Current presentation | Loads data when |
|---|---|---|
| Quotation detail | `RentalDecisionPanel` — full card ("Rental Decision") in the page body; temporary dates + "Check" | Only on "Check" |
| Rental-order detail | `OrderPerformancePanel` (P04) and `OrderExtensionPanel` (P05) — two full cards in the page body | Only on "Check" |
| Review queue (P06) | Separate page + menu entry | When the page opens |
| Page shell | Every EasyLift page wraps itself in `<AppLayout>`; the quotation header has a right-aligned action area (`el-btn` buttons: Download PDF, Edit, …) | — |

Good base for P07: no panel auto-loads, all use `AbortController` and reset on record change, all are hidden when the feature switch or permission is off.

## 5. Proposed design (built in EL-W07-02, no logic change)

- **`InsightBulb`** — one small neutral button (lightbulb icon + accessible name "Insights"), first item of the page's existing action area. Shown only when the feature is on **and** the user holds at least one relevant intelligence permission for that page. **Always neutral**: no colour, badge, count or status (it never pre-loads, so it cannot leak — P07-VA-04 / 05).
- **`InsightDrawer`** — a lightweight right-side panel in EasyLift styling (non-modal, page stays usable; Esc / close button; focus returns to the bulb; `aria-expanded`). Contains the **existing** panels, unchanged in logic, presented as Finding → Explanation → Suggested next check → Evidence (P07 §3.2).
- **Presentation map** (mapping only, from existing result codes): truthful empty state ("No actionable insights identified for this record based on the currently available evidence"), separate from *unavailable*, *incomplete* and *not permitted* (§3.3, §3.4, VA-06).
- **Stale results:** the drawer closes and results are cleared when the record or revision changes; in-flight requests are aborted (VA-07).
- The current full-width cards are **moved into the drawer** (not duplicated). With the feature off, pages render exactly as before (VA-01).

## 6. Work items (approved sequence)

| Item | Content | Evidence |
|---|---|---|
| EL-W07-01 | This entry review | — |
| EL-W07-02 | `InsightBulb`, `InsightDrawer`, presentation map, host-line script; before / after screenshots | Unit / type checks, screenshots |
| EL-W07-03 | Quotation detail: P01 / P02 through the bulb (temporary dates kept) | VA-02, VA-03, VA-04 |
| EL-W07-04 | Rental-order detail: P04 and P05 through the bulb | VA-03, VA-06, VA-07 |
| EL-W07-05 | P06 reconciliation per P07-D1 (list-page bulbs; route kept) | VA-10 |
| EL-W07-06 | P07-VA-01 … 10, P01 – P06 regression, EL-T17, closure | All |

Per the lead, the steps continue without routine approval pauses; submissions at the established checkpoints.

## 7. Out of scope
New findings, rules, contracts, permissions, engines, chat assistant, dashboards, notifications, badges, background polling, machinery-health / operator / timesheet / utilization intelligence, deployment.

## 8. Risks
Host pages may differ in the latest ERP source (DV-P06-03) — host lines stay small and scripted; the icon must not shift existing buttons on narrow screens (VA-08); moving panels into a drawer must not change any request, permission or result (regression on P01 – P06 tests and API checks).
