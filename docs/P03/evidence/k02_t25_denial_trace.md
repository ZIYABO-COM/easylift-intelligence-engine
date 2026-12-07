# P03 EL-K02 - EL-T25 denial traceability (Step 2 review item 5)

- **Run:** 2026-12-07 16:00:16 UTC, API http://localhost:5160/api, disposable database easylift_intel_test; local engineering environment
- **Mechanism checked:** standard ASP.NET Core request log, category `Microsoft.AspNetCore.Hosting.Diagnostics` set to `Information` by configuration only (environment variable `Logging__LogLevel__Microsoft.AspNetCore.Hosting.Diagnostics`). The ERP's `appsettings.json` keeps `Microsoft.AspNetCore` at `Warning`, so this log is OFF by default. No ERP code or authorization change.
- **Log lines read (written during this run only):** 100. The log file stays on the test PC; this report holds counts only.

| Id | Check | Expected | Actual | Result | Note |
|---|---|---|---|---|---|
| D1 | Statuses: quote-only user / not signed in / admin | 403/401/200 | 403/401/200 | Pass |  |
| D2 | Request log has one 'Request finished' line for the 403 denial (method, path, status, duration) | 1 | 1 | Pass | ASP.NET Core request log |
| D3 | Request log has one 'Request finished' line for the 401 denial | 1 | 1 | Pass |  |
| D4 | Request log has one 'Request finished' line for the allowed request (200) | 1 | 1 | Pass | for contrast |
| D5 | Intelligence outcome line exists only for the request that reached Intelligence (200) | 1 | 1 | Pass | 403 / 401 never reach Intelligence code |
| S1 | Logs do not contain: admin password | 0 | 0 | Pass |  |
| S2 | Logs do not contain: test users' password | 0 | 0 | Pass |  |
| S3 | Logs do not contain: admin bearer token | 0 | 0 | Pass |  |
| S4 | Logs do not contain: quote-only bearer token | 0 | 0 | Pass |  |
| S5 | Logs do not contain: request body | 0 | 0 | Pass |  |
