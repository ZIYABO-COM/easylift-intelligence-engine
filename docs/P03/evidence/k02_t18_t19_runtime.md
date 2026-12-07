# P03 EL-K02 - EL-T18 private identity / network path and EL-T19 input bounds (runtime)

Run: 2026-12-07 12:16:29 UTC, API http://localhost:5160/api, evaluator http://127.0.0.1:8090, disposable database easylift_intel_test. Local engineering environment only (not staging).

| Id | Check | Expected | Actual | Result | Note |
|---|---|---|---|---|---|
| V1 | Evaluator health | 200 | 200 | Pass |  |
| V2 | Evaluate without a token | 401 | 401 | Pass |  |
| V3 | Evaluate with a wrong token | 401 | 401 | Pass |  |
| V4 | Real token sent as Authorization: Bearer (wrong header) | 401 | 401 | Pass |  |
| V5 | Evaluate with the right token | 200 | 200 | Pass | contract example 03_internal_input.json |
| V6 | Evaluator listens on loopback only (Get-NetTCPConnection and netstat) | True | True | Pass | Get-NetTCPConnection: 127.0.0.1 (pid 23380); netstat: 127.0.0.1 (pid 23380) |
| V7 | Evaluator from this PC's network address (not loopback) | 0 | 0 | Pass | network address used: (private, not recorded) |
| V8 | No public API documentation (/docs, /openapi.json) | 404/404 | 404/404 | Pass |  |
| A1 | Preview body larger than 4 KB | 400 | 400 | Pass | 5,000+ byte body |
| A2 | Unsupported schemaVersion 2.0 | 400 | 400 | Pass |  |
| A3 | Scenario window longer than 366 days | 400 | 400 | Pass | 1 Jan 2027 - 3 Jan 2028 |

No-read / no-call proof for rejected requests and the content of the private call: `ReleaseK02Tests` (.NET).
