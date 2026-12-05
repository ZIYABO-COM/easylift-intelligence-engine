# P02 — Business Questions (Customer Validation Queue)

**Phase:** P02 — Complete Quotation Decision · **Origin:** `docs/P02/P02_Business_Decisions_Request.md` (moved here; original question IDs, sources and fallbacks preserved) · **Status:** open — for the consolidated customer discussion

Development continues on the documented fallbacks. A question blocks implementation only where no safe fallback satisfies the requirement.
Data-access approvals (former G1) are technical authorizations and are tracked in `docs/P02/Gap_Register.md`, not here.

## P02-A1 (EL-D04)

| Field | Value |
|---|---|
| Question ID / phase | P02-A1 / P02 |
| Business question | Which supply classes may appear as plans in P02 (Owned, Investor, Supplier sub-rental, Mixed; Sponsor, C/O Sponsor, Muroor)? |
| ERP observation | `VehicleSourceType` has Own, Supplier, Investor, Sponsor, COSponsor, Muroor; no approved mapping for the last three. |
| Responsible function | Procurement, Finance |
| Current approved fallback | Owned, Investor and Supplier shown; Sponsor, C/O Sponsor and Muroor shown as unsupported class (visible, not counted). |
| Impact | Fewer plan options until confirmed; no wrong capacity. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-A2 (EL-D04)

| Field | Value |
|---|---|
| Question ID / phase | P02-A2 / P02 |
| Business question | Is an Investor unit available to quote exactly like an owned unit (same availability rules), with only the cost being different? |
| ERP observation | Investor units are `Equipment` rows with `SourceType = Investor`; the `Investor` master is linked by name text only; shares in `EquipmentOwnershipShare`. |
| Responsible function | Procurement, Finance |
| Current approved fallback | Treated like owned for availability; cost from `PayableMonthlyRate` marked as owner payable. |
| Impact | Investor plan accuracy. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-A3 (EL-D04)

| Field | Value |
|---|---|
| Question ID / phase | P02-A3 / P02 |
| Business question | What proves a supplier commitment for a quotation? |
| ERP observation | `SubRentalOrder.Status` Draft → Confirmed → Mobilized …; linked by quotation, sales order or rental order ID. |
| Responsible function | Procurement |
| Current approved fallback | Only a linked Confirmed (or later) sub-rental is a commitment, and it stays conditional until dates are confirmed; Draft = candidate to verify. |
| Impact | Supplier units at most conditional. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-A4 (EL-D04)

| Field | Value |
|---|---|
| Question ID / phase | P02-A4 / P02 |
| Business question | How do we know an Equipment record with source = Supplier and a Sub-rental order are the same physical vehicle? |
| ERP observation | Sub-rental orders have no equipment ID, only `PlateNumber` text; supplier vehicles can also exist as `Equipment` with `SourceType = Supplier`. |
| Responsible function | Procurement |
| Current approved fallback | Never count both: the sub-rental is the capacity; a matching supplier equipment record is evidence only. |
| Impact | Prevents double counting (EL-T08); may under-count until confirmed. |
| Affects | Development (rule), Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-A5 (EL-D04)

| Field | Value |
|---|---|
| Question ID / phase | P02-A5 / P02 |
| Business question | May Sponsor / C/O Sponsor / Muroor units be offered as supply, and under which plan type? |
| ERP observation | Classes exist in `VehicleSourceType`; separate commercial rules noted in ERP comments for C/O Sponsor. |
| Responsible function | Procurement, Finance |
| Current approved fallback | Not counted (`unsupported_supply_class`). |
| Impact | Some fleet not offered in P02. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-A6 (EL-D04)

