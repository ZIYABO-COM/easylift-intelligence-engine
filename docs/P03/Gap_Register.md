# P03 Gap Register (technical)

Technical findings and blocked dependencies for P03. Business questions stay in `docs/Customer_Validation_Queue/`. Carried P02 items: `docs/P02/Gap_Register.md` (G-P02-03, G-P02-10 open; G-P02-08 closed as superseded).

| ID | Gate / case | Item | Owner | Status |
|---|---|---|---|---|
| F-P03-01 | K02 · EL-T25 | Success (200), out-of-scope (404) and invalid (400) previews wrote no log line, so they could not be traced by correlation ID | Developer | **Fixed and re-verified** (P03 Step 2): one log line per outcome (correlation ID, status, outcome code, duration only); EL-T25 21 / 21, suite 193 / 193, regression 21 / 12 / 12 |
| F-P03-02 | K02 / K03 · EL-T20, T21 | No Intelligence-specific end-to-end deadline; evaluator call bounded at 5 s; database commands use the provider default 30 s (`CommandTimeout='30'` in the API log) | Product owner + environment owner (values, D-03) | Open — needs approved budgets |
| F-P03-03 | K02 · EL-T19 | No 429 / rate or concurrency limit; no threshold invented | Product owner + environment owner (D-03) | Open — blocked on an approved workload policy |
| F-P03-04 | K02 / K03 · EL-T18 | Shared-secret service identity; no audience / workload identity | Environment owner + technical reviewer (D-04) | Open — decision needed |
| F-P03-05 | K03 · EL-T26 | Client switch `VITE_INTELLIGENCE_ENABLED` is build-time; with the server off and the client on, the panel shows the "not available" message instead of the disabled experience | Developer (verify in drill) | Open — verify in the K03 drill |
| F-P03-06 | K02 · EL-T17 | Regression state snapshot ran as the reader; since G-P02-09 the query failed inside psql (exit code 0) and EL-T17 rows were silently omitted, including in the P02 Step 6 runtime reports | Developer | **Fixed and re-verified** (P03 Step 2): snapshot as `postgres` in a read-only session, `ON_ERROR_STOP`, 7 / 7 lines required, visible `T17n` row; reruns 21 / 12 / 12. P02 records not altered |
| T-P03-01 | Optional · EL-T25 | 403 / 401 denials happen in the ERP permission filter before Intelligence and are not logged by default (`Microsoft.AspNetCore` = Warning). A configuration-only trace was verified locally: `Logging:LogLevel:Microsoft.AspNetCore.Hosting.Diagnostics = Information` (10 / 10, `k02_t25_denial_trace.md`). **Not an EL-K02 criterion** — the revised Step 2 review states no middleware-logging enhancement is required | Environment owner (optional, later assessment) | Recorded as an optional operational gap |
| O-P03-01 | K02 · EL-T18 | Unattributed `0.0.0.0` listing on port 8090 in two early runs; not reproduced with process IDs; evaluator never reachable from the network address | Developer | Observation — recheck in staging |
| O-P03-02 | K02 · EL-T17 | The ERP's `HrExpiryAlertBackgroundService` writes `HrAlertSettings` on a schedule; a run during a regression would change the EL-T17 write counter without any Intelligence write | Developer | Observation — did not affect these runs; check first if only `db_write_counters` differs |
| E-P03-01 | K02 · EL-T24 | ERP: `RentalOrders.GetById` open to any signed-in user | ERP owner | Reported (no Intelligence change) |
| B-P03-01 | Entry | Inputs I-01 – I-06, decisions D-03, D-04, D-09 (entry review §6) | Product owner, environment owner, business reviewers | **Blocking K03 – K05** |
