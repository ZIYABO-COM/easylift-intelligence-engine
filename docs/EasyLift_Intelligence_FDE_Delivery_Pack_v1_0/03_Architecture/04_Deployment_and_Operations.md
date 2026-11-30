# Deployment and Operations

**Authority:** EL-P01 through EL-P06 and EL-D09 through EL-D10. These are proposed architecture controls to be enforced through the [release gates](../07_Validation_and_Evidence/03_Release_and_Rollback_Gates.md).

## 1. Access and data protection

| Control | Technical design |
| --- | --- |
| User and anchor scope | Existing EasyLift bearer authentication establishes identity. The new application query evaluates explicit feature, anchor, record and field scope before data projection. Revalidate any emitted evidence link. |
| Scoped derived results | Evaluate from a caller-scoped projection. Reject returned reason, amount, count, rank, link or evidence that exceeds it. Where a derived result has approved separate access, design that policy explicitly and test inference paths. |
| Database read authority | Configure a distinct intelligence reader with approved object grants and no business writes or migration grants. Keep write-capable repository interfaces out of intelligence orchestration. Verify query-only behavior on the deployed provider. |
| Private service identity | Allow ingress to Python only on the approved private network path and authenticate the .NET service identity. Use the platform's workload identity with audience and caller validation when supported. A different service-to-service mechanism requires review before release. |
| Minimal private payload | Use opaque keys, normalized facts and an approved evidence index. Keep business record links, user tokens and source credentials in EasyLift. Exclude payroll, bank and identity data. No browser or external model access to the evaluator. |
| Result lifetime | Assessments and scenario inputs are transient in v1. Use no shared result cache. If caching is introduced later, specify scope, rule and source identity, revocation and freshness before enabling it. |
| Logs and telemetry | Use correlation, dependency state, duration, request size class and rule version. Omit raw request bodies, tokens, evidence payloads and commercial or personal values from standard logs. |

## 2. Dependency behavior

- Set a bounded end-to-end deadline, provider read timeout, private call timeout, maximum scenario window, request size and candidate limits. Determine values from staging measurements and business expectations. Propagate cancellation when the client changes the decision context.
- Keep the first release a single bounded synchronous evaluation. Use one private call per accepted request. The evaluator is side-effect-free. Automatic retries, if later approved, must fit the request budget and preserve the same normalized input and correlation context.
- Apply health and readiness independently to the intelligence dependency. A private evaluator or intelligence reader outage degrades only the decision view. Existing ERP transaction endpoints retain their established behavior.
- Treat stale, partial, unavailable and out-of-scope data separately. A bounded or filtered source read cannot prove zero or complete coverage. Redact downstream errors at the browser boundary.
- Version and validate the contract on both sides. Correlate with a server-generated ID and reject response mismatch. Treat repeated unexpected payloads as an operational issue and keep the affected feature gated.

## 3. Deployment sequence and rollback

1. Confirm the deployed .NET/React topology, DB provider and current branches. Confirm where the private Python runtime and workload identity can run. Treat any specific cloud service selection as an environment decision.
2. Provision and independently verify the dedicated read identity. Configure the private path, service identity, approved secrets source, policy configuration, time budgets and telemetry.
3. Deploy the private evaluator and validate compatibility with the adapter. Deploy the .NET and client changes behind aligned API and UI feature gates. Test with approved non-production scope before business validation.
4. Enable the first capability for the approved scope after verification. If a blocking regression occurs, disable the intelligence feature and roll back its application or evaluator version as needed. Existing EasyLift data requires no rollback from a preview request.

Record the provider, private service ownership, effective grants, performance budgets and approval status in the [discovery register](../05_Execution/03_Discovery_and_Decision_Register.md).
