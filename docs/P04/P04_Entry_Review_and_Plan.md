# P04 — Active Rental Performance: Entry Review (EL-W04-01) and Plan

**Project:** EasyLift Intelligence Engine (FDE) · **Developer:** Nabeela · **Status:** entry review submitted; no behaviour changed
**Inputs read:** P04 phase post v1.0; programme direction "Deferred Validation Register | Post-P06 Execution" (8 Dec 2026); Product Bible EL-C02 / EL-FN05; Requirements EL-A03, EL-A04, EL-A07; Decision Rulebook EL-R04, EL-R06; Domain and Data Guide EL-M10 – EL-M16; Scenarios EL-S09, EL-S10; Discovery Register EL-D07 – EL-D10; UI reference EL-UI02; API contract note on order work; P03 records; ERP source (read-only inspection of the private P02-entry Server / Client exports; to be re-checked against the clone before code).

---

## 1. Goal (P04 post §2)

Operations and Finance can compare an order's agreed terms with supported deployment, approved work, billing, collections and attributable costs, and can tell a **verified gap** from **pending reconciliation** — read-only, inside the existing rental-order detail.

## 2. Baseline and entry gate

| Entry requirement (P04 §4) | State |
|---|---|
| P03 closure | P03 **local engineering accepted**; release gates EL-K02 – K05 **deferred and tracked** (`docs/Post_P06_Deferred_Validation/`, DV-01 – DV-12) by programme direction, which authorizes P04 development |
| Approved source baseline | Engineering candidate: public `7385dda` (code unchanged since `6034bb9`); private clone `40e1d07` (snapshot root). Reconciliation with the latest ERP source is deferred to the Mubashira integration (DV-03) |
| Historical term evidence, billing definitions, Finance validation | Not available → decisions EL-D07, EL-D08 with approved fallbacks (§5); Finance validation of real orders → deferred item (§8) |
| Typed order contract reviewed before implementation | Draft outline in §4 for review; full contract is Step 2 and is reviewed **before** any code |
| Quotation behaviour pinned | Contract v1 and rules `EL-QUOTE-1.0` unchanged; 193 .NET / 94 Python tests are the regression base |

## 3. ERP source facts (read-only)

| Area | Fact | Consequence for P04 |
|---|---|---|
| Rental order terms | `RentalOrder`: `RentalStartDate`, `RentalEndDate`, `PlannedReturnDate`, `RateBasis` (Daily, Weekly, Monthly, Custom, Hourly, Trip, Fixed), `Terms` text, totals; `RentalOrderLine`: `EquipmentId` (nullable), `Quantity`, `UnitRate`, `DiscountAmount`, `TaxPercent` | Obligation can be built per line × period only for supported rate bases; Custom / Trip / Fixed need a business rule (EL-D07) |
| Term history | `UpdateRentalOrder` edits **only Draft** orders; dates and lines are set only on create / update; `AuditLog` records status transitions, not term values | For a confirmed order the current terms are the agreed terms **as far as the code shows**; there is **no historical term record** → historical comparisons are unsupported (EL-D08 fallback). Other date-changing paths to be re-checked in Step 2 |
| Agreements | `Agreement` (manual, optional `RentalOrderId`, printed hire table) | Possible term evidence — business must say if it is authoritative (question P04-B2) |
| Deployment | `Mobilization`: nullable `RentalOrderId`, `EquipmentId`, `MobilizationDate`, `DemobilizationDate`, `Status` (Mobilized, Demobilized, ReturnedToSupplier) | A missing link is **not** evidence of zero work (EL-M10) |
| Approved work | `Timesheet` per mobilization and month (`PeriodMonth`, `PeriodYear`, `Status` Draft / Submitted / Approved / Rejected); `TimesheetLine`: `WorkDate`, `HoursWorked`, `DeductionHours` | Only Approved counts as approved work; reported and submitted stay separate |
| Billing | `Invoice`: `SourceType` (Direct, SalesOrder, RentalOrder, ServiceRequest, Timesheet), `SourceId`, `Status` (Draft, Confirmed, Cancelled), header `RentalStartDate` / `RentalEndDate`; `InvoiceLine` has text `EquipmentName` / `PlateNumber`, **no** period or equipment ID | Coverage only through typed source **and** ID; line text cannot allocate a unit or period (EL-M12) |
| Order invoice path | Allowed from Active / ReturnDue / Returned / FinalBilling; copies the **whole** order period; **no duplicate guard seen** | Several order invoices can cover the same period → overlapping coverage is a review item (EL-R06 §3) |
| Timesheet invoice path | Approved timesheets only; one invoice per timesheet (guarded); its own 260 / 10 / 60 hour conversion | Conversion applies to that handler only, never generalised (EL-R06 §5) |
| Collections | `PaymentReceived`, `CreditNote` per invoice | Aggregate separately per invoice (EL-M14) |
| Costs | `VendorBill` → nullable `SubRentalOrderId`; sub-rental → `LinkedRentalOrderId`; `Expense` by equipment (no job allocation) | Only bills linked through a sub-rental of this order are attributable; expenses are **not** (EL-M15, M16) |
| Access | ERP view routes for rental orders, invoices, timesheets and mobilizations are open to any signed-in user (`"*"`); `Finance.Invoices.View`, `Finance.VendorBills.View`, `Finance.CustomerStatement.View` exist | P04 needs its own preview permission and field scope for amounts (EL-D09) |
| UI | `src/pages/orders/RentalOrderDetailPage.tsx` at `/rental-orders/:id` (already shows `LinkedSubRentalOrdersPanel`) | One new host touch point for the panel, like P01's `QuotationDetailPage.tsx` |

