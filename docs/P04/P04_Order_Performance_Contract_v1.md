# P04 — `order-performance v1` contract (EL-W04-02) — ACCEPTED (Step 2a), revised in Step 2b

**Status:** accepted by the lead in the Step 2(a) review. Step 2b produced the JSON Schema (`contracts/order-performance-v1/`), examples, contract tests and the .NET effective-obligation projection from this document. No endpoint exists yet (EL-W04-05).
**Step 2b changes (from the Step 2(a) review):** state `not_due` renamed to `period_open` (it must not imply a customer-approved billing schedule); limitation `billing_schedule_unconfirmed` added; reason `order_period_unknown` added; the §3a line-copy rule is described as an engineering fallback (limitation `alternate_coverage_fallback`), not customer-approved; default window rule made exact (§2).
**Rules:** EL-R04, EL-R06; scenarios EL-S09, EL-S10; acceptance EL-A03, EL-A04, EL-A07. Fallbacks: entry review §5 and `docs/Customer_Validation_Queue/P04_Business_Questions.md`.
**Unchanged:** quotation contract v1 (`assessment-v1.schema.json`), rule set `EL-QUOTE-1.0`, quotation endpoints.

---

## 1. Endpoints

| Boundary | Endpoint | Messages | Owner |
|---|---|---|---|
| Browser → EasyLift API | `POST /api/intelligence/v1/rental-orders/{orderId}/performance:preview` | `order_performance_request` → `order_performance_result` or `problem` | .NET API |
| API → private evaluator | `POST /internal/v1/order-performance:evaluate` (header `X-Service-Token`) | `order_performance_input` → `order_performance_evaluation` or sanitized `problem` | Python evaluator |

Both are synchronous, bounded and side-effect-free. HTTP 200 creates no record. `Cache-Control: no-store`. One order per request.

## 2. Public request — `order_performance_request`

| Field | Type | Rule |
|---|---|---|
| `kind` | `"order_performance_request"` | required |
| `schemaVersion` | `"1.0"` | required; anything else → 400 |
| `expectedStamp` | string (UTC timestamp) or null | Order has no revision number. The stamp is the order's last change time (`UpdatedDate`, else `CreatedDate`). If given and different from the current stamp → **409**. If null, the current order is assessed and its stamp is returned |
| `window` | `{ startDate, endDateExclusive }` or null | Optional, calendar dates (UAE business day). Must lie inside the order period; ≤ 366 days; start < end (otherwise 400). Null → the order period; an open end stops at the end of the assessment month; if longer than 366 days, the last 12 calendar months |

No rates, amounts, invoice choices or overrides are accepted.

## 3. Assessment model (what the engine decides)

**Grain:** one **obligation** per order line with a selected unit (`EquipmentId`) × one **period segment** per calendar month inside the window (first / last segment clipped to the window). Lines without a selected unit → obligation `not_assessable` (reason `unit_not_selected`).

**Terms basis:** the current terms of the order, labelled `current_known_terms`. Limitation `historical_terms_unavailable` is always present (EL-D08 fallback: orders are editable only in Draft, no term history exists).

**Limitations** (codes in the result): `historical_terms_unavailable` (always), `billing_schedule_unconfirmed` (always, until EL-D07), `quantification_withheld` (while no policy), `rate_basis_unsupported` (Hourly / Trip / Fixed / Custom), `alternate_coverage_fallback` (on any `covered_alternate`, §3a).

**Segment states** (assessment states, never ERP states):

