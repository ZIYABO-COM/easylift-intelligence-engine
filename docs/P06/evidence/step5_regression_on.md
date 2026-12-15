# P06 Step 5 regression - mode `on`

- **Run:** 2026-12-15 13:44:53 +05:30
- **API:** http://localhost:5160/api (disposable database `easylift_intel_test`); EL-T17 snapshot as `postgres` in a read-only session (`default_transaction_read_only=on`, `ON_ERROR_STOP`), 10 tables + write counters
- **Requests:** 10 repeated + 5 concurrent queue queries (admin, page 1), P01 / P02, P04 and P05 previews
- **Summary:** 22 passed, 0 failed

| ID | Check | Expected | Actual | Result |
|---|---|---|---|---|
| R0 | Existing ERP rental order API (GET /rental-orders/{id}) before | `200` | `200` | Pass |
| R1 | 10 repeated queue queries: every status | `200` | `200` | Pass |
| R2 | Repeated queries: number of different lists | `1` | `1` | Pass |
| R3 | The list contains TP6-RO-02 (verified gap) and not TP6-RO-01 | `True/False` | `True/False` | Pass |
| R4 | 5 concurrent queue queries: every status | `200` | `200` | Pass |
| R5 | Concurrent + repeated queries: number of different lists | `1` | `1` | Pass |
| R6 | P04 order performance preview TP4-RO-50 (same period) | `200` | `200` | Pass |
| R7 | P01 / P02 quotation preview TST-QT-0006 (same period) | `200` | `200` | Pass |
| R8 | P05 extension preview TP5-RO-01 (same period) | `200` | `200` | Pass |
| R9 | Existing ERP rental order API (GET /rental-orders/{id}) after | `200` | `200` | Pass |
| T17n | EL-T17 snapshot lines before / after | `11/11` | `11/11` | Pass |
| T17 | EL-T17 unchanged: RentalOrders (rows|checksum) | `57|e9134051ca1ddc9b4f237d5033dbcde2` | `57|e9134051ca1ddc9b4f237d5033dbcde2` | Pass |
| T17 | EL-T17 unchanged: RentalOrderLines (rows|checksum) | `54|cb355cf55c25c2da147750154bc4a045` | `54|cb355cf55c25c2da147750154bc4a045` | Pass |
| T17 | EL-T17 unchanged: Equipment (rows|checksum) | `51|a9bd28555cf4a633c99e0b4285047860` | `51|a9bd28555cf4a633c99e0b4285047860` | Pass |
| T17 | EL-T17 unchanged: Mobilizations (rows|checksum) | `27|9f79e8e19be9cf74b72144deacb5acb2` | `27|9f79e8e19be9cf74b72144deacb5acb2` | Pass |
| T17 | EL-T17 unchanged: SubRentalOrders (rows|checksum) | `7|32b27f9568e555737e592da71a662b9d` | `7|32b27f9568e555737e592da71a662b9d` | Pass |
| T17 | EL-T17 unchanged: Invoices (rows|checksum) | `19|dfda893149517eaf3ea0240873ca0efb` | `19|dfda893149517eaf3ea0240873ca0efb` | Pass |
| T17 | EL-T17 unchanged: InvoiceLines (rows|checksum) | `16|abaac302de20eca0031c00de8d183761` | `16|abaac302de20eca0031c00de8d183761` | Pass |
| T17 | EL-T17 unchanged: Customers (rows|checksum) | `7|fdf9743928ff8ff0f00b0c1b2b7ec9fe` | `7|fdf9743928ff8ff0f00b0c1b2b7ec9fe` | Pass |
| T17 | EL-T17 unchanged: Quotations (rows|checksum) | `45|1b8da0579ca6c416f743cd73f0c04471` | `45|1b8da0579ca6c416f743cd73f0c04471` | Pass |
| T17 | EL-T17 unchanged: QuotationLines (rows|checksum) | `46|04ef470e7b95e4c7e7daed2bf03fbe82` | `46|04ef470e7b95e4c7e7daed2bf03fbe82` | Pass |
| T17 | EL-T17 unchanged: db_write_counters (rows|checksum) | `2500|1387` | `2500|1387` | Pass |
