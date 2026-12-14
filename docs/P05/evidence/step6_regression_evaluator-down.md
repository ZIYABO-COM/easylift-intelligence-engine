# P05 Step 6 regression - mode `evaluator-down`

- **Run:** 2026-12-14 18:16:57 +05:30
- **API:** http://localhost:5160/api (disposable database `easylift_intel_test`); EL-T17 snapshot as `postgres` in a read-only session (`default_transaction_read_only=on`, `ON_ERROR_STOP`), 10 tables + write counters
- **Requests:** 20 repeated + 10 concurrent extension previews of TP5-RO-01
- **Summary:** 16 passed, 0 failed

| ID | Check | Expected | Actual | Result |
|---|---|---|---|---|
| R0 | Existing ERP rental order API (GET /rental-orders/{id}) before | `200` | `200` | Pass |
| R1 | 20 repeated previews TP5-RO-01 (15 Feb 2027): every status | `503` | `503` | Pass |
| R4 | 10 concurrent previews: every status | `503` | `503` | Pass |
| R13 | Existing ERP rental order API (GET /rental-orders/{id}) after | `200` | `200` | Pass |
| T17n | EL-T17 snapshot lines before / after | `11/11` | `11/11` | Pass |
| T17 | EL-T17 unchanged: RentalOrders (rows|checksum) | `53|a985a54afc15b915e69d0e09dbf94d5b` | `53|a985a54afc15b915e69d0e09dbf94d5b` | Pass |
| T17 | EL-T17 unchanged: RentalOrderLines (rows|checksum) | `52|3d895396797a562dde575610097bd193` | `52|3d895396797a562dde575610097bd193` | Pass |
| T17 | EL-T17 unchanged: Equipment (rows|checksum) | `49|118de701c1cab65a22c26df86f5a5998` | `49|118de701c1cab65a22c26df86f5a5998` | Pass |
| T17 | EL-T17 unchanged: Mobilizations (rows|checksum) | `25|a73866fd2adc1a858e1c631b7b7f67de` | `25|a73866fd2adc1a858e1c631b7b7f67de` | Pass |
| T17 | EL-T17 unchanged: SubRentalOrders (rows|checksum) | `7|32b27f9568e555737e592da71a662b9d` | `7|32b27f9568e555737e592da71a662b9d` | Pass |
| T17 | EL-T17 unchanged: Invoices (rows|checksum) | `18|0d2f4b193a214e18ab7f0a5a6f894f08` | `18|0d2f4b193a214e18ab7f0a5a6f894f08` | Pass |
| T17 | EL-T17 unchanged: InvoiceLines (rows|checksum) | `15|8fce8672c71f1b9ee7cde5574d9d8ee8` | `15|8fce8672c71f1b9ee7cde5574d9d8ee8` | Pass |
| T17 | EL-T17 unchanged: Customers (rows|checksum) | `6|361ad7e0f60f2b360b7575f3ae38d862` | `6|361ad7e0f60f2b360b7575f3ae38d862` | Pass |
| T17 | EL-T17 unchanged: Quotations (rows|checksum) | `9|f54470fe6a88968f447a4df4ec0ad025` | `9|f54470fe6a88968f447a4df4ec0ad025` | Pass |
| T17 | EL-T17 unchanged: QuotationLines (rows|checksum) | `10|299867f0c41fd2629321bfb48050bdff` | `10|299867f0c41fd2629321bfb48050bdff` | Pass |
| T17 | EL-T17 unchanged: db_write_counters (rows|checksum) | `2349|1333` | `2349|1333` | Pass |
