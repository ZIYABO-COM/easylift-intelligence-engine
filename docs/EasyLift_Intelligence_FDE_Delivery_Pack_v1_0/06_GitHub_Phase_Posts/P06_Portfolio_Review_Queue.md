# EasyLift Intelligence Engine | P06 — Portfolio Review Queue

**GitHub Discussion · Internal phase execution post · v1.0 · 7 November 2026**

Hi Team,

| Phase control | Value |
| --- | --- |
| Programme | Rental Contract Decision & Performance |
| Phase and track | P06 · Portfolio review |
| Developer | Nabeela |
| Status | Designed · execution pending |
| Predecessor | P05 reviewed closure |
| Requirements | EL-C04 · EL-FN07 |
| Rules | EL-R07–EL-R09 |
| Acceptance | EL-A06, EL-A07 |
| Guardrails | EL-G02–EL-G07, EL-G09–EL-G12 |
| Decisions to resolve | EL-D09, EL-D10 and approved queue rules |
| Primary validation | EL-T31 |

## 1. Strategic clarification

The queue groups actionable findings from already verified decision capabilities. It links a reviewer back to the relevant decision and authorized evidence.

## 2. Phase objective and business outcome

A reviewer can find authorized actionable decisions, see the next check and open the correct quotation revision or rental order with a stable and bounded list.

## 3. AI persona and accountable working model

Operations review engineer with scoped query, grouping, pagination and privacy testing skills. Nabeela implements. Management and the access owner approve actionable and visibility rules. Review the existing repository first. Present the concise implementation or verification plan and blockers before changing behavior.

## 4. Entry gate and previous-phase Repomix

Require reviewed P05 closure, current paired source and evaluator, approved eligibility, grouping, priority, field scope and workload bounds. Review the typed queue contract and examples before implementation.

Inspect the actual earlier finding sources and native decision routes in the latest Repomix. Preserve proven access, evidence and failure boundaries. The [source register](../08_Reference_Baseline/00_Source_and_Method_Register.md) identifies the supplied baseline. Use actual reviewed source and evidence for the phase. Record material drift before proceeding.

## 5. Mandatory feeder documents

| Document | Purpose |
| --- | --- |
| [01_Product_Bible.md](../01_Product_Bible/01_Product_Bible.md) | Product scope and human authority |
| [02_Requirements_and_Acceptance.md](../01_Product_Bible/02_Requirements_and_Acceptance.md) | Capability, rule and acceptance IDs |
| [00_Source_and_Method_Register.md](../08_Reference_Baseline/00_Source_and_Method_Register.md) | Mandatory source provenance and reference fingerprints |
| [01_Business_Process_Guide.md](../02_Feeder_Documents/01_Business_Process_Guide.md) | Business sequence and accountable roles |
| [04_Decision_Rulebook.md](../02_Feeder_Documents/04_Decision_Rulebook.md) | Deterministic behavior and supported fallbacks |
| [05_Identity_Permissions_and_Field_Scope.md](../02_Feeder_Documents/05_Identity_Permissions_and_Field_Scope.md) | Record, field and derived-output scope |
| [06_Business_Scenarios_and_Oracles.md](../02_Feeder_Documents/06_Business_Scenarios_and_Oracles.md) | Worked cases and independent expectations |
| [02_API_and_Engine_Contracts.md](../03_Architecture/02_API_and_Engine_Contracts.md) | Versioned interface and semantic validation |
| [04_Deployment_and_Operations.md](../03_Architecture/04_Deployment_and_Operations.md) | Private caller, bounds, failure and disablement |
| [03_Release_and_Rollback_Gates.md](../07_Validation_and_Evidence/03_Release_and_Rollback_Gates.md) | Release or equivalent capability gates |
| [02_UI_and_Business_Reference_Pack.md](../02_Feeder_Documents/02_UI_and_Business_Reference_Pack.md) | Native screens and states |
| [01_Engineering_and_Security_Guardrails.md](../04_Engineering_Guardrails/01_Engineering_and_Security_Guardrails.md) | Enforceable controls and protected behavior |
| [01_Execution_Protocol.md](../05_Execution/01_Execution_Protocol.md) | Phase execution and reviewed source handoff |
| [02_Phase_Delivery_Map.md](../05_Execution/02_Phase_Delivery_Map.md) | Phase entry, boundaries and exit |
| [02_Acceptance_and_Regression_Matrix.md](../07_Validation_and_Evidence/02_Acceptance_and_Regression_Matrix.md) | Assigned cases and expected outcomes |
| [01_Validation_and_Evidence_Standard.md](../07_Validation_and_Evidence/01_Validation_and_Evidence_Standard.md) | Evidence and full-path invariant review |
| [04_Evidence_and_Closure_Templates.md](../07_Validation_and_Evidence/04_Evidence_and_Closure_Templates.md) | Copyable evidence and closure records |

When issuing the Discussion, attach the active documents or use approved repository permalinks. The filenames identify the corresponding files in the delivery pack.

## 6. UI and business reference

Use the later portfolio surface from the UI reference pack. Use actionable groups, reason and next reviewer, scoped counts and existing links. Confirm empty, unavailable and restricted behavior separately. Use the existing EasyLift style and authorized source routes.

## 7. Phase boundary

### Included

- Typed read-only queue for approved actionable quotation and rental-order findings.
- Scope-first grouping, stable pagination and evidence navigation.
- Portfolio role differential and programme handover.