| State | Meaning | Rule (in order of evaluation) |
|---|---|---|
| `not_assessable` | No supported obligation | Unit not selected (`unit_not_selected`); rate basis not in {Daily, Weekly, Monthly} under the current fallback (`rate_basis_unsupported`; Hourly, Trip, Fixed, Custom need EL-D07); order not in a billable state (`order_not_billable`); or the order has no start date (`order_period_unknown`) |
| `period_open` | The calendar period has not ended yet | Segment not yet ended at the assessment date (reason `period_not_ended`, next check `await_period_end`). **This does not mean billing is due or not due**: no customer-approved billing schedule exists (EL-D07), so the engine says only that the period is still running (limitation `billing_schedule_unconfirmed`) |
| `reconciliation_required` | Coverage cannot be proven either way | More than one confirmed invoice covers the same segment (`overlapping_coverage`); or a covering candidate matches only partly (`partial_match`); or a rental-order invoice cannot be shown to cover this unit and obligation (`obligation_not_demonstrated`); or the evidence is incomplete (`deployment_link_missing`, `work_not_approved`, `source_read_incomplete`) |
| `covered_confirmed` | Billed directly | A **confirmed** timesheet invoice whose `SourceId` is an Approved timesheet of this obligation's deployment for the same month |
| `covered_alternate` | Billed through another verified path (EL-S09) | No direct timesheet invoice, and exactly one **confirmed** rental-order invoice with `SourceId` = this order, **same customer**, whose invoiced period contains the whole segment, **and** which demonstrably covers **the same unit and obligation**: the invoice holds exactly one line that is an unaltered copy of this obligation's order line (§3a). Otherwise → `reconciliation_required` (`obligation_not_demonstrated`) |
| `pending_draft` | Billing started, not confirmed (EL-S10 first case) | Only **draft** invoices match by type + ID + customer + period |
| `verified_gap` | Verified missing billing (EL-S10 second case) | No confirmed or draft match, **and** completeness holds: the unit is deployed to this order for the whole segment (linked mobilization); every timesheet that exists for the segment is Approved (a Draft / Submitted / Rejected one → `work_not_approved`); all source reads complete; segment ended |

**§3a Same unit and obligation (Step 1 review §4; EL-R06, EL-S09).** `CreateInvoiceFromRentalOrder` copies every order line into the invoice with the same `SortOrder`, `Quantity`, `UnitRate` and `TaxPercent`; invoice lines carry **no** link to the order line or unit (only name / plate text, which is never used). The typed evidence that a rental-order invoice covers an obligation is therefore: the invoice contains **exactly one** line whose `SortOrder`, `Quantity`, `UnitRate` and `TaxPercent` equal those of the obligation's order line, and no other invoice line has the same values. The unit comes from the order line (`EquipmentId`). If the copy is missing, altered (e.g. a draft edited before confirmation) or ambiguous, coverage is **not** demonstrated and the segment stays `reconciliation_required`. The same check applies to `pending_draft` candidates (a draft without a valid line copy → `reconciliation_required`). This rule is an **engineering fallback**: it is not customer-approved and not universally reliable (for example, a draft edited before confirmation or two lines with identical values defeat it, and then the result stays `reconciliation_required`). Every `covered_alternate` result carries limitation `alternate_coverage_fallback`. P04-A2 stays open for Finance.

**Step 3 implementation notes (EL-W04-03).**
- *Sources read* (as the reader, one snapshot): mobilizations of the order's units overlapping the window (linked to this order, another order or none); their timesheets; invoices of this order (`SourceType=RentalOrder`, `SourceId`=order, any customer), of those timesheets, and of the same customer whose rental period overlaps the window (not cancelled). At most 500 invoices; more → invoices read `failed` → 503.
- *Order of evaluation* per segment: order-term states (unit, rate basis, order status, `period_open`) → incomplete reads (`source_read_incomplete`) → confirmed coverage (more than one → `overlapping_coverage`; one timesheet invoice → `covered_confirmed`; one order invoice **with** a line copy → `covered_alternate`; order invoice without a copy → `obligation_not_demonstrated`) → drafts (`pending_draft`, or `obligation_not_demonstrated` without a copy) → anything that prevents a verified gap (`deployment_link_missing`, `work_not_approved`, `partial_match`) → `verified_gap`.
- *`partial_match`* = a non-cancelled invoice that could be this billing but does not demonstrably cover the segment: an invoice of this order for another customer or another period, a timesheet invoice of this unit's work that is not a valid direct match, or a same-customer invoice (not of this order) holding an unaltered copy of this obligation's line and overlapping the segment. This is conservative (G-P04-09).
- *`obligationCopies`* are computed for rental-order **and** other (Direct / SalesOrder / ServiceRequest) invoices, never for timesheet invoices; only a copy on an invoice of **this order** can give coverage.
- *`order_period_unknown`*: when the order has no rental start date, .NET returns one `not_assessable` segment per line (assessment day, reason `order_period_unknown`, or `unit_not_selected` for a line without unit) and does not call the evaluator — there is no period to reconcile (Step 2b review finding, G-P04-08).
- *Deployment period:* mobilization date to demobilization date (exclusive; open while not demobilized). *Invoice period:* `RentalStartDate` to `RentalEndDate` + 1 day.

