# P01 - Step 4 review items R4-A and R4-B

- **Date:** 2026-12-03 (IST)
- **Environment:** local laptop; disposable database `easylift_intel_test`; private clone (ERP reference `273a07b0d07cfd2f168c6cbc664336137bf72612`); Python evaluator on `127.0.0.1:8090`.
- **No public contract change:** same schema 1.0, same rule version, same reason, action and evidence kinds.

## 1. R4-A - partial (truncated) fleet projection

**Problem (from the review):** the projection lists at most 100 same-category owned units. A shortfall among the listed units could be closed by a unit that was not listed, so "infeasible" could be an unsupported conclusion.

**Change**
- `OwnedFleetProjectionBuilder.cs`: when the list is cut, the `fleet` projection is `partial` and points to a new evidence item `e-fleet-partial` (kind `missing`): "More than 100 owned units in this category; only the first 100 (by unit code) were checked. Units not checked could change the result." Bounded processing is unchanged (still 100).
- `engine.py` (evaluator): with a `partial` fleet projection, a plan that would be `infeasible` (or is already `insufficient_evidence`) becomes / stays **`insufficient_evidence`** with reason `incomplete_coverage` pointing to the fleet projection evidence. A plan that is already fully covered (`feasible` or `conditional`) is kept, because omitted units can only add coverage.
- `EvaluationResultValidator.cs` (.NET, defence in depth): an answer that says `infeasible` while the fleet projection is `partial` is rejected (safe 503).

**Tests**

| Test | Expected | Result |
|---|---|---|
| Python `test_partial_fleet.py`: control, complete list, 3 required / 2 units | `infeasible` | Pass |
| Python: same facts, list `partial` | `insufficient_evidence` + `incomplete_coverage` with the fleet evidence | Pass |
| Python: `partial`, every listed unit blocked | `insufficient_evidence` (not `infeasible`) | Pass |
| Python: `partial`, fully covered (verified / conditional) | `feasible` / `conditional` unchanged | Pass |
| Python: `partial`, short | next action is not "review supported plan" | Pass |
| .NET `ReviewR4Tests`: builder with 102 same-category units | fleet `partial`, evidence `e-fleet-partial` (missing), 1 + 100 claims | Pass |
| .NET: builder with 3 units | fleet `complete`, no extra evidence | Pass |
| .NET: validator, `partial` + `infeasible` answer | rejected; `insufficient_evidence` accepted | Pass |
| .NET: validator, `complete` + `infeasible` answer (control) | accepted | Pass |

## 2. R4-B - physical-unit allocation validation

**Problem (from the review):** the .NET validator compared aggregate totals (units in use vs total capacity). That does not prove the claimed coverage can be given by the real, eligible units.

**Change** (`EvaluationResultValidator.cs`, existing P01 semantic-validation scope, no contract change): for every time segment (cut at every row, free-window and blocked-window boundary), a small max-flow checks that the claimed units can be assigned to the actual units that were sent:
- a unit serves at most its capacity across all requirements at the same time;
- a unit can serve only the requirements it was claimed for;
- a unit outside its free window, blocked, or with a blocked or unknown gate cannot be counted;
- a unit with a pending gate can be counted only as **conditional**, and only a fully passed unit as **verified** (the evaluator's own rules).
If the claimed verified + conditional units cannot all be assigned, the answer is rejected (safe 503). The aggregate checks stay in place.

**Tests** (`ReviewR4Tests.cs`)

| Test | Expected | Result |
|---|---|---|
| Shared unit: X fits line-1 or line-2, Y fits line-3; answer claims line-1 **and** line-2 covered at the same time (totals look fine: 2 units, 2 in use, 1 offered per requirement) | rejected: "cannot be achieved with the eligible units" | Pass |
| Control: same units, achievable assignment (line-1 by X, line-3 by Y) | accepted | Pass |
| A conditional unit (pending return) counted as verified | rejected; the honest 1 verified + 1 conditional is accepted | Pass |
| A unit blocked for the whole period counted as covering | rejected | Pass |

**No false rejections:** every real evaluator answer in the existing suites (preview, answer validation, record scope and concurrency on `easylift_intel_test`, including TST-QT-0001 with shared same-category units) passes the new check.

## 3. Totals

| Suite | Result | Evidence |
|---|---|---|
| Python evaluator | **67/67** (62 + 5 new) | `step5_evaluator_pytest_output.txt` |
| .NET intelligence tests | **83/83** (75 + 8 new) | `step5_dotnet_tests_output.txt` |
