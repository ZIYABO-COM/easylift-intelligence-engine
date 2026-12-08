# P04 – P06 deferred items

Only **environment-dependent or externally owned** validation found during P04, P05 and P06 is recorded here. Local engineering, security, data-integrity and regression testing is done inside each phase; critical defects are fixed in the phase and never deferred.

Each entry uses the same fields as the [register](Deferred_Validation_Register.md): phase · requirement · acceptance ID, validated, remaining, why deferred, owner, dependency · evidence, planned validation, status.

| ID | Phase · requirement · acceptance | Validated | Remaining | Why deferred | Owner | Dependency · evidence | Planned | Status |
|---|---|---|---|---|---|---|---|---|
| DV-P04-01 | P04 · EL-C02 · equivalent release gates (EL-K02 – K05 equivalents for the order capability) | — (P04 in development) | Environment, workload, disablement, real-case and rollout evidence for the order assessment | Same external dependencies as P03 (DV-01 – DV-09) | Product owner + environment owner | P04 post §17; `docs/P04/P04_Entry_Review_and_Plan.md` §8 | M (local integration), then S | DEFERRED |
| DV-P04-02 | P04 · EL-D07 / EL-A04 · Finance validation of billing definitions | Fallbacks defined (`P04_Business_Questions.md` A1 – A5) | Finance confirms billing paths, alternate-coverage evidence, period allocation and gap definition against real orders | Needs Finance and real data | Finance + Commercial | EL-D07 | S | BLOCKED — EXTERNAL DEPENDENCY |
| DV-P04-03 | P04 · EL-T28 / EL-T29 on an approved real order | Synthetic fixtures only (planned) | Independent reproduction on an approved real order; business reviewer decision | No approved real case or data route | Product owner + business reviewer | EL-D10 | S | BLOCKED — EXTERNAL DEPENDENCY |

Expected categories (to be confirmed per phase, not pre-filled): equivalent release gates for P04 (EL-T28, EL-T29), P05 (EL-T30) and P06 (EL-T31) in an authorized environment; approved real order / extension / portfolio cases; field-scope and decision-authority approvals.
