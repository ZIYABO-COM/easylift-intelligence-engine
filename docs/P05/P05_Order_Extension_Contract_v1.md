# P05 — `order-extension v1` contract (EL-W05-02)

**Status:** accepted in the EL-W05-02 review with one required clarification (release evidence, §3.4), recorded in this revision. No endpoint, read, rule or UI exists yet (EL-W05-03 … 05).
**Revision 1.1 (EL-W05-02 review §4):** an earlier Returned / FinalBilling order is released only on **release evidence**, never on an expired period alone (§3.4); oracle C06 changed to `conditional`, cases C14 / C15 added (§9).
**Delivered in this step:** this document; JSON Schema `contracts/order-extension-v1/order-extension-v1.schema.json` (+ identical packaged copy in the evaluator); four examples; the independent oracle `contracts/order-extension-v1/fixtures/EL-S11_oracle_cases.json`; contract checks `evaluator/src/easylift_evaluator/extension_contract.py` and tests `evaluator/tests/test_extension_contract.py`; database fixtures `integration/db/postgres/28_test_fixtures_p05_extension.sql` (disposable DB only).
**Rules:** EL-R01 – EL-R04, EL-R07 – EL-R09; scenario EL-S11; acceptance EL-T30 (EL-A03, EL-A05, EL-A07); permissions EL-P01, EL-P02, EL-P05. Fallbacks: entry review §5 and `docs/Customer_Validation_Queue/P05_Business_Questions.md` — **engineering fallbacks, not customer-approved policy** (limitation `rules_unconfirmed` on every result).
**Unchanged:** quotation contract v1 / `EL-QUOTE-1.0`; order-performance contract v1 / `EL-ORDER-1.0`; their endpoints, views and behaviour; source permissions; ERP transactional authority.

---

## 1. Endpoints

| Boundary | Endpoint | Messages | Owner |
|---|---|---|---|
| Browser → EasyLift API | `POST /api/intelligence/v1/rental-orders/{orderId}/extension:preview` | `order_extension_request` → `order_extension_result` or `problem` | .NET API |
| API → private evaluator | `POST /internal/v1/order-extension:evaluate` (header `X-Service-Token`) | `order_extension_input` → `order_extension_evaluation` or sanitized `problem` | Python evaluator |

Synchronous, bounded, side-effect-free. HTTP 200 creates and changes no record (EL-T17). `Cache-Control: no-store`. One order and one proposed day per request. The proposed day is a **transient scenario**: never saved on the order, never sent to an ERP command.

## 2. Public request — `order_extension_request`