| Field | Value |
|---|---|
| Question ID / phase | P02-A6 / P02 |
| Business question | (a) Is a sub-rental's `RentalEndDate` the last day the vehicle is available (included) or the day it goes back? (b) May a sub-rental that is NOT linked to this quotation or its order (for example a general sub-rental for the same category) be offered as supply for this quotation? |
| ERP observation | `SubRentalOrder` has `RentalStartDate`, `RentalEndDate`, `ExpectedReturnDate`, `ActualReturnDate` with no documented meaning for the end day; the link to a quotation / sales order / rental order is optional. |
| Responsible function | Procurement |
| Current approved fallback | (a) For de-duplication, periods that touch are treated as the same supply (can only under-count); for coverage (Step 3), the shorter reading is used. (b) Only sub-rentals linked to the quotation or to a rental order created from it are used; unlinked sub-rentals are ignored. |
| Impact | Supplier capacity may be under-stated; never double-counted. |
| Affects | Development (rule), Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-B1 (EL-D03)

| Field | Value |
|---|---|
| Question ID / phase | P02-B1 / P02 |
| Business question | When a line says With Driver, what proves a driver is ready for the period? |
| ERP observation | `QuotationLine.WithDriver`; `Driver.IsActive`, `LicenseExpiryDate`; `Mobilization.DriverId`. No future roster source. |
| Responsible function | Operations |
| Current approved fallback | Driver gate pending — never verified. |
| Impact | Driver-required lines at most conditional. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-B2 (EL-D03)

| Field | Value |
|---|---|
| Question ID / phase | P02-B2 / P02 |
| Business question | When a line says With CICPA, what proves site clearance? |
| ERP observation | `QuotationLine.WithCICPA`; `EquipmentCertificate` records. |
| Responsible function | Operations, site owner |
| Current approved fallback | Site gate pending — never verified. |
| Impact | CICPA lines at most conditional. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-B3 (EL-D03)

| Field | Value |
|---|---|
| Question ID / phase | P02-B3 / P02 |
| Business question | Does an expiring equipment certificate or a maintenance due date inside the period block the unit? |
| ERP observation | `EquipmentCertificate.ExpiryDate`; `Equipment.NextMaintenanceDueDate`. |
| Responsible function | Operations |
| Current approved fallback | Conditional (maintenance / certificate to confirm). |
| Impact | Readiness accuracy. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-B4 (EL-D03)

| Field | Value |
|---|---|
| Question ID / phase | P02-B4 / P02 |
| Business question | Does a supplier unit with driver included satisfy a With-Driver requirement? |
| ERP observation | `SubRentalOrder.DriverIncluded`. |
| Responsible function | Operations, Procurement |
| Current approved fallback | Conditional until confirmed. |
| Impact | Mixed-plan accuracy. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-C1 (EL-D02)

| Field | Value |
|---|---|
| Question ID / phase | P02-C1 / P02 |
| Business question | Keep the P01 calendar rules (UAE time, first and last day included, free the day after, same-day handover, open-ended blocks until verified return, Draft blocks)? |
| ERP observation | Rules applied and accepted in P01. |
| Responsible function | Operations |
| Current approved fallback | P01 rules kept. |
| Impact | None while unchanged. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-C2 (EL-D02)

| Field | Value |
|---|---|
| Question ID / phase | P02-C2 / P02 |
| Business question | Any buffer days between jobs (transport, inspection)? |
| ERP observation | No buffer field in the ERP. |
| Responsible function | Operations |
| Current approved fallback | No buffer; return readiness conditional unless verified. |
| Impact | Possible optimistic edge dates (always conditional). |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-D1 (EL-D05)

| Field | Value |
|---|---|
| Question ID / phase | P02-D1 / P02 |
| Business question | Is AED (company currency) the only currency for comparisons? |
| ERP observation | `CompanySettings.Currency` (single, default AED); no per-record currency. |
| Responsible function | Finance |
| Current approved fallback | AED only; any other basis → comparison withheld. |
| Impact | Comparison availability. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-D2 (EL-D05)

| Field | Value |
|---|---|
| Question ID / phase | P02-D2 / P02 |
| Business question | Are line and supplier rates tax-exclusive, with tax added from `TaxPercent`? |
| ERP observation | `TaxPercent` on quotation lines and sub-rental orders. |
| Responsible function | Finance |
| Current approved fallback | Amounts shown as recorded; comparison withheld if the basis differs. |
| Impact | Cost comparison. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-D3 (EL-D05)

