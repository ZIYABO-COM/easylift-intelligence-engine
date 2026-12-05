# P02 — Complete Quotation Decision: Entry Review (EL-W02-01) and Implementation Plan

**Project:** EasyLift Intelligence Center · **Developer:** Nabeela · **Status:** entry review submitted; no behaviour changed
**Predecessor:** P01 CLOSED — accepted with recorded limitations (reviewed commit `36f5def74230f54b6c6c0106b03409771bef52d9`)
**ERP reference:** `273a07b0d07cfd2f168c6cbc664336137bf72612`; private clone checkpoint `af5b30288faf916df75eb12b5135360db0f995a7` (P01 host integration only; local)
**Inputs read:** P02 phase post v1.0, Product Bible, Requirements, Domain and Data Guide (EL-M01–M18), Decision Rulebook (EL-R01–R09), Identity/Permissions/Field Scope (EL-P01–P06), Scenarios and Oracles (EL-S01–S12), Read Projections and Evidence, API and Engine Contracts, Discovery and Decision Register (EL-D01–D09), paired private Server and Client Repomix of the clone checkpoint.

---

## 1. Goal (from the P02 post)
The reviewer can **compare owned, investor, supplier and mixed fulfilment** where supported, see **coverage and conditions by time segment**, and inspect **allowed comparable costs** and **customer exposure** — each as a separate decision dimension, within the caller's permitted scope. Advisory and read-only; no ERP record changes.

**Excluded:** staging enablement, order performance, extension, portfolio, transaction automation, unsupported financial rankings, unapproved cost components, unsupported supply classes.
**Do not change:** P01 contract/version behaviour, native quote actions, scoped reader, private evaluator, ERP state.

## 2. Drift and baseline reconciliation
| Check | Result |
|---|---|
| Clone vs ERP reference | Clone = `273a07b` + the P01 host integration recorded in `docs/P01/Change_Manifest.md` (4 host files). No other drift observed in the paired Repomix. |
| P01 public source | `36f5def` (accepted); P01 tests 67/67 Python, 83/83 .NET remain the regression baseline. |
| Paired Repomix (private, not published) | Server 942 files, Client 192 files; secret scan clean (`appsettings.json` keys empty; Key Vault / user secrets used). |

## 3. Key finding: the v1 contract already models P02
The accepted `contracts/v1/assessment-v1.schema.json` already contains everything P02 needs, so **no schema version change is planned**:
- `planType` / `supplyType`: `owned`, `investor_owned`, `supplier_sub_rental`, `mixed`.
- Gates: `equipment_fit`, `maintenance`, `driver`, `site`, `supplier_commitment`, `return_readiness`.
- Reasons: `supplier_unconfirmed`, `driver_readiness_unconfirmed`, `site_clearance_unconfirmed`, `commercial_basis_unconfirmed`, `material_cost_missing`, `unsupported_supply_class`, `data_stale`, `source_unavailable`.
- Projections: `requirements`, `fleet`, `driver_site`, `supplier`, `commercial`.
- Economics: `costComponents` (`verified` / `assumed` / `missing`), `money` with currency and `taxBasis`, economics state `comparable` / `insufficient_evidence` / `unavailable`, nullable `economicPolicyVersion` (null disables ranking).
- `customerExposure` (`currentOutstanding`, `overdueOutstanding`) in the public result, computed by .NET, independent of feasibility.
Any gap found during implementation will be raised as a versioned change for approval, not made silently.

