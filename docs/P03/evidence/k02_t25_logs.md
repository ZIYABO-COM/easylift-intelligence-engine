# P03 EL-K02 - EL-T25 logs and traces (success, denial, downstream failure)

- **Run:** 2026-12-07 14:59:33 UTC, API http://localhost:5160/api, disposable database easylift_intel_test; local engineering environment
- **Log lines read (written during this run only):** API 253, evaluator 5. The log files stay on the test PC; this report holds counts only.

| Id | Check | Expected | Actual | Result | Note |
|---|---|---|---|---|---|
| R1 | Statuses: success / denial / out of scope / bad request / evaluator down | 200/403/404/400/503 | 200/403/404/400/503 | Pass |  |
| C1 | Intelligence responses carry a correlation ID (200 / 404 / 400 / 503) | True | True | Pass |  |
| C2 | 403 comes from the ERP permission check before Intelligence code (no correlation ID by design) | False | False | Pass | ERP middleware response |
| L1 | API log has the correlation ID of the failure (503) | True | True | Pass |  |
| L2 | API log line for the failure names the error type | True | True | Pass |  |
| L3 | API log has the correlation ID of the success (200) | True | False | FAIL | EL-T25: correlation for success |
| L4 | API log has the correlation ID of the out-of-scope (404) / bad request (400) | True | False | FAIL | EL-T25: correlation for denial |
| L5 | Evaluator access log records the evaluate calls (path + status only) | True | True | Pass |  |
| S1 | Logs do not contain: admin password | 0 | 0 | Pass | API log 0, evaluator log 0 |
| S2 | Logs do not contain: test users' password | 0 | 0 | Pass | API log 0, evaluator log 0 |
| S3 | Logs do not contain: service token | 0 | 0 | Pass | API log 0, evaluator log 0 |
| S4 | Logs do not contain: admin bearer token | 0 | 0 | Pass | API log 0, evaluator log 0 |
| S5 | Logs do not contain: quote-only bearer token | 0 | 0 | Pass | API log 0, evaluator log 0 |
| S6 | Logs do not contain: viewer bearer token | 0 | 0 | Pass | API log 0, evaluator log 0 |
| S7 | Logs do not contain: request body | 0 | 0 | Pass | API log 0, evaluator log 0 |
| S8 | Logs do not contain: amount 18000 | 0 | 0 | Pass | API log 0, evaluator log 0 |
| S9 | Logs do not contain: amount 18,000 | 0 | 0 | Pass | API log 0, evaluator log 0 |
| S10 | Logs do not contain: amount 6000.00 | 0 | 0 | Pass | API log 0, evaluator log 0 |
| S11 | Logs do not contain: amount 6,000.00 | 0 | 0 | Pass | API log 0, evaluator log 0 |
| S12 | Logs do not contain: customer name | 0 | 0 | Pass | API log 0, evaluator log 0 |
| S13 | Logs do not contain: user e-mail domain | 0 | 0 | Pass | API log 0, evaluator log 0 |
