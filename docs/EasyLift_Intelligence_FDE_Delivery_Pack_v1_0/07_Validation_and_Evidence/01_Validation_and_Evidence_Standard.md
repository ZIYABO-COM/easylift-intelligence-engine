# Validation and Evidence Standard

## 1. Prepare a reproducible run

1. Pin paired EasyLift client and server commits, evaluator revision, contract and rule versions, and the approved policy bundle. Link the latest completed Repomix baseline and document differences from the bundled Phase 6 files.
2. Record the environment, DB provider, data scope, enabled features, relevant role classes, time convention and configuration reference. Capture a pre-change baseline for the protected EasyLift workflows.
3. Use deterministic synthetic fixtures and a fixed clock for engineering tests. Use approved, access-controlled EasyLift data for business acceptance. Record distinct dataset IDs and source provenance.
4. Select rows from the [acceptance and regression matrix](02_Acceptance_and_Regression_Matrix.md) by capability and gate. Record which applicable layer was run, its outcome, the evidence and any gap.
5. Independently reproduce material quantities, dates and amounts before accepting recommendations. Compare actual results to the expected outcome, including evidence references and permitted fallbacks.

## 2. Test layers

| Layer | Minimum scope | Evidence |
| --- | --- | --- |
| Build and startup | EasyLift backend and frontend build, evaluator build and launch, versioned startup, feature off/on, private readiness | Commands, toolchain versions, exit codes and sanitized readiness outputs |
| Unit | Deterministic coverage, inclusive business-date translation once approved, overlap, de-duplication, status precedence, decimal parity and decision reasons | Test outputs and explicit input/output vectors |
| Projection integration | Same DB provider as release, exact filters, nullable links, source-time and scope handling, row-count and joins, read-only identity | Seed fixture, source reconciliation, query evidence and grants review |
| Contract and API | Both boundaries, semantic invariants, fault isolation, error/status mapping, authenticated role behavior and response header policy | Sanitized request and response pairs, negative cases and logs |
| Native end-to-end | Reviewer journeys, scenario isolation, evidence navigation, denied access, all important UI states and protected EasyLift regression | Result plus captured UI and network evidence in the approved test environment |
| Operational | Read and evaluation time budgets, bounded workload, stale/partial states, private outage and recovery, telemetry and feature disablement | Baseline and candidate run, thresholds, observations and pass/fail |
| Business | Approved real quotation, calculation reproducibility, alternatives, conditions and reviewer decision | Private case record, independent reproduction and product owner acceptance |

Provider claims are scoped to the provider tested. Run separate provider-specific suites and grant checks before claiming both PostgreSQL and SQL Server are supported for this feature.

## 3. Prove the read-only boundary

- Independently review the .NET reader registration, query dependency path, effective object grants and runtime identity in the approved environment. Verify that the evaluator has no ERP DB connection or credentials. Check for execute permissions and inherited grants that can write through an indirect path.
- On an authorized disposable representative database, run an allowed read and exercise representative denied write paths using the intelligence reader. Confirm the object exists and the test would otherwise be valid. Capture denied operations and reason class with sensitive values masked. Where an inherited or execute grant exists, demonstrate its actual effective boundary.
- Compare selected quotation, order, allocation, mobilization, timesheet and financial business records before and after repeated assessments, an invalid request and a controlled failure. Use audit or SQL trace where available to prove the evaluation issued reads only. Hold the fixture stable or isolate unrelated writers.
- Capture runtime-equivalent grants separately if a disposable database was used. A mock, a green test result or a database record diff alone cannot prove effective read-only production-equivalent permissions.

## 4. Independently reproduce the business result

