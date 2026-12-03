# P01 Step 4 - Answer validation, consistent snapshot and evaluator review fixes

- **Date:** 2026-12-03 (IST)
- **Environment:** local laptop; PostgreSQL 18, disposable database `easylift_intel_test` (TST fixtures); private clone (ERP reference `273a07b`); Python evaluator on `127.0.0.1:8090`.

## 1. Review items R1-A and R1-B (Python evaluator)

**Change:** `evaluator/src/easylift_evaluator/engine.py`
- **R1-A — order-independent allocation.** Before: requirements were filled one by one in input order (greedy). Now, in each time segment, the best assignment of units to requirements is computed as a whole with a min-cost max-flow: cover as many required units as possible, preferring verified (cost 0) over conditional (cost 1). Inputs are sorted by key first, so the order of requirements or claims cannot change the result. A segment is `infeasible` only if the gap remains even when every unknown unit is assumed usable; otherwise it is `insufficient_evidence`.
- **R1-B — stale or unavailable sources.** A critical projection (`requirements`, `fleet`, `driver_site`; plus `supplier` for supplier or mixed plans) in state `stale`, `missing` or `unavailable` keeps the plan `insufficient_evidence` with reason `data_stale` or `source_unavailable`. It can no longer produce `feasible`, `conditional` or a verified `infeasible`.
- No contract change: same schema, same reason and action codes.

**Tests:** `evaluator/tests/test_review_fixes.py` (11 tests: every order of requirements and claims; the lead's scenario "X fits either requirement, Y only one"; full coverage preferred over one extra verified unit; verified preferred when coverage is equal; unknown vs infeasible; stale fleet, unavailable requirements, missing driver/site, stale data cannot prove infeasibility; non-critical gaps unchanged).

| Run | Result | Evidence |
|---|---|---|
| New tests against the **old** engine | **7 failed, 4 passed** (the bug is real) | `step4_review_tests_BEFORE_fix.txt` |
| All evaluator tests against the **new** engine | **62 passed** (51 existing incl. golden example 03 -> 04 unchanged + 11 new) | `step4_evaluator_pytest_AFTER_fix.txt` |

## 2. EL-T04 and EL-T15 — .NET answer validator

**Change:** `EvaluationResultValidator.cs` (new), used by `QuotationPreviewService.cs`. JSON shape is checked when the answer is read (unknown or missing fields rejected). The validator then checks: correlation ID, assessment key, rule and schema version; assessment state; exactly the plans that were sent and their plan types; plan, reason, economics and action codes against the allowed lists; every evidence ID belongs to this evaluation; coverage rows only for known requirements with unchanged `requiredUnits`; no negative units; verified + conditional never above the requirement or the units offered; intervals valid and inside the requested period; no overlapping rows; one unit never counted twice across requirements at the same time; no coverage without a period; no amounts when no costs were sent; plan state consistent with its own coverage (feasible = all verified for the whole period; conditional = fully covered with some conditional; infeasible = some gap). Any problem -> safe 503; the answer is not used.

**Tests:** `AnswerValidationTests.cs` — the real evaluator answers, then the answer is tampered with on its way back.

| Case | Expected | Result |
|---|---|---|
| Untouched answer (control) | 200 | 200 |
| Wrong correlation ID; wrong rule version | 503 | 503 |
| Unknown plan; missing plan | 503 | 503 |
| Coverage outside the requested period | 503 | 503 |
| Overlapping coverage rows (double counting) | 503 | 503 |
| More units than required; changed required units | 503 | 503 |
| "Feasible" headline with conditional coverage | 503 | 503 |
| Unknown reason code | 503 | 503 |
| Invented costs when none were sent | 503 | 503 |
| Next action for an unknown plan | 503 | 503 |
| **EL-T15:** guessed evidence ID | 503 | 503 |
| **EL-T15:** evaluator-supplied link (`href`) | 503 | 503 |
| Evaluator-supplied text | 503 | 503 |
| Missing required field | 503 | 503 |

Links shown to users are built only by .NET from the approved routes (`/quotations/`, `/rental-orders/`, `/equipment/`) and only when the user has the matching view permission (step 3 tests).

## 3. Review item R2-F — consistent source facts

**Change:** `IIntelligenceReadStore.InSnapshotAsync` (new) and `IntelligenceReadStore`: all reads of one preview (quotation, earlier revision, units, orders, mobilizations) run inside **one read-only transaction**: PostgreSQL `REPEATABLE READ`; SQL Server `SNAPSHOT` (requires `ALLOW_SNAPSHOT_ISOLATION ON`, to be included in the SQL Server scripts, R2-C). The transaction is rolled back at the end (nothing to commit).

**Tests:** `SnapshotTests.cs` — inside the snapshot: `transaction_isolation = repeatable read`, `transaction_read_only = on`, and `now()` is identical for reads 50 ms apart (same transaction); snapshot reads return the same data as normal reads.

## 4. Totals

| Suite | Result | Evidence |
|---|---|---|
| Python evaluator | 62/62 | `step4_evaluator_pytest_AFTER_fix.txt` |
| .NET (read store 11, builder 19, preview 21, answer validation 17, snapshot 2, record scope and concurrency 5) | **75/75** | `step4_dotnet_tests_output.txt` (see also `step4_review_followup_evidence.md`) |

## 5. Review item R1-C — "blocked" gate reason code (recorded, no contract change)

v1 maps a `blocked` gate to an `*_unconfirmed` reason code, which reads like an open question although the blockage is verified. **P01 mitigation:** the .NET projection never sends `blocked` gates; verified conflicts are sent as blocked windows and reported as `equipment_conflict`; unknown readiness is sent as `unknown`/`pending`. **Proposal for a later contract version (phase decision process):** dedicated codes such as `maintenance_blocked`, `driver_blocked`, `site_blocked`, `supplier_declined`, updated on both sides with examples and contract tests. No v1 contract change was made.

## Limitations

1. SQL Server: snapshot isolation and the reader still to be prepared and run by the environment owner (R2-C).
2. A `partial` fleet projection (more than 100 same-category candidates) is not treated as a critical gap; it can only under-report coverage, never over-report it.