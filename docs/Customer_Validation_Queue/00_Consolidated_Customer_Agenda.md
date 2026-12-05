# Consolidated Customer Agenda — outstanding business questions (all phases)

**Purpose:** one index of business clarifications for the planned consolidated customer discussion. Development continues on the documented conservative fallbacks; a question blocks work only where no safe fallback satisfies the requirement. Technical defects and gaps are **not** listed here (see each phase's `Gap_Register.md`).

**How to use:** answer in the phase file (Customer response / Final disposition), then update the Status column here. Duplicates are merged under the first ID.

| ID | Phase | Topic | Responsible function | Affects | Status |
|---|---|---|---|---|---|
| P01-Q1 | P01 | Which EasyLift roles should get the "Rental Decision (quotation previe | Product owner, access owner | Business acceptance, Production release | Open |
| P01-Q2 | P01 | Confirm the P00 business-rule decisions 1–12 and S1–S6 used in P01 (te | Product owner (Sahir) | Business acceptance | Open |
| P01-Q3 | P01 | Rate limiting for the preview in staging/production: approve the recom | Product owner, Operations | Production release | Open |
| P01-Q4 | P01 | Allow allocation for a future window when no order overlaps (today the | ERP owner | Business acceptance | Open |
| P01-Q5 | P01 | Encourage or require a Planned Return date on rental orders (open-ende | ERP owner, Operations | Business acceptance | Open |
| P01-Q6 | P01 | Make sure staff complete the "set to Available" step after a return | ERP owner, Operations | Business acceptance | Open |
| P01-Q7 | P01 | Give price, cost and profit their own permissions on existing screens  | ERP owner, Finance | Production release | Open |
| P02-A1 | P02 | Supply classes in plans | Procurement, Finance | Business acceptance | Open |
| P02-A2 | P02 | Investor unit = owned for availability? | Procurement, Finance | Business acceptance | Open |
| P02-A3 | P02 | What proves supplier commitment | Procurement | Business acceptance | Open |
| P02-A4 | P02 | Same vehicle: supplier equipment vs sub-rental | Procurement | Development (rule), Business acceptance | Open |
| P02-A5 | P02 | Sponsor / C/O Sponsor / Muroor as supply | Procurement, Finance | Business acceptance | Open |
| P02-A6 | P02 | Sub-rental end day meaning; unlinked sub-rentals as supply | Procurement | Development (rule), Business acceptance | Open |
| P02-B1 | P02 | Driver readiness evidence | Operations | Business acceptance | Open |
| P02-B2 | P02 | CICPA / site clearance evidence | Operations, site owner | Business acceptance | Open |
| P02-B3 | P02 | Certificate / maintenance inside period | Operations | Business acceptance | Open |
| P02-B4 | P02 | Supplier driver satisfies With-Driver | Operations, Procurement | Business acceptance | Open |
| P02-C1 | P02 | Keep P01 calendar rules | Operations | Business acceptance | Open |
| P02-C2 | P02 | Buffer days between jobs | Operations | Business acceptance | Open |
| P02-D1 | P02 | Currency basis (AED only?) | Finance | Business acceptance | Open |
| P02-D2 | P02 | Tax-exclusive rates? | Finance | Business acceptance | Open |
| P02-D3 | P02 | Approved cost components | Finance | Business acceptance | Open |
| P02-D4 | P02 | Internal cost of owned units | Finance | Business acceptance | Open |
| P02-D5 | P02 | "Cheapest option" ranking policy | Finance, product owner | Business acceptance, Production release | Open |
| P02-D6 | P02 | Rate-basis conversions | Finance | Business acceptance | Open |
| P02-D7 | P02 | Supplier payable for the full booked period; effect of related sub-rental records | Finance, Procurement | Business acceptance | Open |
| P02-E1 | P02 | Exposure = Customer Statement logic | Finance | Business acceptance | Open |
| P02-E2 | P02 | Overdue clock and null due dates | Finance | Business acceptance | Open |
| P02-E3 | P02 | Unallocated receipts / unapplied credits shown separately | Finance | Business acceptance | Open |
| P02-E4 | P02 | Credit advice wanted? | Finance | Business acceptance, Production release | Open |
| P02-F1 | P02 | Who sees plans and coverage | Product owner, access owner | Business acceptance | Open |
| P02-F2 | P02 | Who sees supplier identity / sub-rental | Product owner, access owner | Business acceptance, Production release | Open |
| P02-F3 | P02 | Who sees investor ownership | Product owner, access owner | Business acceptance, Production release | Open |
| P02-F4 | P02 | Who sees costs and comparison | Product owner, access owner, Finance | Business acceptance, Production release | Open |
| P02-F5 | P02 | Who sees customer exposure | Product owner, access owner, Finance | Business acceptance, Production release | Open |
| P02-F6 | P02 | HRUser role keeps Quotations View? | Product owner, access owner | Production release | Open |
| P02-G3 | P02 | Finance worked examples | Finance | Business acceptance | Open |
| P02-G2 | P02 | TST fixtures for suppliers, investors, finance records | Lead, test-environment owner | Development | Answered (Step 1 review) |

## Suggested grouping for the discussion

| Session | Questions |
|---|---|
| Product owner and access owner | P01-Q1, P01-Q2, P01-Q7, P02-F1–F6 |
| Operations / site | P01-Q5, P01-Q6, P02-B1–B4, P02-C1, P02-C2 |
| Procurement | P02-A1–A6 |
| Finance | P02-D1–D7, P02-E1–E4, P02-G3 |
| Release scope | P01-Q3, P01-Q4 |

Later phases add `P03_Business_Questions.md`, `P04_…` and new rows here.