**Step 4 implementation notes (EL-W04-04).**
- *Collections* (amount scope only — switch `AmountsApproved` + `Finance.Invoices.View`, and a company currency): for each **confirmed** invoice of this order or of its timesheets, same customer: invoiced total (grand total), receipts linked to that invoice, and **confirmed applied** credit notes linked to that invoice. Receipts and credits are summed **per invoice in the database, separately**, before anything is combined (EL-M14). No outstanding balance, ageing or exposure is derived here.
- *Costs* (cost scope only — switch `CostsApproved` + `Finance.VendorBills.View`): vendor bills of sub-rentals whose `LinkedRentalOrderId` is this order, status Confirmed / PartiallyPaid / Paid, each bill once → `knownAttributable` (a draft bill is listed to the evaluator but is not a known cost; cancelled bills are ignored). Missing components are named, never estimated: `sub_rental_without_bill` (per sub-rental without a confirmed / partially paid / paid bill), `owned_unit_cost_unattributed` (the order has owned units; the ERP holds no per-order cost for them), `expense_not_allocated` (always: the ERP does not allocate operating expenses to orders). An unknown vendor-bill status is not guessed: the bill is left out and costs are `failed` (incomplete).
- Outside the caller's scope nothing is **read**, so nothing restricted can reach the evaluator or the result (EL-T14).

**Matching is strict:** invoice `SourceType` and `SourceId` must both match; customer must match the order's customer; the period must contain the segment; cancelled invoices never count. Invoice line text (equipment name / plate) is never used. Direct, SalesOrder and ServiceRequest invoices of the same customer are listed as `unlinked_invoice` evidence only.

**Quantification:** a `verified_gap` amount is returned **only** when an approved quantification policy version is configured **and** amounts are in the caller's field scope. Until EL-D07 is approved the policy is null and the result carries `quantification_withheld: basis_not_approved` with the facts needed for a manual check (segment days, deployed days, rate basis; unit rate only in scope). The timesheet handler's 260 / 10 / 60 hour conversion is never used.

**Collections** (field scope only): per confirmed covering invoice — invoiced total, linked payments total, confirmed applied credits total; aggregated per invoice before joining (EL-M14). Shown separately from coverage.

**Costs** (field scope only): attributable = vendor bills linked to a sub-rental whose linked rental order is this order, each bill counted once; not Cancelled. Missing components are named (`sub_rental_without_bill`, `owned_unit_cost_unattributed`, `expense_not_allocated`). No profitability or contract total (P04 §7).

## 4. Internal input — `order_performance_input` (.NET → evaluator)

Opaque keys only (no GUIDs, names, plates, URLs or tokens).

