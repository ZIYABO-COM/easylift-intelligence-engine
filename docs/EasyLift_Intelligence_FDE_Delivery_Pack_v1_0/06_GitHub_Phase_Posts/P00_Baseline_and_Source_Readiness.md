# EasyLift Intelligence Engine | P00 — Baseline and Source Readiness

**GitHub Discussion · Internal phase execution post · v1.0 · 7 November 2026**

Hi Team,

| Phase control | Value |
| --- | --- |
| Programme | Rental Contract Decision & Performance |
| Phase and track | P00 · First release foundation |
| Developer | Nabeela |
| Status | Designed · execution pending |
| Predecessor | Approved repository access and supplied paired baseline |
| Requirements | EL-C01 entry |
| Rules | EL-R01, EL-R02, EL-R08, EL-R09 |
| Acceptance | EL-A01 readiness, EL-A07 |
| Guardrails | EL-G01–EL-G03, EL-G09, EL-G11 |
| Decisions to resolve | EL-D01, EL-D02, EL-D09, EL-D10 |
| Primary validation | EL-T01 |

## 1. Strategic clarification

EasyLift already has quotation, fleet and order capabilities. P00 reconciles the documentation against the real target source so the first native quotation slice can reuse it safely. The supplied Phase 6 exports are the mandatory starting pair.

## 2. Phase objective and business outcome

Deliver one reviewed readiness record that pins both source revisions, proves the applicable source joins, confirms the intended provider and engineering data route, and states whether P01 can begin.

## 3. AI persona and accountable working model

Baseline verification engineer with .NET/CQRS, React and relational source-mapping skills. Nabeela owns execution. The repository, access and product owners confirm scope and approvals. Review the existing repository first. Present the concise implementation or verification plan and blockers before changing behavior.

## 4. Entry gate and previous-phase Repomix

Obtain approved read access to the Server and Client target repositories, the supplied Phase 6 pair and named repository, environment, access and business contacts.

P00 has no predecessor phase. Compare both supplied exports with the approved target commits. Generate fresh sanitized paired exports if the supplied snapshots cannot be tied to those commits or the target changed. Retain exact hashes when the checked pair remains current. The [source register](../08_Reference_Baseline/00_Source_and_Method_Register.md) identifies the supplied baseline. Use actual reviewed source and evidence for the phase. Record material drift before proceeding.

## 5. Mandatory feeder documents

| Document | Purpose |
| --- | --- |
| [01_Product_Bible.md](../01_Product_Bible/01_Product_Bible.md) | Product scope and human authority |
| [02_Requirements_and_Acceptance.md](../01_Product_Bible/02_Requirements_and_Acceptance.md) | Capability, rule and acceptance IDs |
| [00_Source_and_Method_Register.md](../08_Reference_Baseline/00_Source_and_Method_Register.md) | Mandatory source provenance and reference fingerprints |
| [03_Domain_and_Data_Guide.md](../02_Feeder_Documents/03_Domain_and_Data_Guide.md) | Verified joins, fields and open source assumptions |
| [01_Business_Process_Guide.md](../02_Feeder_Documents/01_Business_Process_Guide.md) | Business sequence and accountable roles |
| [05_Identity_Permissions_and_Field_Scope.md](../02_Feeder_Documents/05_Identity_Permissions_and_Field_Scope.md) | Record, field and derived-output scope |
| [03_Discovery_and_Decision_Register.md](../05_Execution/03_Discovery_and_Decision_Register.md) | Open business decisions and approved fallbacks |
| [01_Architecture_Guide.md](../03_Architecture/01_Architecture_Guide.md) | Integration responsibilities and runtime architecture |
| [04_Deployment_and_Operations.md](../03_Architecture/04_Deployment_and_Operations.md) | Private caller, bounds, failure and disablement |
| [02_UI_and_Business_Reference_Pack.md](../02_Feeder_Documents/02_UI_and_Business_Reference_Pack.md) | Native screens and states |
| [01_Engineering_and_Security_Guardrails.md](../04_Engineering_Guardrails/01_Engineering_and_Security_Guardrails.md) | Enforceable controls and protected behavior |
| [01_Execution_Protocol.md](../05_Execution/01_Execution_Protocol.md) | Phase execution and reviewed source handoff |
| [02_Phase_Delivery_Map.md](../05_Execution/02_Phase_Delivery_Map.md) | Phase entry, boundaries and exit |
| [02_Acceptance_and_Regression_Matrix.md](../07_Validation_and_Evidence/02_Acceptance_and_Regression_Matrix.md) | Assigned cases and expected outcomes |
| [01_Validation_and_Evidence_Standard.md](../07_Validation_and_Evidence/01_Validation_and_Evidence_Standard.md) | Evidence and full-path invariant review |
| [04_Evidence_and_Closure_Templates.md](../07_Validation_and_Evidence/04_Evidence_and_Closure_Templates.md) | Copyable evidence and closure records |