### Excluded

- Task assignment, scheduled persistence, external actions and general dashboard expansion.

### Do Not Change

Preserve all source decisions, reader boundary and ERP transaction authority. Scoped findings cannot reveal protected information through ranks, counts, reasons or links.

## 8. Technical design expectations

| Surface | Technical expectation and approved change |
| --- | --- |
| Database and query | Apply access before projecting, grouping or counting. Use bounded reads, approved eligibility and deterministic tie-breakers. |
| API | Define scoped filters, paging and evidence contract. Expose partial or unavailable separately from verified empty. |
| UI | Open exact authorized decision, retain context, and keep native workflows available during queue failure. |

Check the confirmed provider and reusable application paths. Human users make decisions in the existing ERP workflow. The deterministic engine evaluates permitted facts under the approved rules.

## 9. Ordered execution

1. **Define actionable eligibility and contract** — Review candidate finding sources, grouping anchor, reason, reviewing function and stable ordering with a permitted tie-breaker.

2. **Scope before grouping and pagination** — Resolve authorized anchor and fields first. Derive counts and ordering from permitted findings only.

3. **Build native review experience** — Render loading, verified empty, degraded and partial cases. Navigate to the exact permitted source decision.

4. **Prove bounded operation and close handover** — Exercise EL-S12, concurrent and paged requests, dependency failure and prior decision regression. Record release scope, owner and residual limits.

## 10. Build, run, API and data verification

Build and run queue, detail and regression in the approved environment. Prove actionable grouping, non-actionable exclusion, stable paging, authorized links and bounded workload. Record exact commands, environment, tested revisions, provider and the applicable contract and policy versions. Use only approved test data and access.

## 11. Master AI execution prompt

```text
Act as the phase engineer described in this post and assist Nabeela.
Read this full post, its mandatory feeders, the paired current Server and Client
Repomix, and the reviewed predecessor closure when applicable.
Inspect the matching repository and report actual touch points, reusable code,
scope boundaries, missing inputs and a concise verification plan.

Implement the authorized read-only queue from implemented findings. Review typed contract, actionability and priority with owners before code. Enforce access before grouping, counting, sorting, paging and linking. Prove leakage resistance, bounded failure, navigation and prior decision regression. Submit source checkpoints and final handover evidence.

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
| EL-W06-01 | Review phase entry | Reviewed baseline, scope and dependency record | EL-T31 |
| EL-W06-02 | Define actionable eligibility and contract | Approved queue semantics and typed fixtures | EL-T31 |
| EL-W06-03 | Scope before grouping and pagination | Scoped query and negative cross-role proof | EL-T31 |
| EL-W06-04 | Build native review experience | Native queue and evidence navigation | EL-T31 |
| EL-W06-05 | Prove bounded operation and close handover | EL-T31, regression, operational and closure evidence | EL-T31 |
| EL-W06-06 | Review and close | Reviewed evidence, source checkpoint and next dependency | EL-T31 |

## 13. Validation checklist and negative scenarios

| Check | Trace | Scenario | Expected evidence |
| --- | --- | --- | --- |
| EL-T31 | EL-C04, EL-A06, EL-A07, EL-S12 | One quote with multiple actionable findings, a separate non-actionable order and a narrower role | Group by authorized decision, link correct evidence, exclude non-actionable item and prevent leakage through counts, priority or reasons. |

## 14. Regression and invariant review

Vary only restricted inputs. Compare visible counts, ranking, reasons, pagination, text and links for the narrower role. Test no-write, alternate route, dependency failure and previous decision views. Trace the affected path from entry and server authorization through scoped reads, rule and output validation to the visible result. Check alternate paths, stale state, duplication or concurrent requests and source failure where applicable.

## 15. Evidence checklist and independent correction

- Record expected and actual test results, command output and links to applicable UI, API, data, denial or failure evidence.
- Include independently reproduced facts or calculations, reviewed changes, remaining limitations and owner decisions. Sanitize shared artifacts.
- Address findings and repeat impacted positive and negative cases. When repeated fixes leave a blocker, consolidate the remaining end-to-end invariant and test the corrected path for bypass.
- After review, pin tested commits and attach fresh sanitized Repomix for changed components, including the evaluator when applicable. Retain exact reviewed hashes for unchanged source and explain the carry-forward.

## 16. Risks, assumptions and stop conditions

Computing order or totals before access can leak hidden findings. A failed or bounded read cannot establish an empty portfolio. Stable ordering requires an approved and permitted tie-breaker. Stop affected work if a material source, access, architecture or business decision is unresolved and the approved fallback cannot satisfy phase scope.

## 17. Completion criteria and next dependency

EL-T31 and applicable access, no-write, linkage, workflow and reliability regression pass. Review equivalent release gates and record the final programme handover.

**Next dependency.** Hand over accepted capability scope, operational owner, known limitations, reviewed source checkpoints and approved follow-up work.

## 18. GitHub completion update

```markdown
### P06 completion submission — Nabeela
- Status and approved scope — [actual review status and demonstrated capability]
- Implemented or verified — [work item IDs and evidence links]
- Validation and regression — [case IDs, actual results and tested environment]
- Findings and limits — [remaining item, owner and next action]
- Source checkpoint — [commits, paired Repomix and evaluator evidence as applicable]
- Independent review and next dependency — [decision, owner and readiness]
```