| Section | Content |
|---|---|
| Header | `schemaVersion`, `ruleVersion` (`EL-ORDER-1.0`), `quantificationPolicyVersion` (null), `correlationId`, `assessmentDate`, `window` |
| `order` | `orderKey`, `statusClass` (`not_started`, `billable`, `closed`, `cancelled`), `rateBasis`, `customerKey` |
| `obligations[]` | `obligationKey`, `lineKey`, `unitKey` or null, `quantity`, `unitRate` (only when in scope, else null) |
| `deployments[]` | `deploymentKey`, `unitKey`, `orderLinked` (bool), `interval` |
| `work[]` | `workKey`, `deploymentKey`, `periodMonth`, `periodYear`, `status` (`draft`, `submitted`, `approved`, `rejected`), `approvedHours` (null unless approved) |
| `invoices[]` | `invoiceKey`, `pathType` (`rental_order`, `timesheet`, `other`), `sourceMatch` (`this_order`, `work:<workKey>`, `none`), `customerMatch` (bool), `status` (`draft`, `confirmed`, `cancelled`), `interval` or null, `obligationCopies[]` (obligation keys with exactly one unaltered line copy — computed by .NET from typed values, §3a; empty when none; never on timesheet invoices), `total` (scope) |
| `collections[]` | `invoiceKey`, `paid`, `creditsApplied` (scope) |
| `costs[]` | `costKey`, `kind` (`vendor_bill`), `status`, `amount` (scope); `missingCostComponents[]` |
| `completeness` | per source: `complete` / `failed` (a failed read → 503 unless an approved isolation rule exists — none in v1) |
| `evidence[]` | `evidenceKey`, `kind`, `observedAt` |

## 5. Internal output — `order_performance_evaluation` (evaluator → .NET)

`correlationId` and `ruleVersion` echoed; `segments[]`: `obligationKey`, `interval`, `state`, `reasonCodes[]`, `evidenceKeys[]`, `nextCheck` (code); `quantification`: `withheld` + reason, or amount per gap (only with a policy); `summary` counts per state. No text, URLs or raw IDs.