When issuing the Discussion, attach the active documents or use approved repository permalinks. The filenames identify the corresponding files in the delivery pack.

## 6. UI and business reference

Use EL-UI01 and EL-UI02 to locate the existing quote and order detail. Capture approved read-only screen evidence if the engineering environment is available. Record missing access and planned capture rather than representing source screenshots as runtime evidence. Use the existing EasyLift style and authorized source routes.

## 7. Phase boundary

### Included

- Inventory both repositories and capture branch, commit, provider and environment evidence.
- Reconcile quotation revision, requirement line, owned-fleet source, booking overlap, role scope and applicable P01 policy.
- Record the approved engineering data route, candidate private runtime and baseline regression commands.

### Excluded

- Feature implementation, migrations or permission changes.
- Production rollout, supplier or commercial feature work, and real-quotation acceptance.

### Do Not Change

Preserve existing ERP code, schema, quote and order operations, environment permissions and business data. Use approved inspection and read-only baseline checks.

## 8. Technical design expectations

| Surface | Technical expectation and approved change |
| --- | --- |
| Database | Confirm intended SQL Server or PostgreSQL provider from approved configuration or owner evidence. Record planned reader scope separately from effective runtime grants. |
| API and source | Trace quote ID, revision and line mappings, ownership and dated commitments through existing queries. Cite paths and filters from the actual checkout. |
| UI | Confirm the native detail route and component and the existing role behavior in source. Run an authorized read-only baseline where available. |

Check the confirmed provider and reusable application paths. Human users make decisions in the existing ERP workflow. The deterministic engine evaluates permitted facts under the approved rules.

## 9. Ordered execution

1. **Pin the paired source baseline** — Record repositories, branches, commits and working-tree state. Reconcile each export against the target commit and record hash, capture date and relevant drift.

2. **Verify quotation and owned-fleet mappings** — Resolve EL-M01–EL-M05 and EL-M17–EL-M18 for the first slice. Verify exact revision, quantities, owned equipment, booking overlap, status and deletion filters. Keep quote validity separate from the service window.

3. **Confirm scope and environment** — Confirm provider, test data route, access and calendar decisions. Name environment and access owners and distinguish proposed private deployment from observed access.

4. **Record native regression baseline** — Identify current quote detail, existing authorization, order detail, approval and conversion. Run approved build/smoke or read-only checks that are available and log deferred fixture checks.

## 10. Build, run, API and data verification

Record exact repository inspection and any approved build or smoke commands, exit results, commit IDs and provider evidence. Validate a representative mapping and negative ambiguity from source. Where runtime is unavailable, identify the affected check, owner and consequence. Record exact commands, environment, tested revisions, provider and the applicable contract and policy versions. Use only approved test data and access.

## 11. Master AI execution prompt