## 4. Source touch points (ERP, read-only)
| Dimension | ERP source (file-level) | Observation |
|---|---|---|
| Owned units | `Equipment` (`SourceType = Own`) | As P01. |
| Investor units | `Equipment` (`SourceType = Investor`, `SourceReferenceName` free text, `PayableMonthlyRate`), `EquipmentOwnershipShare` (`PartyType` Own/Investor, `SharePercentage`); `Investor` master has **no link** to equipment (name text only) | Investor units are physical fleet units (same availability checks as owned); the difference is the **cost basis** (owner payable) and classification. |
| Supplier fleet records | `Equipment` (`SourceType = Supplier`, `SourceSupplierId`) | A supplier vehicle registered as equipment. |
| Supplier sub-rentals | `SubRentalOrder` (`SupplierId`, `LinkedQuotationId` / `LinkedSalesOrderId` / `LinkedRentalOrderId` — at most one, `EquipmentCategoryId`, `Quantity`, `DriverIncluded`, dates, `Status` Draft…Cancelled, `RateBasis`, `UnitRate`, `TaxPercent`, `GrandTotal`, `PlateNumber` text) | **No equipment ID**: the same physical vehicle may also exist as a `SourceType = Supplier` equipment record → double-count risk (EL-T08). A sub-rental linked to the quote and another to its order may describe the same supply. |
| Other classes | `VehicleSourceType` `Sponsor`, `COSponsor`, `Muroor` | Not mapped by any approved rule → `unsupported_supply_class` (visible, never counted) until EL-D04 decides. |
| Driver / site readiness | `QuotationLine.WithDriver`, `WithCICPA`, `ShiftType`; `Driver` (`IsActive`, `LicenseExpiryDate`); `Mobilization.DriverId`; `EquipmentCertificate` (`ExpiryDate`, `CertificateType`) | No source establishes a future roster or site clearance → gates stay `pending`/`unknown` until EL-D03 approves rules. Workforce data minimised (EL-P03). |
| Customer price | `QuotationLine` `UnitRate`, `PricingBasis`, `DiscountAmount`, `TaxPercent`, `LineTotal` | Proposed price, per line. |
| Owner / supplier cost | `Equipment.PayableMonthlyRate` (what EasyLift pays the owner; ÷260 hourly convention in ERP handlers), `SubRentalOrder.UnitRate` × `RateBasis`, `TaxPercent`; `VendorBill` (`SubRentalOrderId`, amount, status) | Order commitment and its bill are stages of the same cost (no double sum). Transport/mobilization cost has no structured source → `missing`. |
| Currency / tax | `CompanySettings.Currency` (single, default AED); `TaxPercent` per line/order | No per-record currency → currency basis is company-level (EL-D05 to confirm); tax exclusive vs inclusive to confirm. |
| Customer exposure | `Invoice` (Confirmed, `DueDate`, `GrandTotal`), `PaymentReceived` (`InvoiceId` nullable = unallocated), `CreditNote` (`Status = Confirmed` and `IsApplied`) — logic of `GetCustomerOutstandingQuery` | Reproduces EL-S06: 10,000 − 3,000 − 1,000 = **6,000** outstanding and overdue; the 500 unallocated receipt shown separately. Overdue uses current UTC (EL-D06 to confirm the clock). |

## 5. Existing permissions relevant to field scope (EL-D09)
`Purchase.SubRentalOrders.View`, `Purchase.Suppliers.View`, `Purchase.Investors.View`, `Purchase.Sponsors.View`, `Operations.Equipment.View`, `Operations.Equipment.OwnershipShares`, `Operations.CertificatesExpiring.View`, `Finance.Invoices.View`, `Finance.CreditNotes.View`, `Finance.CustomerStatement.View`, `Finance.VendorBills.View`, `Sales.Customers.View`, `Sales.Quotations.View`, `Intelligence.QuotationPreview.View`.
**ERP finding (reported, not changed):** several ERP read endpoints are mapped to `"*"` (e.g. `Customers.GetOutstanding`, `Invoices.GetAll/GetById`, `SubRentalOrders.GetAll/GetById`, `Investors.GetAll`, `CreditNotes.GetAll`). The intelligence feature will **not** rely on those mappings; it applies its own field-scope checks.

**Proposed field-scope mapping (for approval under EL-D09):**
| Output element | Shown only with |
|---|---|
| Plan coverage and conditions (all plan types), reasons, next step | `Intelligence.QuotationPreview.View` + `Sales.Quotations.View` (as P01) |
| Supplier option detail (supplier name, sub-rental number, link) | + `Purchase.SubRentalOrders.View` |
| Investor/owner detail (party names, shares) | + `Purchase.Investors.View` (or omitted entirely) |
| Supply costs, owner payable, supplier rates, known-cost subtotals, comparison state | + `Finance.VendorBills.View` (proposal) |
| Customer exposure (current / overdue / unallocated) | + `Finance.CustomerStatement.View` |
| Links | only approved routes the user may open (as P01) |
Restricted facts are **removed before evaluation** (caller-scoped projection), so ranks, counts, ordering and reason text cannot reveal them (EL-P02, EL-T14). Alternative: one new intelligence permission per dimension (host change, needs approval).