**.NET validation (reject → 503):** echoed IDs and versions; every key known; segments inside the window and non-overlapping per obligation; legal state for the facts (e.g. no `covered_*` without a confirmed matching invoice, no `covered_alternate` unless that invoice's `obligationCopies` contains the obligation, no `verified_gap` when completeness fails or a draft match exists); amounts only when a policy and scope exist; counts equal segments.

## 6. Public result — `order_performance_result`

| Element | Content |
|---|---|
| Anchor | order ID, order number, stamp, assessment time, window and its source, `termsBasis: current_known_terms` |
| Obligations | per line: label (line description / unit as the ERP order screen already shows), segments with state, reasons, next check, evidence references |
| Billing summary | counts per state; overlapping and unlinked invoices listed |
| Collections | only in field scope |
| Costs | only in field scope: known attributable components, missing components by name |
| Limitations | always `historical_terms_unavailable`; `quantification_withheld` while EL-D07 is open; unsupported rate bases |
| Next checks | codes such as `confirm_draft_invoice`, `review_overlapping_invoices`, `verify_alternate_coverage`, `approve_timesheet`, `link_deployment_to_order` — existing EasyLift actions only |
| Evidence | opaque IDs, kind, observation time, permitted relative route: `/rental-orders/{id}`, `/invoices/{id}`, `/timesheets/{id}`, `/sub-rental-orders/{id}` (`/mobilizations` has a list route only — no deep link) |

## 7. Access and field scope (EL-D09 fallback)

| Item | Rule |
|---|---|
| Feature | New permission `Intelligence.OrderPerformance.View` (PermissionCatalog + one EndpointPermissionMap line). Without it → 403 from the ERP filter |
| Record | The order must exist and not be deleted → otherwise 404 (same non-disclosing rule as quotations) |
| Amounts (rates, invoice totals, collections, gap amounts) | Approval switch `Intelligence:OrderPerformance:AmountsApproved` (default **off**) **and** `Finance.Invoices.View` |
| Costs | Switch `Intelligence:OrderPerformance:CostsApproved` (default **off**) **and** `Finance.VendorBills.View` |
| Narrow vs broad | Restricted values are removed **before** evaluation (EL-T14 differential test, as in P02) |
| Invoice evidence (EL-W04-06, EL-P01 / P02 / P05) | Only with `Finance.Invoices.View`. Without it the **server** removes every invoice evidence entry, invoice ID in a segment, `unlinkedInvoiceIds`, `overlappingInvoiceIds` and collections, and numbers the remaining evidence without gaps (E1…En), so no individual invoice and no invoice count can be inferred. Segment states, reason codes, next checks and state counts of the order's own obligations are unchanged (they identify no invoice and are the purpose of `Intelligence.OrderPerformance.View`); the evaluation itself is the same for every caller |
| Order record | Also requires `Sales.RentalOrders.View` (else 404) |

## 8. Status codes

200 assessed (any state mix) · 400 malformed / unsupported version / bad window · 401 · 403 feature permission · 404 missing, deleted or out-of-scope order · 409 stamp mismatch · 503 evaluator / source read / validation failure · 429 not in v1 (DV-01, D-03).

## 9. Independent oracles (hand-checked, before implementation)

Common fixture: customer C1; rental order O1 (Monthly, unit U1, Active), window 1–31 Jan 2027; mobilization M1 for O1 / U1 1 Jan – 1 Feb 2027; assessment date 15 Feb 2027.

| Case | Facts | Expected segment state (Jan 2027) |
|---|---|---|
| **S09** (EL-T28) | Timesheet T1 (M1, Jan) **Approved**; no timesheet invoice; rental-order invoice I1 `SourceType=RentalOrder`, `SourceId=O1`, customer C1, **Confirmed**, period 1 Jan – 31 Jan | `covered_alternate`, evidence T1 + I1 |
| S09-N1 | as S09 but I1 `SourceId` = another order | `reconciliation_required` (no proven coverage; Approved work present) — never covered |
| S09-N2 | as S09 but I1 customer ≠ C1 | `reconciliation_required` |
| S09-N3 | as S09 but I1 period 1 – 28 Feb | `reconciliation_required` |
| S09-N4 | as S09 but I1 `SourceType=Direct` | `reconciliation_required`; I1 listed as `unlinked_invoice` |
| S09-N5 | as S09 plus a second confirmed order invoice I2 for the same period | `reconciliation_required` (`overlapping_coverage`) |
| S09-N6 | as S09 but I1's line `UnitRate` differs from O1's line (edited before confirmation) | `reconciliation_required` (`obligation_not_demonstrated`) |
| S09-N7 | O1 has two unit lines (U1, U2); I1 contains an unaltered copy of the U1 line only | U1: `covered_alternate`; U2: `reconciliation_required` (`obligation_not_demonstrated`) |
| S09-N8 | I1 contains two identical copies of the U1 line | `reconciliation_required` (`obligation_not_demonstrated`, ambiguous) |
| **S10a** (EL-T29) | as S09 but I1 **Draft** | `pending_draft` |
| **S10b** (EL-T29) | T1 Approved, M1 linked, all reads complete, **no** invoice at all | `verified_gap`; amount **withheld** (`basis_not_approved`) |
| S10b-N1 | as S10b but M1 not linked to O1 | `reconciliation_required` (`deployment_link_missing`) |
| S10b-N2 | as S10b but T1 Submitted | `reconciliation_required` (`work_not_approved`) |
| Direct timesheet billing | T1 Approved, timesheet invoice `SourceId=T1`, Confirmed | `covered_confirmed` |
| Period open | window Feb 2027, assessment date 15 Feb | `period_open` (`period_not_ended`) |
| Unsupported basis | O1 `RateBasis=Trip` | `not_assessable` |
| **Costs** (EL-T29) | Sub-rental SR1 linked to O1 with vendor bill VB1 (Confirmed, 4,000.00); sub-rental SR2 linked to O1 without a bill | known attributable 4,000.00 (VB1 once); missing `sub_rental_without_bill` (SR2) |

## 10. Review questions for this contract

1. Is the order stamp (`UpdatedDate`, else `CreatedDate`) acceptable for 409 handling, given orders are editable only in Draft?
2. Is the calendar month the right segment grain until EL-D07 defines period allocation?
3. Is "Daily / Weekly / Monthly assessable, others `not_assessable`" the right fallback?
4. Is the completeness rule for `verified_gap` (linked deployment for the whole segment, any existing timesheet Approved, complete reads, ended segment) sufficient?
5. Are the two default-off switches the right field-scope fallback for amounts and costs?
6. Is the unaltered line copy (§3a: same `SortOrder`, `Quantity`, `UnitRate`, `TaxPercent`, exactly one) acceptable as the typed proof of same unit and obligation until Finance confirms P04-A2?
