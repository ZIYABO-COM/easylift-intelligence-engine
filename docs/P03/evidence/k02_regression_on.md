# P01 Step 6 regression - mode `on`

- **Run:** 2026-12-07 20:53:42 +05:30
- **API:** http://localhost:5160/api (disposable database `easylift_intel_test`); EL-T17 snapshot as `postgres` in a read-only session (`default_transaction_read_only=on`, `ON_ERROR_STOP`)
- **Requests:** 20 repeated + 10 concurrent previews of TST-QT-0001, plus no-dates, stale-revision, TST-QT-0005, invalid-body, unknown-quotation and invalid-dates cases
- **Summary:** 21 passed, 0 failed

| ID | Check | Expected | Actual | Result |
|---|---|---|---|---|
| R0 | Existing ERP quotation API (GET /quotations/{id}) before | `200` | `200` | Pass |
| R1 | 20 repeated previews TST-QT-0001 (10-20 Jan 2027): every status | `200` | `200` | Pass |
| R2 | Repeated previews: number of different decisions | `1` | `1` | Pass |
| R3 | Decision | `assessed;conditional` | `assessed;conditional` | Pass |
| R4 | 10 concurrent previews: every status | `200` | `200` | Pass |
| R5 | Concurrent + repeated previews: number of different decisions | `1` | `1` | Pass |
| R6 | No dates (EL-T06): status / plan state | `200/insufficient_evidence` | `200/insufficient_evidence` | Pass |
| R7 | Stale expected revision (EL-T05) | `409` | `409` | Pass |
| R8 | TST-QT-0005 (no unit selected): status / plan state | `200/insufficient_evidence` | `200/insufficient_evidence` | Pass |
| R10 | Invalid request body | `400` | `400` | Pass |
| R11 | Unknown quotation | `404` | `404` | Pass |
| R12 | Invalid dates (end before start) | `400` | `400` | Pass |
| R9 | Existing ERP quotation API (GET /quotations/{id}) after | `200` | `200` | Pass |
| T17n | EL-T17 snapshot lines before / after | `7/7` | `7/7` | Pass |
| T17 | EL-T17 unchanged: Quotations (rows|checksum) | `9|f54470fe6a88968f447a4df4ec0ad025` | `9|f54470fe6a88968f447a4df4ec0ad025` | Pass |
| T17 | EL-T17 unchanged: QuotationLines (rows|checksum) | `10|299867f0c41fd2629321bfb48050bdff` | `10|299867f0c41fd2629321bfb48050bdff` | Pass |
| T17 | EL-T17 unchanged: Equipment (rows|checksum) | `13|39d1148f868665b5d3c7cdddcbd68310` | `13|39d1148f868665b5d3c7cdddcbd68310` | Pass |
| T17 | EL-T17 unchanged: RentalOrders (rows|checksum) | `8|8b0b2a3ba6f521ae189e5957dcc3de37` | `8|8b0b2a3ba6f521ae189e5957dcc3de37` | Pass |
| T17 | EL-T17 unchanged: RentalOrderLines (rows|checksum) | `7|983b8e4b76268b2770bf3282e215b9e8` | `7|983b8e4b76268b2770bf3282e215b9e8` | Pass |
| T17 | EL-T17 unchanged: Mobilizations (rows|checksum) | `1|8112bd708983983f2af403cbcce8aecc` | `1|8112bd708983983f2af403cbcce8aecc` | Pass |
| T17 | EL-T17 unchanged: db_write_counters (rows|checksum) | `1460|587` | `1460|587` | Pass |
