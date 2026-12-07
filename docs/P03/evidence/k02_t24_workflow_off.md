# P03 EL-K02 - EL-T24 native workflow regression - mode `off`

- **Run:** 2026-12-07 14:49:37 UTC, API http://localhost:5160/api, disposable database easylift_intel_test
- **Isolated fixture:** TST-QT-0101 (`18_test_fixture_workflow_quotes.sql`); rental order created: yes
- **Compared with:** expected ERP behaviour (this run is the baseline)
- **Summary:** 15 passed, 0 failed

| Id | Step | Expected | Actual | Result |
|---|---|---|---|---|
| W0 | Intelligence preview state (differs by design) | 404 | 404 | Pass |
| W1 | Admin opens the quotation (detail) | 200 | 200 | Pass |
| W1s | Quotation status before the workflow | 0 or Draft | Draft | Pass |
| W2 | Intelligence-only user submits for sales review | 403 | 403 | Pass |
| W3 | Admin submits for sales review | 200 | 200 | Pass |
| W4 | Quote-only user sales-approves | 403 | 403 | Pass |
| W5 | Admin sales-approves | 200 | 200 | Pass |
| W6 | Quote-only user final-approves | 403 | 403 | Pass |
| W7 | Admin final-approves | 200 | 200 | Pass |
| W8 | Intelligence-only user converts to a rental order | 403 | 403 | Pass |
| W9 | Admin converts to a rental order | 200 | 200 | Pass |
| W10 | Admin converts the same quotation again (must be refused) | 400 | 400 | Pass |
| W11 | Admin opens the new rental order (detail) | 200 | 200 | Pass |
| W12 | Quote-only user opens the new rental order (ERP map: RentalOrders.GetById = any signed-in user) | 200 | 200 | Pass |
| W13 | Quotation status after conversion | 6 or Converted | Converted | Pass |
