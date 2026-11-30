# Copyable evidence templates

Use the [evidence standard](01_Validation_and_Evidence_Standard.md) and one closure record for each implementation phase and one gate decision record for each release gate. The fields below are intended to be populated during implementation or validation.

## 1. Baseline and run header

| Field | Value to capture |
| --- | --- |
| Capability and phase | Capability IDs, phase name and evidence scope |
| Tested revisions | EasyLift client and server branches and commits, evaluator commit, current Repomix references |
| Environment | Environment ID, provider and version, deployed topology, reader and service identity references with safe aliases |
| Contract and rules | Contract version, rule version, approved policy reference and applicability |
| Scope and data | Feature flag state, approved role classes, dataset ID, synthetic or approved business data, clock or timezone |
| Execution | UTC timestamp, commands, exit codes, test runner and operator |
| Evidence retention | Approved location, access owner, redaction review and evidence links |

## 2. Case and evidence index

| Test ID | Acceptance or gate | Expected result | Actual result and status | Evidence class and links | Environment and dataset | Limit or corrective action |
| --- | --- | --- | --- | --- | --- | --- |
| EL-T07 example | EL-A02 and EL-G06 | Owned plan infeasible for the requested start. Mixed plan conditional. | Not run | Expected behavior from EL-S01. Attach actual trace and independent oracle after execution. | Record approved synthetic fixture ID | Verify affected dates, unique units and evidence links |

For every failed case, record the affected gate, impact, corrective owner and retest evidence. For each out-of-scope case, record the approved rationale.

## 3. Independent business reproduction

| Field | Value to capture |
| --- | --- |
| Case and anchor | Safe quotation reference, exact revision, review role and authorized scenario |
| Service scope | Equipment, quantities, obligation, effective dates and confirmed time convention |
| Source facts | Approved record references, evidence observation times and source coverage |
| Independent calculation | Dates, unit counts, obligations, or financial arithmetic reconstructed from source |
| Engine result | Plan coverage, exceptions, comparisons, reasons and evidence links |
| Decision | Which option or confirmation the business reviewer selected and why |
| Limits and reviewer | Material unresolved inputs, independent reviewer, owner decision and date |

## 4. Runtime and rollback proof

| Check | Evidence to capture |
| --- | --- |
| Approved limits | Normal and upper-bound workload, p95 threshold, deadline, dependency budgets, limits and approver |
| Access boundary | Reader effective grants and denied writes, private path, valid and invalid identity outcomes |
| Regression and failure | Existing workflow before and after, dependency outage behavior and recovery |
| Enable and disable | Feature scope, aligned API and UI flag state, disablement trigger and result |
| Compatibility and rollback | Restored versions, approved configuration, post-disable checks and retest record |

## 5. Phase or gate closure

| Field | Value to capture |
| --- | --- |
| Status and scope | Designed, Implemented-Unverified, Validated, Blocked, or Complete, plus the exact declared scope |
| Acceptance | Matrix rows passed, open or out of scope and their evidence links |
| Findings | Severity, corrective actions, retests, owner and decision for any permitted limitation |
| Approval | Named technical, product or environment reviewer as applicable, decision date and scope |
| Traceability | Updated rule and capability references, PR and commit, fresh Repomix, next dependency |