| Oracle | Independent method |
| --- | --- |
| Fulfilment | Divide the requested window at known boundaries. Count distinct eligible units per interval. Verify the confirmed blocker and contingent capacity against their source records. |
| Two-unit quotation | EL-S01 synthetic scenario. Verify one of two owned units until the second unit’s conflict ends. The all-owned plan is infeasible for the requested start. The mixed plan remains conditional with one verified and one conditional unit. |
| Economics | Compare only verified costs on the same scope, period, currency and tax basis. For EL-S05, show the 18,000 known subtotal and missing transport and withhold cheapest-option ranking against 20,000. |
| Exposure | For EL-S06 and the approved current balance policy, reproduce 10,000 − 3,000 − 1,000 = 6,000. An unallocated receipt of 500 is reported separately where permitted. |
| Later contract performance | Establish the effective commercial obligation, then reproduce deployment and billing against typed, applicable source links. Alternative coverage must be tested before calling a billing gap. |

## 5. Business acceptance after EL-C01 implementation

Select at least one approved real quotation under EL-A01. It must contain enough verified context for a manager to assess a material fulfilment decision, including a supported plan or a specific condition that changes the decision. Record the exact revision, period and authorized data sources. Use a reviewer independent of implementation for the material calculations. Ask the business reviewer to explain the next action, why it follows, and what still needs verification. Capture the outcome and any limitation with the designated product owner.

Synthetic contract examples verify shape and agreed behavior. Real-case acceptance verifies decision usefulness in an approved EasyLift workflow. The latter remains pending until the full capability and authorized data are available.

## 6. Invariant-driven independent review

For each material control, record trigger, application authorization, source read and scope, deterministic rule, result validation and presentation. Include the code path and runtime evidence where applicable. An independent reviewer searches for alternate handlers, credential paths, unscoped data access or derived output bypasses. A green unit test alone cannot prove the whole path.

| Invariant | Positive proof | Negative or stress proof | Matrix references |
| --- | --- | --- | --- |
| EL-I01 ERP state is unchanged | Approved preview produces a scoped answer with approved reader identity | Deny representative writes, inspect indirect grants, compare ERP state after invalid, repeated or concurrent preview and outage | EL-T16, EL-T17, EL-T24 |
| EL-I02 Scope holds from anchor to derived output | Authorized reviewer can reproduce permitted source and evidence | Wrong record, field, role or service identity. Differential results when only restricted values change. Guessed link, wrong correlation and attempted bypass | EL-T13–EL-T15, EL-T18, EL-T31 |
| EL-I03 A finding is reproducible | Pin revision, window, evidence and rules. Independently reproduce the correct result | Stale request, wrong revision, duplicated claims, incompatible periods, provider failure and missing fact | EL-T04–EL-T12, EL-T20, EL-T28–EL-T30 |
| EL-I04 Failure remains local and visible | Native quote and order work while intelligence runs. Recovery yields a fresh scoped result. | Disable flag or evaluator, exceed budgets, cancel or race requests. Verify safe failure and native regression. | EL-T19–EL-T26 |
| EL-I05 Enablement follows review | Reviewed engineering and staging evidence precedes real-quote acceptance and authorized rollout | Absent approval, partial coverage or incompatible versions keep the affected scope gated | EL-T26, EL-T27 |

Record outstanding gaps rather than inferring a pass. If local fixes fail to close a blocker, consolidate the remaining guarantees into one correction, test both paths, check for bypass and refresh Repomix after validation.

## 7. Evidence, statuses and closure

Use direct evidence for actual runtime and build results. Label independent calculation as derived and cite its source facts. Record unavailable evidence as unknown. Each case has an ID, expected behavior, actual result, environment, tested revisions, dataset, rule/contract version, evidence link, limitation and reviewer.

Case results are **Not run, Pass, Fail, Blocked** or reviewer-approved **Not applicable**. Phase status advances through **Designed, Implemented-Unverified, Validated, Complete** as evidence and review permit. **Blocked** means a named unmet dependency or failed mandatory gate prevents closure. A conditional business assessment can pass a test when it is the expected result.

Use [release gates](03_Release_and_Rollback_Gates.md) and [closure templates](04_Evidence_and_Closure_Templates.md). Protect sensitive source and UAT artifacts. Record conclusions and verified links in shared evidence.
