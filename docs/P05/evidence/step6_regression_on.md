# P05 Step 6 regression - mode `on`

- **Run:** 2026-12-14 18:13:25 +05:30
- **API:** http://localhost:5160/api (disposable database `easylift_intel_test`); EL-T17 snapshot as `postgres` in a read-only session (`default_transaction_read_only=on`, `ON_ERROR_STOP`), 10 tables + write counters
- **Requests:** 20 repeated + 10 concurrent extension previews of TP5-RO-01, every oracle order, shorter day, stale / invalid / unknown cases, P04 and quotation previews
- **Summary:** 26 passed, 0 failed

| ID | Check | Expected | Actual | Result |
|---|---|---|---|---|
| R0 | Existing ERP rental order API (GET /rental-orders/{id}) before | `200` | `200` | Pass |
| R1 | 20 repeated previews TP5-RO-01 (15 Feb 2027): every status | `200` | `200` | Pass |
| R2 | Repeated previews: number of different decisions | `1` | `1` | Pass |
| R3 | Decision (EL-S11) | `conflict_confirmed;conflict_confirmed/2027-02-10-2027-02-16;2027-02-09;TP5-U01R;order+order_line+unit+other_order_line+unit` | `conflict_confirmed;conflict_confirmed/2027-02-10-2027-02-16;2027-02-09;TP5-U01R;order+order_line+unit+other_order_line+unit` | Pass |
| R4 | 10 concurrent previews: every status | `200` | `200` | Pass |
| R5 | Concurrent + repeated previews: number of different decisions | `1` | `1` | Pass |
| R6 | Every oracle order (C01 - C15) previewed once: every status | `200` | `200` | Pass |
| R7 | Shorter day 9 Feb on TP5-RO-01 | `no_conflict_found` | `no_conflict_found` | Pass |
| R8 | Stale stamp | `409` | `409` | Pass |
| R9 | Invalid request body | `400` | `400` | Pass |
| R10 | Unknown order | `404` | `404` | Pass |
| R11 | P04 order performance preview TP4-RO-50 (regression, same period) | `200` | `200` | Pass |
| R12 | P01 / P02 quotation preview TST-QT-0006 (regression, same period) | `200` | `200` | Pass |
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