```text
Act as the phase engineer described in this post and assist Nabeela.
Read this full post, its mandatory feeders, the paired current Server and Client
Repomix, and the reviewed predecessor closure when applicable.
Inspect the matching repository and report actual touch points, reusable code,
scope boundaries, missing inputs and a concise verification plan.

Inspect the two repositories and prove the supplied Repomix pair against the target commits. Reconcile the first quotation-to-fleet source mappings and read-only environment. Return one readiness record with EL-T01 evidence and any EL-K01 blockers. Keep execution to inventory, source reconciliation and authorized baseline checks.

Work one step at a time. Keep all changes inside this phase and preserve the
protected ERP and prior phase behavior. Run the applicable build, source, API,
database, role and UI checks. Record actual results and redacted evidence.
Mark unrun checks and blocked dependencies accurately. Stop affected work when
authority, a mandatory input or an approved fallback is missing. Submit the
evidence for independent review. Capture the tested source checkpoint after
corrections and verification, and state the next dependency.
```

## 12. Deliverables and expected evidence

| Work item | Module or activity | Evidence to deliver | Case references |
| --- | --- | --- | --- |
| EL-W00-01 | Review phase entry | Reviewed baseline, scope and dependency record | EL-T01 |
| EL-W00-02 | Pin the paired source baseline | Paired source inventory and sanitized exports or pinned hashes | EL-T01 |
| EL-W00-03 | Verify quotation and owned-fleet mappings | Mapping parity or approved delta with source paths and unresolved fields | EL-T01 |
| EL-W00-04 | Confirm scope and environment | Approved P01 data and access scope, EL-D01/02/09/10 entries | EL-T01 |
| EL-W00-05 | Record native regression baseline | Safe baseline, command record, and one P00 readiness submission | EL-T01 |
| EL-W00-06 | Review and close | Reviewed evidence, source checkpoint and next dependency | EL-T01 |

## 13. Validation checklist and negative scenarios

| Check | Trace | Scenario | Expected evidence |
| --- | --- | --- | --- |
| EL-T01 | EL-G01, EL-A01 | Reconcile supplied Repomix with current paired commits and target DB provider | Source anchors and supported joins match or carry approved deltas. Attach mapping and environment record. |

## 14. Regression and invariant review

Establish the protected quote and order baseline. Capture observed read-only behavior or the reproducible plan for fixture-based verification. Compare reported source identities and note missing access rather than making a runtime claim. Trace the affected path from entry and server authorization through scoped reads, rule and output validation to the visible result. Check alternate paths, stale state, duplication or concurrent requests and source failure where applicable.

## 15. Evidence checklist and independent correction

- Record expected and actual test results, command output and links to applicable UI, API, data, denial or failure evidence.
- Include independently reproduced facts or calculations, reviewed changes, remaining limitations and owner decisions. Sanitize shared artifacts.
- Address findings and repeat impacted positive and negative cases. When repeated fixes leave a blocker, consolidate the remaining end-to-end invariant and test the corrected path for bypass.
- After review, pin tested commits and attach fresh sanitized Repomix for changed components, including the evaluator when applicable. Retain exact reviewed hashes for unchanged source and explain the carry-forward.

## 16. Risks, assumptions and stop conditions

A snapshot date may differ from the target commit. A quote expiry date is not a rental window. A quantity greater than one with one equipment ID proves at most one named unit. Keep unresolved access, dates and mapping visible and block the affected P01 entry when necessary. Stop affected work if a material source, access, architecture or business decision is unresolved and the approved fallback cannot satisfy phase scope.

## 17. Completion criteria and next dependency

EL-T01 passes with verified source and provider or an accepted mapping delta. The product and technical or repository owner review EL-K01, the engineering route, access scope and calendar decisions.

**Next dependency.** P01 starts from the reviewed readiness record, current pinned pair, approved test-data and access scope and calendar policy. Carry forward approved fallbacks and owners.

## 18. GitHub completion update

```markdown
### P00 completion submission — Nabeela
- Status and approved scope — [actual review status and demonstrated capability]
- Implemented or verified — [work item IDs and evidence links]
- Validation and regression — [case IDs, actual results and tested environment]
- Findings and limits — [remaining item, owner and next action]
- Source checkpoint — [commits, paired Repomix and evaluator evidence as applicable]
- Independent review and next dependency — [decision, owner and readiness]
```
