# Engineering and Security Guardrails

**Authority:** Applies to every phase and every alternate path. The [Product Bible](../01_Product_Bible/01_Product_Bible.md) controls scope. The [architecture](../03_Architecture/01_Architecture_Guide.md) and [rulebook](../02_Feeder_Documents/04_Decision_Rulebook.md) control implementation meaning.

| ID | Required control | Acceptance proof |
| --- | --- | --- |
| EL-G01 Source and scope | Use current paired source and prior reviewed closure. Resolve drift against the supplied Phase 6 baseline. Keep work inside the current phase. | Pinned commit pair, source map or delta, provider and approved scope |
| EL-G02 Read-only boundary | Use dedicated read grants and narrow .NET query access. Keep the evaluator independent of ERP storage and the preview transient. | Effective grants, rejected representative writes, dependency review and unchanged ERP records |
| EL-G03 Access before projection and derivation | Authorize the feature, anchor, source records and fields on the server before computing or emitting a result. Enforce access for evidence, totals, ranks and counts. | Negative authorization, cross-scope differential tests, valid and denied links |
| EL-G04 Private caller | Admit only the approved service identity and private network path to the evaluator. Exclude ERP credentials and user bearer tokens. | Valid and wrong caller, audience and network tests in the deployed topology |
| EL-G05 Versioned contracts | Validate message shape and semantic invariants on both boundaries. Reject wrong correlation, source keys, unsupported reasons, invalid period or inflated quantities. | Positive contract fixtures and shape-valid unsafe response tests |
| EL-G06 Deterministic correctness | Pin exact quote revision, rule and policy version. Count unique simultaneous capacity and reconcile applicable billing sources before reporting a gap. | Independent calculation, stale and duplicate cases, exact evidence reconciliation |
| EL-G07 Honest evidence and failure | Preserve assumed, missing, stale, restricted, unavailable and verified-zero states. Incomplete evidence limits supported results. | Successful missing-data case, timeout and outage, partial coverage and zero checks |
| EL-G08 Commercial integrity | Apply approved tax, currency, period, cost and credit policy. Keep quoted value, verified billing, payments, costs and exposure separate. | Finance reconciliation, unknown cost and incompatible-basis tests |
| EL-G09 Existing workflows | Preserve quote/order screens, authority, approvals, allocation, dispatch and invoicing. The intelligence view stays advisory. | Feature-off/on and dependency-down regression on approved fixtures |
| EL-G10 Bounded workload | Bound time window, read size, request duration, private evaluation and permitted load. Propagate cancellation and isolate failure from ERP workflows. | Recorded limits, staging measurement, outage and recovery, stale-response tests |
| EL-G11 Confidential evidence | Exclude secrets, raw sensitive records, tokens and unauthorized commercial or personal data from logs, UI, shared evidence and Repomix. | Sanitized evidence review and log checks during success, denial and failure |
| EL-G12 Controlled enablement | Match UI and API flags, deploy to approved scope, and prove disablement and version compatibility before rollout. | Scope check, rollback drill and owner approval |

## End-to-end invariants and escalation

For every blocker, trace trigger → .NET identity and query → read projection and policy → private evaluator → result validation → UI/evidence. Include stale request/version, duplicate/concurrent access, wrong scope, dependency outage and alternate bypass paths. Verify in the corrected source and the applicable runtime. Use the [invariant validation procedure](../07_Validation_and_Evidence/01_Validation_and_Evidence_Standard.md).

The approved baseline permits read-only evaluation. A change that sends, publishes, persists a business action, changes permissions or triggers an external workflow is a material scope change. It requires a separate design and the stronger external-action gate before implementation or enablement. That gate must verify exact authority, ownership and credential binding, approved current facts, stale-state handling, deduplication, safe retries/failure and a complete audit trail. Production enablement already requires the explicit release evidence and approvals defined in this pack.

When repeated corrections leave a blocker, consolidate the unresolved end-to-end guarantees into one reviewed correction brief. Require positive and negative proof and a search for alternate paths. Capture the corrected Repomix after validation and review.
