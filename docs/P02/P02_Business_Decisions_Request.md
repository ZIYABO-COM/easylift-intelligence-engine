# P02 — Business decisions needed before the affected work (EL-D01–EL-D06, EL-D09)

**For:** Sahir (product owner), Operations, Procurement, Finance, EasyLift access owner — via the lead review.
**Why:** P02 compares owned, investor, supplier and mixed options and shows costs and customer exposure. The engine must never invent a confirmation, calculation or ranking, so these rules must be approved. Where no answer is given, the **fallback** in the last column is used (from the approved decision register).
Please answer with the option letter, or write your own rule.

## A. Supply options (EL-D04 — Procurement and Finance)
| # | Question | Options | Fallback if not decided |
|---|---|---|---|
| A1 | Which supply classes may appear as plans in P02? | a) Owned, Investor, Supplier sub-rental, Mixed · b) Owned and Supplier only · c) other | Owned + Investor + Supplier shown; Sponsor, C/O Sponsor, Muroor shown as **unsupported class** (visible, not counted) |
| A2 | Is an **Investor** unit (Equipment source = Investor) available to quote exactly like an owned unit (same availability rules), with only the cost being different? | a) Yes · b) No, it needs investor approval per job · c) other | Treated like owned for availability; cost from `PayableMonthlyRate` marked as owner payable |
| A3 | What proves a **supplier commitment** for a quotation? | a) Sub-rental order **Confirmed** (or later status) linked to this quotation or its order · b) Confirmed plus supplier rate not expired · c) other | Only a linked **Confirmed** sub-rental is a commitment, and it stays **conditional** until the supplier confirms the dates; Draft = candidate to verify |
| A4 | A supplier vehicle can exist both as an **Equipment record (source = Supplier)** and as a **Sub-rental order**. How do we know they are the same vehicle? | a) Same plate number · b) Same supplier + category + overlapping dates · c) never assume; Procurement links them · d) other | Never count both: the sub-rental is the capacity; a matching supplier equipment record is shown as evidence only |
| A5 | Sponsor / C/O Sponsor / Muroor units: may they be offered as supply? If yes, under which plan type? | a) No (not in P02) · b) Yes, like owned · c) Yes, like supplier · d) other | Not counted (`unsupported_supply_class`) |

## B. Readiness (EL-D03 — Operations and site owner)
| # | Question | Options | Fallback |
|---|---|---|---|
| B1 | When a quotation line says **With Driver**, what proves a driver is ready for the period? | a) An active driver with a valid licence for the period is assigned on the mobilization · b) Operations confirms manually · c) not assessed in P02 | Driver gate **pending** ("Operations must confirm a driver") — never verified |
| B2 | When a line says **With CICPA**, what proves site clearance? | a) A valid certificate record covering the period · b) Operations confirms · c) not assessed in P02 | Site gate **pending** — never verified |
| B3 | Does an **expiring equipment certificate** or **maintenance due date** inside the period block the unit? | a) Yes, blocks · b) Makes it conditional · c) Ignore in P02 | Conditional ("maintenance / certificate to confirm") |
| B4 | Does a **supplier unit with driver included** satisfy a With-Driver requirement? | a) Yes · b) Only if confirmed · c) other | Conditional until confirmed |

## C. Calendar (EL-D02 — Operations)
| # | Question | Options | Fallback |
|---|---|---|---|
| C1 | Keep the P01 rules for P02: UAE time, first and last rental day included, unit free again the day after the last day, same-day handover allowed, open-ended bookings block until a verified return, Draft orders block (provisional)? | a) Yes · b) Change (please state) | P01 rules kept |
| C2 | Any **buffer days** between jobs (transport, inspection)? | a) None · b) __ days · c) per category | None, but return readiness stays **conditional** unless verified |