| Field | Value |
|---|---|
| Question ID / phase | P02-D3 / P02 |
| Business question | Which cost components count for an option (supplier rate, owner payable, transport, driver, fuel, Salik/Darb …)? |
| ERP observation | Structured sources only for supplier rate, owner payable, vendor bills; transport has no source. |
| Responsible function | Finance |
| Current approved fallback | Only verified supplier / owner-payable amounts; everything else listed as missing. |
| Impact | No complete cost; no ranking. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-D4 (EL-D05)

| Field | Value |
|---|---|
| Question ID / phase | P02-D4 / P02 |
| Business question | Is there an approved internal cost for owned units (depreciation, maintenance)? |
| ERP observation | `PurchaseCost` exists; no approved formula. |
| Responsible function | Finance |
| Current approved fallback | No owned cost; owned option without a cost total. |
| Impact | Owned vs other comparison not possible. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-D5 (EL-D05)

| Field | Value |
|---|---|
| Question ID / phase | P02-D5 / P02 |
| Business question | May the system say "cheapest option"? Under which conditions? |
| ERP observation | No economic policy version exists. |
| Responsible function | Finance, product owner |
| Current approved fallback | Never (no economic policy → no ranking). |
| Impact | No recommendation by cost. |
| Affects | Business acceptance, Production release |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-D6 (EL-D05)

| Field | Value |
|---|---|
| Question ID / phase | P02-D6 / P02 |
| Business question | Period conversion for different rate bases (daily / weekly / monthly / hourly ÷ 260)? |
| ERP observation | ERP handlers use monthly ÷ 260 hourly; other conversions not general. |
| Responsible function | Finance |
| Current approved fallback | Different rate bases → comparison withheld. |
| Impact | Comparison availability. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-D7 (EL-D05)

| Field | Value |
|---|---|
| Question ID / phase | P02-D7 / P02 (raised in the Step 4 review §4) |
| Business question | Is a confirmed supplier sub-rental payable for its full booked period even if fewer days are used? How do several related sub-rental records (one linked to the quotation, one to its order, revisions) affect the payable obligation? |
| ERP observation | `SubRentalOrder` has `RateBasis`, `UnitRate`, `Quantity`, `TaxPercent`, dates and optional quotation / sales-order / rental-order links; no payable schedule per day; vendor bills are separate. |
| Responsible function | Finance, Procurement |
| Current approved fallback | Derived amount = recorded daily rate × committed units × booked days inside the period, counted once per vehicle and only if the option uses that supply; shown as "known amount so far", never as complete contractual cost, confirmed payable or profitability; no ranking. |
| Impact | Supplier amounts may differ from the final payable. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-E1 (EL-D06)

| Field | Value |
|---|---|
| Question ID / phase | P02-E1 / P02 |
| Business question | Use the Customer Statement calculation (confirmed invoices − linked receipts − confirmed and applied credits; positive balances)? |
| ERP observation | `GetCustomerOutstandingQuery` implements exactly this. |
| Responsible function | Finance |
| Current approved fallback | Same as Customer Statement. |
| Impact | Exposure correctness. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-E2 (EL-D06)

| Field | Value |
|---|---|
| Question ID / phase | P02-E2 / P02 |
| Business question | Overdue = due date before now (UTC) or UAE calendar date? Invoices without a due date? |
| ERP observation | Existing query uses `DateTime.UtcNow`; null due date is not overdue. |
| Responsible function | Finance |
| Current approved fallback | As the Customer Statement (UTC); no due date = unclassified. |
| Impact | Overdue amount on boundary days. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-E3 (EL-D06)

| Field | Value |
|---|---|
| Question ID / phase | P02-E3 / P02 |
| Business question | Show unallocated receipts and unapplied confirmed credits separately? |
| ERP observation | `PaymentReceived.InvoiceId` nullable; `CreditNote.IsApplied`. |
| Responsible function | Finance |
| Current approved fallback | Shown separately where permitted. |
| Impact | Exposure presentation. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-E4 (EL-D06)