## 6. Planned changes (intelligence-owned unless stated)
| Area | Change |
|---|---|
| Reader grants (DB) | Extend `easylift_intel_reader` with SELECT on the minimum new tables, **column-level where practical**: `SubRentalOrders`, `EquipmentOwnershipShares`, `Invoices`, `PaymentsReceived`, `CreditNotes`; and only if approved: `VendorBills`, `EquipmentCertificates`, `Drivers` (readiness columns only). Re-run the read-only proof and R2-D privilege check. **Needs approval before grants are applied.** |
| .NET read store | New snapshot reads for supply, commercial and exposure facts in the same read-only transaction; `Sponsor/COSponsor/Muroor` read as classification only. |
| Projection builder | Plans: owned, investor_owned, supplier_sub_rental, mixed (where approved); supplier dedup by sub-rental ID across quote/order links and against `SourceType = Supplier` equipment; gates for driver/site/supplier commitment; cost components with state; caller-scoped removal of restricted facts. |
| Evaluator (Python) | Mixed-plan coverage with the existing max-flow; supplier capacity per sub-rental; economics: sum verified components once, report missing by name, `comparable` only when basis matches and nothing material is missing; ranking only with a non-null approved economic policy. |
| .NET validator | Extend R4-B physical-unit check to supplier capacity; validate economics against sent components (no invented amounts, totals reproduce); exposure stays .NET-only. |
| Exposure | .NET computation equivalent to `GetCustomerOutstandingQuery` (decimal), separate from the evaluator. |
| React | Side-by-side plan comparison, coverage by interval (verified / conditional / unassigned), economics block, exposure block (each permission-gated), keyboard and narrow-view support, superseded-request handling (EL-T23). |
| Host (private clone) | None expected if existing permissions are approved for field scope; otherwise a PermissionCatalog addition (manifest). |
| Fixtures | TST supplier, sub-rentals (draft / confirmed / linked to both quote and order), supplier fleet record for the same vehicle, investor unit with shares, COSponsor unit, costs for EL-S05, invoices/receipts/credits for EL-S06 — on the disposable DB only. |

## 7. Ordered execution (P02 post §9) and tests
| Step | Work item | Primary tests |
|---|---|---|
| 1 | EL-W02-01 Entry review (this document), decisions request | — |
| 2 | EL-W02-02 Supply projections + reader grants + dedup | EL-T08 |
| 3 | EL-W02-03 Time and coverage (mixed plans, gates) | EL-T07, EL-T09, EL-T12 |
| 4 | EL-W02-04 Cost and exposure | EL-T10, EL-T11 |
| 5 | EL-W02-05 Permission and usable comparison | EL-T14, EL-T22, EL-T23 |
| 6 | EL-W02-06 Regression (P01 + P02), evidence, closure | all + P01 regression |

Independent oracles: EL-S01 (two units, mixed plan conditional), EL-S04 (dedup), EL-S05 (18,000 + missing transport vs 20,000 → no ranking), EL-S06 (6,000), EL-S07 (narrow vs broad role), EL-S08 (stale / unavailable / verified zero) — reproduced by hand-calculation and by test, not by the code under test.

## 8. Blockers and approved fallbacks (entry gate)
| Decision | Needed from | Fallback if not decided (from the decision register) | Effect on P02 |
|---|---|---|---|
| EL-D01 requirement, dates, site | Commercial, Operations | Labeled scenario with explicit inputs (as P01) | Can proceed |
| EL-D02 calendar | Operations | P01 rules (UAE, half-open, same-day handover) remain; unknown release ≠ verified | Can proceed |
| EL-D03 driver, site, certification, CICPA | Operations, site owner | Show facts and unresolved prerequisites; gates `pending`/`unknown` | Can proceed; no verified driver/site readiness |
| EL-D04 supplier commitment, capacity, Sponsor/COSponsor/Muroor | Procurement, Finance | Draft/historic/unmapped supply visible as candidates to verify; no double counting; unmapped classes `unsupported_supply_class` | Can proceed; supplier units at most **conditional** |
| EL-D05 currency, tax, cost attribution | Finance | Show source amounts / known-cost subtotal only; **withhold ranking** | Can proceed without ranking |
| EL-D06 outstanding, overdue, credits | Finance | Show permitted reconciled facts; no credit advice | Can proceed (facts only) |
| EL-D09 role and field scope | Product owner, access owner | **Deny or omit** affected outputs | Supplier detail, costs and exposure hidden until approved |
| **Reader grants** | Lead / environment owner | — | **Blocks steps 2–4 data reads** until approved |
| **Finance-approved examples** | Finance | Synthetic EL-S05/EL-S06 only | Real-data validation deferred |

The business questions are kept in the Customer Validation Queue: `docs/Customer_Validation_Queue/P02_Business_Questions.md` (index: `00_Consolidated_Customer_Agenda.md`).

## 9. Risks
Supplier interest is conditional capacity; duplicated equipment or sub-rental records can inflate availability; missing transport, currency or tax basis can change ranking; workforce data must stay minimal; restricted values must not leak through ordering, counts or text. Each is covered by a planned negative test.

## 10. Next action
Review of this plan and the decisions request. On approval of the **reader-grant scope** (§6) and the **field-scope proposal** (§5), start step 2 (EL-W02-02) with fixtures and the dedup test; other undecided items run on their documented fallbacks.