## 4. Proposed design (outline for review — no code yet)

- **Separate typed contract `order-performance v1`** (request, evaluator input, evaluator result, public result). The quotation contract v1 is not changed (P04 §7 "Do Not Change"; API contract note: no untyped catch-all).
- **Anchor:** one rental order (no revision number exists; a staleness stamp such as `UpdatedDate` is proposed for 409 handling — decided in Step 2).
- **Assessment window:** the order's own period by default; optional calendar month(s) inside it.
- **Per obligation and period segment, distinct outcome states:** `covered_confirmed` · `covered_alternate` (S09) · `pending_draft` (S10a) · `reconciliation_required` (incomplete or overlapping linkage) · `verified_gap` (S10b, only with an approved obligation and complete data) · `not_assessable` (unsupported rate basis or missing terms). Assessment states stay separate from ERP states.
- **Amounts:** shown only behind field scope (approval switches, default off, as in P02). A gap is quantified only with an approved obligation, comparable basis and complete coverage; otherwise the discrepancy and the required check are shown.
- **Costs:** attributable vendor bills via this order's sub-rentals, counted once; everything else listed as missing or unattributed. No profitability (P04 §7).
- **Evaluator:** a separate deterministic order-performance endpoint and schema; .NET projects only permitted facts, validates the answer, and builds evidence and links (same pattern as P01 / P02).
- **Permission:** new `Intelligence.OrderPerformance.View` with one map line (host files already touched in P01) — needs EL-D09 approval; fallback: feature stays off.

## 5. Decisions and fallbacks

| Decision | Owner | Fallback used for engineering |
|---|---|---|
| EL-D07 billing paths, alternate-coverage evidence, period allocation, rates / deductions, what is a gap | Finance + Commercial | Show billing stage; `reconciliation_required` where coverage is unresolved; quantify **verified** gaps only |
| EL-D08 historical terms and who confirms revised plans | Commercial + Operations | Current terms of a confirmed order are used and labelled "current known terms"; historical comparison marked unsupported |
| EL-D09 role-to-record and field scope | Product owner + access owner | Deny / omit; amounts and costs behind default-off approval switches |
| EL-D10 source baseline and acceptance samples | Product owner + repository owner | Engineering on the clone; reconciliation deferred (DV-03); synthetic fixtures only |

Business questions are added to `docs/Customer_Validation_Queue/P04_Business_Questions.md`.

## 6. Verification plan

| Case | Proof |
|---|---|
| EL-T28 / EL-S09 | Fixture: approved timesheet without a timesheet invoice + confirmed rental-order invoice covering the same customer, order, unit and period → `covered_alternate`; negatives: mismatched source type, ID, customer, period or obligation → no coverage / `reconciliation_required` |
| EL-T29 / EL-S10 | Fixture A: draft invoice only → `pending_draft`; fixture B: complete data, zero confirmed coverage, no alternate → `verified_gap` (quantified only with approved basis); incomplete supplier attribution → missing cost stays visible |
| Regression (P04 §14) | Quotation suites, auth, no-write (EL-T17 snapshot), failure, stale, concurrent; visibility bypass through alternate routes; full-path trace |
| Independent oracle | Hand calculations for each fixture, documented before implementation |

## 7. Step plan

| Step | Work item | Content |
|---|---|---|
| 1 | EL-W04-01 | This entry review, deferred-register rows, business questions |
| 2 | EL-W04-02 | Typed order contract (for review before code) + effective-obligation projection |
| 3 | EL-W04-03 | Reconciliation of mobilizations, timesheets and invoices (typed joins) |
| 4 | EL-W04-04 | Draft / confirmed / collections separation; attributable costs; independent calculation |
| 5 | EL-W04-05 | Native order panel, API cases, regression |
| 6 | EL-W04-06 | Review and close |

## 8. Deferred (environment / external only)

Recorded in `docs/Post_P06_Deferred_Validation/P04_P06_Deferred_Items.md`: equivalent release gates for the order capability, Finance validation of billing definitions against real orders, and an approved real order case.

## 9. Blockers

None for engineering: every open decision has a safe fallback. Implementation starts only after the Step 2 contract is reviewed.
