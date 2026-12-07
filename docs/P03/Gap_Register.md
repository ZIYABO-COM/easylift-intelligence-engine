# P03 Gap Register (technical)

Technical findings and blocked dependencies for P03. Business questions stay in `docs/Customer_Validation_Queue/`. Carried P02 items: `docs/P02/Gap_Register.md` (G-P02-03, G-P02-10 open; G-P02-08 closed as superseded).

| ID | Gate / case | Item | Owner | Status |
|---|---|---|---|---|
| F-P03-01 | K02 · EL-T25 | Success (200), out-of-scope (404) and invalid (400) previews write no log line, so they cannot be traced by correlation ID | Developer (fix) · technical reviewer (approval) | **Open — fix proposed, awaiting review** |
| F-P03-02 | K02 / K03 · EL-T20, T21 | No Intelligence-specific end-to-end deadline or DB command timeout; evaluator call bounded at 5 s | Product owner + environment owner (values, D-03) | Open — needs approved budgets |
| F-P03-03 | K02 · EL-T19 | No 429 / rate or concurrency limit | Product owner + environment owner (D-03) | Open — blocked on approved limit |
| F-P03-04 | K02 / K03 · EL-T18 | Shared-secret service identity; no audience / workload identity | Environment owner + technical reviewer (D-04) | Open — decision needed |
| F-P03-05 | K03 · EL-T26 | Client switch `VITE_INTELLIGENCE_ENABLED` is build-time; with the server off and the client on, the panel shows the "not available" message instead of the disabled experience | Developer (verify in drill) | Open — verify in the K03 drill |
| O-P03-01 | K02 · EL-T18 | Unattributed `0.0.0.0` listing on port 8090 in two early runs; not reproduced with process IDs; evaluator never reachable from the network address | Developer | Observation — recheck in staging |
| E-P03-01 | K02 · EL-T24 | ERP: `RentalOrders.GetById` open to any signed-in user | ERP owner | Reported (no Intelligence change) |
| B-P03-01 | Entry | Inputs I-01 – I-06, decisions D-03, D-04, D-09 (entry review §6) | Product owner, environment owner, business reviewers | **Blocking K03 – K05** |
