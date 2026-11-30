# Release and rollback gates

These are evidence gates for EL-C01. The [phase map](../05_Execution/02_Phase_Delivery_Map.md) assigns delivery phases. Apply equivalent gates to later capabilities and repeat relevant quotation regression checks after shared changes.

## 1. Gate sequence

| Gate | Required decision and evidence | Decision owner |
| --- | --- | --- |
| EL-K01 Baseline and scope | Confirm current paired client/server commits, source mapping, runtime provider and intended access scope. Record contract and rule versions, policy dependencies and approved fallback behavior. EL-T01 applies. | Product owner and technical or repository owner |
| EL-K02 Engineering validation | Pass the applicable engineering tests EL-T02 through EL-T20 and EL-T22 through EL-T25. Independently prove scoped access, read-only grants, correctness, private identity, and existing ERP behavior. | Independent technical reviewer |
| EL-K03 Staging readiness | In approved staging, confirm runtime topology, deployed identity and representative grant parity. Pass EL-T21 and EL-T26, and repeat environment-sensitive EL-K02 cases against deployed components. Approve time budgets, evidence handling, observability and rollback. | Environment owner with technical reviewer |
| EL-K04 Business acceptance | Pass EL-T27 for an approved real quotation after implementation. Confirm the reviewer can choose a supported next action or identify a specific missing confirmation that would change the decision. Record the approved operational and commercial scope. | Product owner with designated business reviewers |
| EL-K05 Controlled enablement | Confirm all required approvals and closing evidence. Enable for approved scope, verify enabled and excluded users, check existing EasyLift behavior and telemetry, and record the first operational review. | Product owner and environment owner |

A phase can close against its approved narrower gate when required proof is complete. A partial phase does not authorize a full quotation rollout. A missing or failed mandatory criterion blocks the relevant gate.

## 2. Mandatory release blockers

| Blocker | Required response |
| --- | --- |
| Reader can write, evaluator can access ERP storage, or a preview can alter ERP records | Block release. Correct the path and independently rerun the boundary tests. |
| Unauthorized records, details or derived information can be inferred, or private service identity can be bypassed | Block release or disable affected access. Retest direct and indirect exposure before enablement. |
| Unsupported recommendation or amount is presented as verified, or quote revision, dates, or coverage are materially wrong | Block the affected capability. Reproduce the calculation, correct the logic and rerun traceable cases. |
| Quotation or order regression, uncontrolled dependency failure, or missing disablement proof | Keep the feature gated until protected workflows and operational recovery pass. |
| Missing policy, environment approval or real-case acceptance for declared scope | Keep that scope gated. Document permitted conditional or evidence-only behavior when it can still satisfy the approved release scope and required acceptance. |

A limitation can be accepted only when the affected behavior is visibly bounded or disabled, required controls still pass, and the owner records the scope, impact, reviewer, mitigation and follow-up. Access, read-only behavior, truthful decision output and protected ERP workflows are required for any enabled scope.

## 3. Operational budgets

Set the concrete release thresholds from baseline and staging measurement. The approved values must be recorded before pass/fail is assessed.

| Required budget | Define and measure |
| --- | --- |
| End-to-end response | Expected and maximum workload, p95 target, and hard deadline |
| Component budgets | DB query budget and private evaluation timeout within the end-to-end deadline |
| Workload bounds | Maximum rental window, eligible candidate or record count, request payload limit and permitted concurrency or rate |
| Recovery and noise | Detection method, reviewer for repeated failures, operational observation window, recovery check and disablement trigger |

## 4. Disablement and rollback drill

1. Capture the issue, affected scope, correlation IDs and deployed versions. Disable the API and UI intelligence gates using the approved path.
2. Confirm direct calls cannot still invoke intelligence for the disabled scope and that the client presents the disabled experience. Recheck native quotation and rental-order use and the existing role restrictions.
3. Roll back the adapter or evaluator where required and verify version compatibility while gates stay disabled. Record any configuration or policy reversion. Assessment previews introduce no ERP data rollback requirement.
4. Re-run the impacted release cases and obtain approval before re-enabling. Record the release or rollback result, fresh source evidence when code changed, and the next review owner.

## 5. Phase handover

For every implementation phase, assign scoped capabilities, guardrails, matrix IDs, dependencies and explicit closure evidence. Keep the quotation business acceptance gate after the integrated first capability. Record later performance, renewal and queue tests in their own phases. Preserve the phase's reviewed closure package and fresh Repomix before beginning dependent work.
