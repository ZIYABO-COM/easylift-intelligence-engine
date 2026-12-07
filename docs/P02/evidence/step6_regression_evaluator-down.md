# P01 Step 6 regression - mode `evaluator-down`

- **Run:** 2026-12-07 12:06:47 +05:30
- **API:** http://localhost:5160/api (disposable database `easylift_intel_test`); snapshot as `easylift_intel_reader` (read-only)
- **Requests:** 20 repeated + 10 concurrent previews of TST-QT-0001
- **Summary:** 4 passed, 0 failed

| ID | Check | Expected | Actual | Result |
|---|---|---|---|---|
| R0 | Existing ERP quotation API (GET /quotations/{id}) before | `200` | `200` | Pass |
| R1 | 20 repeated previews TST-QT-0001 (10-20 Jan 2027): every status | `503` | `503` | Pass |
| R4 | 10 concurrent previews: every status | `503` | `503` | Pass |
| R9 | Existing ERP quotation API (GET /quotations/{id}) after | `200` | `200` | Pass |