## D. Costs and comparison (EL-D05 — Finance)
| # | Question | Options | Fallback |
|---|---|---|---|
| D1 | Currency: is **AED (company currency)** the only currency for P02 comparisons? | a) Yes · b) Other currencies exist (please give the conversion rule) | AED only; any other basis → comparison withheld |
| D2 | Are line rates and supplier rates **tax-exclusive**, with tax added from `TaxPercent`? | a) Exclusive · b) Inclusive · c) mixed | Amounts shown as recorded; comparison withheld if the basis differs |
| D3 | Which **cost components** count for an option? (e.g. supplier rate, owner payable for investor units, transport/mobilization, driver, fuel, Salik/Darb) | Please list the approved components | Only verified supplier / owner-payable amounts; everything else listed as **missing** |
| D4 | For owned units, is there an approved internal cost (depreciation, maintenance)? | a) No internal cost in P02 · b) Yes (formula) | No owned cost; owned option shown without a cost total |
| D5 | May the system say **"cheapest option"**? Under which conditions? | a) Never in P02 · b) Only when all approved components are verified for every option, same currency and tax basis · c) other | **Never** (no economic policy version → no ranking) |
| D6 | Period conversion (daily / weekly / monthly / hourly ÷260) for comparing different rate bases? | a) Use the ERP conventions (monthly ÷ 260 hourly; please confirm daily/weekly) · b) other | Different rate bases → comparison withheld |

## E. Customer exposure (EL-D06 — Finance)
| # | Question | Options | Fallback |
|---|---|---|---|
| E1 | Use the existing **Customer Statement** calculation (confirmed invoices − linked receipts − confirmed and applied credits; positive balances only)? | a) Yes · b) Change | Same as Customer Statement |
| E2 | **Overdue** = due date before **now (UTC)**? Or UAE date? Invoices without a due date? | a) Now UTC as today · b) UAE calendar date · c) other | As the Customer Statement (UTC); no due date = unclassified |
| E3 | Show **unallocated receipts** and **unapplied confirmed credits** separately? | a) Yes · b) No | Shown separately where permitted |
| E4 | Is any **credit advice** (e.g. "credit limit exceeded") wanted in P02? | a) No · b) Yes (please give the policy) | **No** credit advice; facts only |

## F. Who may see what (EL-D09 — product owner and access owner)
| # | Element | Proposed permission (existing EasyLift tick-boxes) | Fallback |
|---|---|---|---|
| F1 | Plans, coverage, conditions, next step | Rental Decision + Quotations View (as P01) | as proposed |
| F2 | Supplier name, sub-rental number and link | + Purchase → Sub-Rental Orders → View | hidden |
| F3 | Investor / owner names and shares | + Purchase → Investors → View | hidden |
| F4 | Costs, supplier rates, owner payable, cost comparison | + Finance → Vendor Bills → View (or a new "Intelligence costs" tick-box) | hidden |
| F5 | Customer exposure (outstanding / overdue / unallocated) | + Finance → Customer Statement → View | hidden |
| F6 | Should the HRUser starter role keep Quotations View (P00 note)? | owner decision | unchanged (ERP owner) |

## G. Data access (lead / environment owner)
| # | Question | Fallback |
|---|---|---|
| G1 | Approve extending the read-only `easylift_intel_reader` with SELECT on: `SubRentalOrders`, `EquipmentOwnershipShares`, `Invoices`, `PaymentsReceived`, `CreditNotes`; and, only if B/D answers need them, `VendorBills`, `EquipmentCertificates`, `Drivers` (readiness columns only)? Column-level grants where practical; same read-only proof and privilege check as P01. | Without approval the affected options/costs/exposure stay **source unavailable** |
| G2 | May synthetic TST fixtures for suppliers, investors, invoices, receipts and credits be added to the disposable test database? | Required for testing; no real data |
| G3 | Finance: can you provide **approved worked examples** (one cost comparison, one exposure case) for independent checking? | Synthetic EL-S05 / EL-S06 only |
