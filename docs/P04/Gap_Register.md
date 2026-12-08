# P04 Gap Register (technical)

Technical findings and nonblocking improvements for P04 (Active Rental Performance). Business questions stay in `docs/Customer_Validation_Queue/P04_Business_Questions.md`. Items deferred to after P06: `docs/Post_P06_Deferred_Validation/P04_P06_Deferred_Items.md`.

| ID | Step | Item | Owner | Status |
|---|---|---|---|---|
| G-P04-01 | Step 2(a) review | The §3a line-copy proof (same `SortOrder`, `Quantity`, `UnitRate`, `TaxPercent`, exactly one copy) is an engineering fallback, not customer-approved and not universally reliable (a draft edited before confirmation, or two identical lines, defeat it → `reconciliation_required`). Results carry limitation `alternate_coverage_fallback` | Finance (P04-A2) | Open — business question P04-A2 stays open |
| G-P04-02 | Step 2(a) review | `not_due` could be read as a customer-approved billing schedule. Renamed to `period_open` (reason `period_not_ended`, next check `await_period_end`) and limitation `billing_schedule_unconfirmed` added on every result | Developer | **Fixed in Step 2b** (contract, schema, examples, builder tests) |
| G-P04-03 | Step 2b | ERP `InvoiceLine` has no order-line or unit ID, so same-unit coverage can only be inferred from the typed line copy. A real link would remove G-P04-01 | ERP owner (Mubashira) | Nonblocking — suggestion for the integration checklist; no ERP change in P04 |
| G-P04-04 | Step 2b | `CreateInvoiceFromRentalOrder` has no duplicate guard; two invoices for the same order and period are reported as `reconciliation_required` (`overlapping_coverage`) and are not prevented | ERP owner | Nonblocking — reported only |
| G-P04-05 | Step 2b | No order term history (orders editable only in Draft); results are based on `current_known_terms` with limitation `historical_terms_unavailable` | Product owner (EL-D08) | Nonblocking — fallback in place |
| G-P04-06 | Step 2b | Only Daily / Weekly / Monthly are assessable; Hourly, Trip, Fixed, Custom are `not_assessable` (`rate_basis_unsupported`) until a period-allocation basis is approved | Product owner (EL-D07) | Nonblocking — fallback in place |
| G-P04-07 | Step 3 (planned) | The .NET evaluation validator must also check: every `covered_alternate` result carries `alternate_coverage_fallback`; no `period_open` segment is ended; no `verified_gap` without complete reads | Developer | Planned for EL-W04-03 |