| Field | Value |
|---|---|
| Question ID / phase | P02-E4 / P02 |
| Business question | Is any credit advice (e.g. credit limit exceeded) wanted? |
| ERP observation | No credit-limit field on `Customer`. |
| Responsible function | Finance |
| Current approved fallback | No credit advice; facts only. |
| Impact | No credit recommendation. |
| Affects | Business acceptance, Production release |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-F1 (EL-D09)

| Field | Value |
|---|---|
| Question ID / phase | P02-F1 / P02 |
| Business question | Who may see plans, coverage, conditions and next step? |
| ERP observation | P01: Rental Decision + Quotations View. |
| Responsible function | Product owner, access owner |
| Current approved fallback | As P01. |
| Impact | None. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-F2 (EL-D09)

| Field | Value |
|---|---|
| Question ID / phase | P02-F2 / P02 |
| Business question | Who may see supplier name, sub-rental number and link? |
| ERP observation | Existing permission Purchase → Sub-Rental Orders → View; ERP read endpoints are `"*"` (finding). |
| Responsible function | Product owner, access owner |
| Current approved fallback | Hidden until the mapping is validated. |
| Impact | Supplier detail not shown. |
| Affects | Business acceptance, Production release |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-F3 (EL-D09)

| Field | Value |
|---|---|
| Question ID / phase | P02-F3 / P02 |
| Business question | Who may see investor / owner names and shares? |
| ERP observation | Purchase → Investors → View; Operations → Equipment → Ownership shares. |
| Responsible function | Product owner, access owner |
| Current approved fallback | Omitted until validated. |
| Impact | Investor detail not shown. |
| Affects | Business acceptance, Production release |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-F4 (EL-D09)

| Field | Value |
|---|---|
| Question ID / phase | P02-F4 / P02 |
| Business question | Who may see costs, supplier rates, owner payable and cost comparison? |
| ERP observation | Proposal: Finance → Vendor Bills → View (or a new intelligence permission — needs approval). |
| Responsible function | Product owner, access owner, Finance |
| Current approved fallback | Withheld until validated. |
| Impact | Costs not shown. |
| Affects | Business acceptance, Production release |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-F5 (EL-D09)

| Field | Value |
|---|---|
| Question ID / phase | P02-F5 / P02 |
| Business question | Who may see customer exposure (outstanding / overdue / unallocated)? |
| ERP observation | Finance → Customer Statement → View; `Customers.GetOutstanding` is `"*"` in the ERP (finding). |
| Responsible function | Product owner, access owner, Finance |
| Current approved fallback | Withheld until validated. |
| Impact | Exposure not shown. |
| Affects | Business acceptance, Production release |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-F6 (EL-D09)

| Field | Value |
|---|---|
| Question ID / phase | P02-F6 / P02 |
| Business question | Should the HRUser starter role keep Quotations View (P00 note)? |
| ERP observation | HRUser starter role has Sales.Quotations.View ticked. |
| Responsible function | Product owner, access owner |
| Current approved fallback | Unchanged (ERP owner). |
| Impact | Possible over-broad access in ERP. |
| Affects | Production release |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P02-G2 (—)

| Field | Value |
|---|---|
| Question ID / phase | P02-G2 / P02 |
| Business question | May synthetic TST fixtures for suppliers, investors, invoices, receipts and credits be added to the disposable test database? |
| ERP observation | Disposable `easylift_intel_test` only. |
| Responsible function | Lead, test-environment owner |
| Current approved fallback | Authorized by the Step 1 review for the isolated test database. |
| Impact | Required for tests. |
| Affects | Development — **answered** (see disposition) |
| Customer response | Lead review, P02 Step 1 |
| Final disposition | Answered by the P02 Step 1 review (2026-12-05): synthetic TST data in the disposable database only. |

## P02-G3 (—)

| Field | Value |
|---|---|
| Question ID / phase | P02-G3 / P02 |
| Business question | Can Finance provide approved worked examples (one cost comparison, one exposure case) for independent checking? |
| ERP observation | Synthetic EL-S05 / EL-S06 exist. |
| Responsible function | Finance |
| Current approved fallback | Synthetic EL-S05 / EL-S06 only. |
| Impact | Real-data validation deferred. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |
