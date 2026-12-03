# P01 Step 6 regression - mode `on`

- **Run:** 2026-12-03 18:32:17 +05:30
- **API:** http://localhost:5160/api (disposable database `easylift_intel_test`); snapshot as `easylift_intel_reader` (read-only)
- **Requests:** 20 repeated + 10 concurrent previews of TST-QT-0001, plus no-dates, stale-revision, TST-QT-0005, invalid-body, unknown-quotation and invalid-dates cases
- **Summary:** 20 passed, 0 failed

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
| T17 | EL-T17 unchanged: Quotations (rows|checksum) | `5|215ea669c4cbd89062a89eaedaddebb8` | `5|215ea669c4cbd89062a89eaedaddebb8` | Pass |
| T17 | EL-T17 unchanged: QuotationLines (rows|checksum) | `6|d64e46aa9896e5c251979db80f1a2510` | `6|d64e46aa9896e5c251979db80f1a2510` | Pass |
| T17 | EL-T17 unchanged: Equipment (rows|checksum) | `7|1310eb10ce9a0cfbaa14d3880a4bd7e7` | `7|1310eb10ce9a0cfbaa14d3880a4bd7e7` | Pass |
| T17 | EL-T17 unchanged: RentalOrders (rows|checksum) | `3|622fccf3d24a1010d1cb582bd5b62a9e` | `3|622fccf3d24a1010d1cb582bd5b62a9e` | Pass |
| T17 | EL-T17 unchanged: RentalOrderLines (rows|checksum) | `3|51de5ecebe8b5bfe014df7c27a18b00c` | `3|51de5ecebe8b5bfe014df7c27a18b00c` | Pass |
| T17 | EL-T17 unchanged: Mobilizations (rows|checksum) | `1|8112bd708983983f2af403cbcce8aecc` | `1|8112bd708983983f2af403cbcce8aecc` | Pass |
| T17 | EL-T17 unchanged: db_write_counters (rows|checksum) | `1147|232` | `1147|232` | Pass |