| Field | Type | Rule |
|---|---|---|
| `kind` | `"order_extension_request"` | required |
| `schemaVersion` | `"1.0"` | required; anything else → 400 |
| `expectedStamp` | UTC timestamp (`…Z`) or null | Same rule as P04: order stamp = `UpdatedDate`, else `CreatedDate`. Different from the current stamp → **409**. Null → current order assessed, stamp returned |
| `proposedLastDay` | calendar date `YYYY-MM-DD` | required. The proposed **new last rental day** of the whole order (UAE business date, inclusive, the same meaning as the ERP's `RentalEndDate`) |

Nothing else is accepted (`additionalProperties: false`): no rates, prices, windows, unit swaps, "save" flags or overrides → 400.

## 3. Scenario, baseline and rules (EL-EXT-1.0)

### 3.1 Baseline — current effective term
- **Terms basis:** `current_known_terms` (P04 rule, EL-D08 fallback). Limitation `historical_terms_unavailable` always present.
- **Current last day** = business date of `RentalEndDate`; if null, of `PlannedReturnDate` (limitation `term_end_from_planned_return`); if both null → scenario `not_assessable` (`current_end_unknown`).
- Business dates: Asia/Dubai (UTC+4), the P01 conversion of stored UTC values.

### 3.2 Additional window
- `additionalWindow = [currentLastDay + 1, proposedLastDay + 1)` (half-open; the proposed last day is a full rental day).
- `proposedLastDay ≤ currentLastDay` → `not_assessable` (`proposed_not_after_current_end`), next check `none`.
- More than **366** additional days → `not_assessable` (`extension_too_long`).
- Window starting before the assessment date (e.g. an overdue ReturnDue order) is assessed and labelled `additional_window_starts_before_assessment_date`.
- In these scenario-level cases .NET answers without calling the evaluator (P04 `order_period_unknown` pattern).

### 3.3 Order status (P05-A3 fallback)
| ERP status of this order | Result |
|---|---|
| Confirmed, EquipmentReserved, Dispatched, Active, ReturnDue | assessable |
| Draft | `not_assessable` (`order_is_draft`), next check `edit_draft_order` (the ERP can still change a draft's dates) |
| Returned, FinalBilling, Closed | `not_assessable` (`order_ended`), next check `review_order_status` |
| Cancelled | `not_assessable` (`order_cancelled`), next check `review_order_status` |

### 3.4 Other commitments of the same unit — hold classes
Read exactly as P01 reads them (`GetOrderCommitmentsAsync`, `GetOpenMobilizationsAsync`; no new read concept). Lines and mobilizations **of this order** are excluded. The commitment window is the **P01 window, unchanged**: start = business date of the start; end = business date of `RentalEndDate` (else `PlannedReturnDate`, else `DemobilizationDate`), and **that end day is the handover day, free from that day** (P01 "same-day handover, no buffer").

| Source fact (P01 semantics) | `holdClass` sent to the evaluator | Effect if it overlaps the additional window |
|---|---|---|
| Other order Confirmed / EquipmentReserved / Dispatched / Active / ReturnDue with a known end not yet passed | `confirmed`, interval `[start, end)` | `conflict_confirmed` |
| Same, starting **on or after** the additional window start, with no end | `confirmed`, interval `[start, open)` | `conflict_confirmed` from its start |
| Same, started **before** the additional window, with no end or with an end already passed and no return | `release_unverified`, interval `[start, open)` | `conditional` (`release_not_evidenced`) — uncertain return never establishes release (P05 post §16) |
| Draft order | `provisional` | `conditional` (`provisional_hold_overlaps`) — never a confirmed conflict, never free (P05-A2) |
| Mobilization (status Mobilized) of the unit not linked to this order (another order or none): with a demobilization date not yet passed | `confirmed`, interval `[start, demobilization)` | `conflict_confirmed` |
| Same, with no demobilization date or one already passed, started before the additional window | `release_unverified` | `conditional` (`release_not_evidenced`) |
| Returned / FinalBilling order | **released** (not sent) **only on release evidence** (below); otherwise `release_unverified`, interval `[start, open)` | `conditional` (`release_not_evidenced`) |
| Closed, Cancelled, deleted | not read (P01) | — |

**Release evidence for a Returned / FinalBilling order (review §4).** The P01 rule "released only when Returned / FinalBilling **and** the unit is Available" is kept unchanged. Because the unit of the order being extended is on rent (never Available), P05 accepts release only on one of these source facts — all read-only, existing ERP records:
1. the unit's current status is **Available** (P01 rule); or
2. **completed return:** a mobilization of the unit linked to **that** order has status Demobilized or ReturnedToSupplier and a `DemobilizationDate` on or before the additional window start; or
3. **supported subsequent handover:** a mobilization of the unit linked to **this** order has a `MobilizationDate` on or after that order's recorded end date (the unit was deployed to this order after the earlier rental).

**An expired order period alone is never release evidence.** Without one of these facts the order stays `release_unverified` → line `conditional` (`release_not_evidenced`, next check `confirm_unit_return`) — the existing conservative outcome (cases C06, C14, C15). This is a P05 contract-level reading only; P01 – P04 code and results are not changed and no ERP workflow is added.

**Boundary (P05-A1).** Own last day inclusive; other commitments end on their handover day. So a booking that starts the day **after** the proposed last day does not conflict (C03, condition `adjacent_commitment`); one that starts **on** the proposed last day conflicts for that day (C04).

### 3.5 Supplier, investor and replacement units
- **Investor-owned unit:** same checks as owned; owner never shown (P02).
- **Supplier unit** (`SourceType = Supplier`): staying longer needs the supplier's commitment (P05-A4). Supplier cover = a **Confirmed or Mobilized** sub-rental linked to **this order** (`LinkedRentalOrderId`) with the same supplier and plate as the unit (P02 plate rule); its window is start day to end day, end day not included (P02 shorter reading). Only when one cover window contains the whole additional window is the line allowed to be `no_conflict_found`; otherwise `conditional` (`supplier_cover_unconfirmed`, next check `confirm_supplier_extension`). Sub-rentals are read only with `Purchase.SubRentalOrders.View` (P02); without it `completeness.subRentals = not_in_scope` and supplier lines stay conditional. Supplier, plate and sub-rental number are never shown.
- **Replacement candidates** (P05-A5): other **owned** units of the line's unit **category**, active, not deleted, current status not UnderMaintenance / UnderService / Damaged / Retired (those are `not_ready`, excluded), and not on this order. At most 100 per category are read (P01 limit).

### 3.6 Readiness (EL-D03)
No dated maintenance schedule exists. Readiness for the additional window is **never verified**: every assessable line carries condition `readiness_unverified`; a unit whose current status is maintenance / service / damaged also carries `unit_status_needs_check`.

### 3.7 Line state — order of evaluation
Per order line × additional window:
1. No unit selected → `not_assessable` (`unit_not_selected`), next check `select_unit_on_order`.
2. Any `confirmed` commitment of the unit overlaps → **`conflict_confirmed`** (`confirmed_commitment_overlaps`); `conflicts[]` = each overlap clipped to the window (exact); `lastFreeDay` = day before the first conflict when that is after the current last day; next check `review_conflicting_commitment`. Overlapping provisional / unverified holds are still listed in `otherHolds[]`.
3. Else any `provisional` or `release_unverified` overlap, or a supplier unit without full cover → **`conditional`** (reasons `provisional_hold_overlaps`, `release_not_evidenced`, `supplier_cover_unconfirmed`); next check `confirm_provisional_hold` / `confirm_unit_return` / `confirm_supplier_extension` (first reason in that order).
4. Else → **`no_conflict_found`** ("no demonstrated conflict" — **not** an approval; readiness still pending), next check `confirm_unit_readiness`. A commitment starting exactly on `additionalWindow.endDateExclusive` adds condition `adjacent_commitment`.

### 3.8 Scenario outcome
`conflict_confirmed` if any line conflicts; else `conditional` if any line is conditional **or** some lines are not assessable while others are (`line_not_assessable`); else `no_conflict_found` if all lines are; else `not_assessable` (all lines not assessable, or a scenario-level reason from §3.2 / §3.3).

### 3.9 Alternatives (EL-R07 — only with evidence, never ranked)
- **Shortened extension** (only when the outcome is `conflict_confirmed`): new last day = (earliest confirmed conflict start over all lines) − 1, offered only if after the current last day; otherwise `shortenedNotOfferedReason = conflict_starts_on_first_additional_day`. With no confirmed conflict: `no_confirmed_conflict`. Always `conditional`, conditions `readiness_unverified`, `adjacent_commitment`, plus `provisional_hold_in_window` / `release_not_evidenced` / `supplier_cover_unconfirmed` when such a hold or gap lies inside the shortened window.
- **Replacement unit** (per conflict line): swap window = `[first conflict day, proposedLastDay + 1)`. A candidate is listed only when **no commitment of any hold class** of that unit overlaps the swap window. Always `conditional` with `fit_unverified`, `readiness_unverified`, `unit_swap_required` (never "verified substitute"). At most 5, in equipment-code order, `ranking: not_ranked`. None → `noneFound: true` ("no eligible replacement found").
- No repricing, no price, no revenue or profit projection for the extension.

### 3.10 History (EL-W05-04) — reused, not recomputed
`.NET` calls the accepted P04 order-performance service for the same order and caller at the same moment (default window: the order period) and copies its **state counts**; collections are summed from P04's per-invoice values (already aggregated per invoice, EL-M14) and shown only where P04 shows them; known costs / missing components only where P04 shows them. Label `basis: current_term_only` — not a forecast for the additional window. Without `Intelligence.OrderPerformance.View` → `availability: not_in_scope` (limitation `history_not_in_scope`). If the P04 evaluation fails → `availability: unavailable` (`history_unavailable`) and the conflict result is still returned (history is separate from the conflict decision). Customer exposure (P02) is not shown in v1 (`customer_exposure_not_shown`, P05-B2).

## 4. Internal input — `order_extension_input` (.NET → evaluator)

Opaque keys only (no GUIDs, order numbers, names, plates, routes, rates or tokens).

| Section | Content |
|---|---|
| Header | `schemaVersion`, `ruleVersion` (`EL-EXT-1.0`), `correlationId`, `assessmentDate` |
| `scenario` | `orderKey`, `currentLastDay`, `proposedLastDay`, `additionalWindow` (must equal §3.2) |
| `obligations[]` | `obligationKey`, `unitKey` or null, `ownership` (`owned` / `investor` / `supplier`), `unitStatusClass` (`available` / `in_use` / `not_ready`), `supplierCover[]` (windows, supplier units only), `evidenceKeys` |
| `replacementCandidates[]` | `unitKey`, `forObligationKeys`, `unitStatusClass`, `evidenceKeys` |
| `commitments[]` | `commitmentKey`, `unitKey` (a line unit or a candidate), `kind` (`rental_order` / `mobilization`), `holdClass` (§3.4), `interval` (`startDate` / `endDateExclusive`, null = open), `evidenceKeys` |
| `completeness` | `orders`, `mobilizations`, `units`: `complete` / `failed`; `subRentals`: `complete` / `failed` / `not_in_scope`. Any `failed` → .NET answers **503** without calling the evaluator (no approved isolation rule) |
| `evidence[]` | `evidenceKey`, `kind` (`order`, `order_line`, `unit`, `other_order_line`, `mobilization`, `sub_rental`), `observedAt` |

Bounds: ≤ 100 lines, ≤ 500 candidates, ≤ 2,000 commitments, ≤ 3,000 evidence entries; more → 503.

## 5. Internal output — `order_extension_evaluation`

`correlationId` and `ruleVersion` echoed; `outcome`, `outcomeReasons`; `lines[]` (one per obligation, same order): `state`, `reasonCodes`, `conditions`, `conflicts[]` (`commitmentKey`, `overlap`), `otherHolds[]` (`commitmentKey`, `holdClass`, `overlap`), `adjacentCommitmentKeys`, `lastFreeDay`, `nextCheck`, `evidenceKeys`; `alternatives` (`shortenedExtension` or null + reason, `replacements[]` with `swapWindow`, ≤ 5 `candidates`, `noneFound`). No text, URLs, amounts or raw IDs.

**.NET validation (reject → 503)** — implemented in `check_extension_evaluation_semantics` as the reference and mirrored in .NET (EL-W05-03): echoes; one line per obligation; every key known; every conflict names a `confirmed` commitment of **that line's unit** and its overlap is the **exact** clip to the window; `otherHolds` hold classes match; `conflict_confirmed` ⇔ `conflicts` non-empty; no `no_conflict_found` with other holds or with an uncovered supplier unit; `readiness_unverified` on every assessable line; `lastFreeDay` exact; outcome follows §3.8; shortened day exact; replacements only for conflict lines, only eligible candidates of that line, none committed in the swap window, never verified.

## 6. Public result — `order_extension_result`

| Element | Content |
|---|---|
| `order` | ID, number, stamp, assessment time, `Asia/Dubai`, `termsBasis: current_known_terms`, `currentLastDay` + source, `proposedLastDay`, `additionalWindow`, `scenario: proposed_extension_not_saved` |
| `outcome`, `outcomeReasons` | §3.8 |
| `lines[]` | label (as the order screen shows it), unit (ID, code, ownership; link only with `Operations.Equipment.View`), state, reasons, conditions, `conflicts[]` / `otherHolds[]` (overlap, `days`, hold class, kind, `reference` or null, evidence ID), `adjacentCommitment`, `lastFreeDay`, next check, evidence IDs |
| `alternatives` | shortened extension (`proposedLastDay`, `additionalDays`, `state: conditional`, conditions) or the reason it is not offered; replacements per conflict line; `ranking: not_ranked` |
| `history` | §3.10 |
| `limitations` | always `historical_terms_unavailable`, `rules_unconfirmed`, `customer_exposure_not_shown`; plus §3 / §7 labels |
| `evidence[]` | `E1…En` without gaps; kind, observation time, permitted route `/rental-orders/{id}`, `/equipment/{id}`, `/sub-rental-orders/{id}` or null (`/mobilizations` has no deep link) |

## 7. Authorization and field scope (EL-P01, EL-P02, EL-P05; review clarification §4)

`Sales.RentalOrders.View` alone is **not** treated as proof that a caller may identify another customer's order or see its protected fields. Three levels are kept apart:

| Level | What the caller gets | Requires |
|---|---|---|
| **A. Minimum authorized conflict assessment** (this order) | Outcome, line states, reasons, conditions, overlap **dates and days clipped to the additional window**, hold class and kind (`rental_order` / `mobilization`), shortened-extension day, next checks. Neutral wording: "another commitment of this unit". The other commitment's own full period, number, customer, site, rate and link are **not** shown | `Intelligence.OrderExtension.View` (new, default deny — P05-B1) → else **403**; `Sales.RentalOrders.View` for **this** order (P04 rule) → else **404** |
| **B. Identity of the conflicting order** | `reference` = order number + `/rental-orders/{id}` for that commitment, and the same link on its evidence entry | **All** of: approval switch `Intelligence:OrderExtension:OtherOrderIdentityApproved` = true (default **off**, access-owner decision P05-B1); `Sales.RentalOrders.View`; and the ERP's own access rule for opening **that specific order** passes (at ERP `273a07b` the order-detail endpoint applies the permission only — no record scope — which is why the default-off switch keeps identity withheld until the owner approves) |
| **C. Neutral evidence** (when B is not met) | `reference: null`, evidence `href: null`, limitation `other_order_identity_withheld` | — |

Never shown at any level in v1: the other order's **customer** (name or ID), site, rates or amounts; supplier, plate or sub-rental number; investor owner. Mobilizations have no route.

**Derived values follow the same scope (EL-P02):** counts and `days` are of overlaps inside the window only; the shortened day and the replacement list are computed from the full commitment set (a restricted identity is not an input to them, so they reveal nothing beyond level A); reason codes and next checks are codes, never text naming another order; evidence numbering is gap-free (P04 G-P04-16 rule), so a withheld entry cannot be counted from a gap; and **only evidence that supports the returned result is published** (the order, line, conflict / hold, shortened-extension and returned-candidate evidence) — evaluator input that the result does not use (for example an ineligible candidate and its own bookings) is never listed (EL-W05-05 review §6, G-P05-08). Replacement units: code always (as P01), link only with `Operations.Equipment.View`. History: P04 field scope unchanged (§3.10). Everything restricted is removed **before** the result is built; the evaluator never receives identities (§4).

## 8. Status codes, stale order and validation

200 assessed (any outcome, including scenario-level `not_assessable`) · 400 malformed body, unknown field, bad date, unsupported version, body over 4 KB · 401 · 403 missing `Intelligence.OrderExtension.View` · 404 order missing, deleted or not viewable · 409 `expectedStamp` differs from the current stamp (`revision_conflict`) · 503 evaluator unavailable, a commitment / unit / order read failed, bounds exceeded, or the evaluation failed validation · 429 not in v1 (DV-01). Repeated previews with the same day give the same answer apart from `correlationId` and `assessedAt`; no row, stamp or term changes (EL-T17).

## 9. Independent oracle (hand-calculated before implementation)

`contracts/order-extension-v1/fixtures/EL-S11_oracle_cases.json` (25 cases) and the matching database rows `28_test_fixtures_p05_extension.sql` (cases C01 – C15; one order, unit and category per case; prefixes `f51…f59`; customers TSTP05). Valid for any assessment date 11 Dec 2026 – 31 Jan 2027.

| Case | Facts (proposed last day 15 Feb 2027 unless stated; current last day 31 Jan) | Expected |
|---|---|---|
| **C01 EL-S11** | TP5-RO-02 **confirmed**, same unit, 10 – 28 Feb; same-category TP5-U01R free | `conflict_confirmed` **10 – 15 Feb (6 days)**; 1 – 9 Feb free; last free day 9 Feb; shortened to **9 Feb** (9 days, conditional); replacement TP5-U01R (conditional); history = P04 result (window to the end of the assessment month: Nov covered_alternate, Dec period_open when assessed in Dec 2026) |
| C02 | other booking **Draft** | `conditional` (`provisional_hold_overlaps`), 10 – 15 Feb provisional; no alternatives |
| C03 | other booking starts **16 Feb** | `no_conflict_found`, `adjacent_commitment` |
| C04 | other booking starts **15 Feb** | `conflict_confirmed` 15 Feb (1 day); shortened to 14 Feb; no replacement found |
| C05 | other booking **Cancelled** | `no_conflict_found` |
| C06 | earlier order **Returned** (Nov 2026), unit on this order, **no** demobilization or later deployment record | `conditional` (`release_not_evidenced`), 1 – 15 Feb (15 days) — expired period is not evidence |
| C14 | as C06, plus the unit's **deployment to this order** on 1 Jan 2027 (after the earlier order ended) | `no_conflict_found` (released by subsequent handover) |
| C15 | as C06, plus the earlier order's mobilization **Demobilized** on 20 Nov 2026 | `no_conflict_found` (released by completed return) |
| C07 | **open mobilization** of the unit (from 3 Jan), not linked to this order | `conditional` (`release_not_evidenced`), 1 – 15 Feb |
| C08 | **supplier unit**, sub-rental covers January only | `conditional` (`supplier_cover_unconfirmed`) |
| C09 | supplier unit, confirmed sub-rental to 20 Feb | `no_conflict_found` (narrow caller without sub-rental view: `conditional`) |
| C10 | conflict as C01; the only same-category unit booked 12 – 20 Feb | `conflict_confirmed`; shortened 9 Feb; **no eligible replacement** |
| C11 / C12 | this order **Draft** / **Returned** | `not_assessable` (`order_is_draft` / `order_ended`), evaluator not called |
| C13 | line without a unit | `not_assessable` (`unit_not_selected`) |
| R01 / R02 | proposed 31 Jan / 2 Feb 2028 | `not_assessable` (`proposed_not_after_current_end` / `extension_too_long`) |
| R03 | `15/02/2027`, extra field, version 2.0 | 400 |
| R04 | stale stamp | 409 |
| R05 | narrow caller (extension + order view only) | same conflict as C01; identity withheld; history `not_in_scope`; no equipment links |
| R06 | identity switch ON (local simulation of an approval) | reference TP5-RO-02 + link; customer still never shown |
| R07 / R08 | no extension permission / no order view | 403 / 404 |
| R09 | evaluator down or read failure | 503 |
| R10 | 3 previews, two proposed days | same answer per day; order stamp and row counts unchanged |

The 12 negatives of the entry review map to C02, C03, C04, C05, C06, C07, C08, R01, R05, R04, R09, R10 (`entryReviewNegatives` in the oracle file).

## 10. Baseline trace (ERP field → contract → C01)

| ERP source (read-only) | Contract field | C01 value |
|---|---|---|
| `RentalOrders.UpdatedDate` ?? `CreatedDate` | `order.stamp` | 2026-12-11T00:00:00Z |
| `RentalOrders.Status` | §3.3 class | Active → assessable |
| `RentalOrders.RentalEndDate` (UAE date) | `scenario.currentLastDay` / `order.currentLastDay` (`rental_end_date`) | 2027-01-31 |
| request `proposedLastDay` (not stored) | `scenario.proposedLastDay` | 2027-02-15 |
| derived | `additionalWindow` | [2027-02-01, 2027-02-16) |
| `RentalOrderLines.EquipmentId` → `Equipment.SourceType`, `Status` | `obligations[].unitKey`, `ownership`, `unitStatusClass` | unit-1, owned, in_use (Rented) |
| other `RentalOrderLines` + `RentalOrders` (same `EquipmentId`, status, dates) | `commitments[]` (§3.4) | cmt-1 confirmed [2027-02-10, 2027-02-28) |
| `Mobilizations` (Mobilized, same unit, not this order) | `commitments[]` kind `mobilization` | none (C01's own mobilization is excluded) |
| `Equipment` same `CategoryId`, owned, ready | `replacementCandidates[]` | unit-2 (TP5-U01R), available |
| `SubRentalOrders` (linked to this order, plate) | `obligations[].supplierCover` | — (owned unit) |
| P04 preview result (same caller) | `history` | P04 counts |

## 11. Review questions for this contract

1. Is the boundary reading acceptable — own last day **inclusive**, other commitments ending on their **handover day** (P01, unchanged), so a booking starting the day after the proposed last day is `no_conflict_found` with `adjacent_commitment` (P05-A1)?
2. ~~P05-only release reading for a Returned / FinalBilling order based on an expired period~~ — **resolved in review §4**: release only on evidence (§3.4).
3. Is the three-level visibility rule (§7), with the default-off identity switch until the access owner answers P05-B1, the right reading of EL-P01 / EL-P02 / EL-P05?
4. Is "history failure does not block the conflict result" (§3.10) acceptable, given history is a separate section?
5. Is a new permission `Intelligence.OrderExtension.View` (default deny) the right fallback, or should the P04 permission be reused (P05-B1)?
