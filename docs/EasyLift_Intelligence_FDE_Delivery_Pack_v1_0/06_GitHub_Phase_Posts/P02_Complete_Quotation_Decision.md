# EasyLift Intelligence Engine | P02 — Complete Quotation Decision

**GitHub Discussion · Internal phase execution post · v1.0 · 7 November 2026**

Hi Team,

| Phase control | Value |
| --- | --- |
| Programme | Rental Contract Decision & Performance |
| Phase and track | P02 · First release integrated candidate |
| Developer | Nabeela |
| Status | Designed · execution pending |
| Predecessor | P01 reviewed closure |
| Requirements | EL-C01 · EL-FN01–EL-FN04 |
| Rules | EL-R01–EL-R05, EL-R07–EL-R09 |
| Acceptance | EL-A01 readiness, EL-A02, EL-A03, EL-A07 |
| Guardrails | EL-G02–EL-G03, EL-G05–EL-G11 |
| Decisions to resolve | EL-D01–EL-D06, EL-D09 |
| Primary validation | EL-T07, EL-T08, EL-T09, EL-T10, EL-T11, EL-T12, EL-T14, EL-T22, EL-T23 |

## 1. Strategic clarification

Extend the reviewed P01 native path to compare all supported supply options and explain conditions. An operations constraint and financial readiness are different decision dimensions.

## 2. Phase objective and business outcome

The reviewer can compare owned, investor, supplier and mixed fulfilment where supported, see coverage and conditions, and inspect allowed comparable costs and exposure.

## 3. AI persona and accountable working model

Rental decision-engine engineer with deterministic scheduling, financial reconciliation and permission-aware UI skills. Nabeela implements. Operations, Procurement and Finance verify policy and oracle results. Review the existing repository first. Present the concise implementation or verification plan and blockers before changing behavior.

## 4. Entry gate and previous-phase Repomix

Require reviewed P01 closure, current paired source plus evaluator, approved scope for supply, calendar, readiness and finance and a permitted fixture dataset. Record the accepted fallback for each open policy.

Reconcile P01’s reviewed implementation, contract fixtures, read-only evidence and current source. Extend its native route and scoped boundary. Preserve prior behavior unless an approved feeder amendment governs the change. The [source register](../08_Reference_Baseline/00_Source_and_Method_Register.md) identifies the supplied baseline. Use actual reviewed source and evidence for the phase. Record material drift before proceeding.

## 5. Mandatory feeder documents

| Document | Purpose |
| --- | --- |
| [01_Product_Bible.md](../01_Product_Bible/01_Product_Bible.md) | Product scope and human authority |
| [02_Requirements_and_Acceptance.md](../01_Product_Bible/02_Requirements_and_Acceptance.md) | Capability, rule and acceptance IDs |
| [00_Source_and_Method_Register.md](../08_Reference_Baseline/00_Source_and_Method_Register.md) | Mandatory source provenance and reference fingerprints |
| [01_Business_Process_Guide.md](../02_Feeder_Documents/01_Business_Process_Guide.md) | Business sequence and accountable roles |
| [03_Domain_and_Data_Guide.md](../02_Feeder_Documents/03_Domain_and_Data_Guide.md) | Verified joins, fields and open source assumptions |
| [04_Decision_Rulebook.md](../02_Feeder_Documents/04_Decision_Rulebook.md) | Deterministic behavior and supported fallbacks |
| [05_Identity_Permissions_and_Field_Scope.md](../02_Feeder_Documents/05_Identity_Permissions_and_Field_Scope.md) | Record, field and derived-output scope |
| [06_Business_Scenarios_and_Oracles.md](../02_Feeder_Documents/06_Business_Scenarios_and_Oracles.md) | Worked cases and independent expectations |
| [03_Discovery_and_Decision_Register.md](../05_Execution/03_Discovery_and_Decision_Register.md) | Open business decisions and approved fallbacks |
| [03_Read_Projections_and_Evidence.md](../03_Architecture/03_Read_Projections_and_Evidence.md) | Read grain, coverage and evidence keys |
| [02_API_and_Engine_Contracts.md](../03_Architecture/02_API_and_Engine_Contracts.md) | Versioned interface and semantic validation |
| [02_UI_and_Business_Reference_Pack.md](../02_Feeder_Documents/02_UI_and_Business_Reference_Pack.md) | Native screens and states |
| [01_Engineering_and_Security_Guardrails.md](../04_Engineering_Guardrails/01_Engineering_and_Security_Guardrails.md) | Enforceable controls and protected behavior |
| [01_Execution_Protocol.md](../05_Execution/01_Execution_Protocol.md) | Phase execution and reviewed source handoff |
| [02_Phase_Delivery_Map.md](../05_Execution/02_Phase_Delivery_Map.md) | Phase entry, boundaries and exit |
| [02_Acceptance_and_Regression_Matrix.md](../07_Validation_and_Evidence/02_Acceptance_and_Regression_Matrix.md) | Assigned cases and expected outcomes |
| [01_Validation_and_Evidence_Standard.md](../07_Validation_and_Evidence/01_Validation_and_Evidence_Standard.md) | Evidence and full-path invariant review |
| [04_Evidence_and_Closure_Templates.md](../07_Validation_and_Evidence/04_Evidence_and_Closure_Templates.md) | Copyable evidence and closure records |

When issuing the Discussion, attach the active documents or use approved repository permalinks. The filenames identify the corresponding files in the delivery pack.

## 6. UI and business reference

Use EL-UI01 and the worked two-unit state. Show verified, conditional and unassigned quantity by interval. Scope amounts and evidence before presentation. Check keyboard use, narrow view, date/revision races and missing costs. Use the existing EasyLift style and authorized source routes.

## 7. Phase boundary

### Included

- Approved investor, supplier and mixed supply, availability and readiness by time segment.
- Comparable scoped cost facts and separate customer exposure.
- Complete evidence, partial/unavailable UI states and negative scope verification.

### Excluded

- Staging enablement, order performance, extension, portfolio and transaction automation.
- Unsupported financial rankings, unapproved cost components and unsupported supply classes.

### Do Not Change

Preserve P01 contract/version behavior, native quote actions, scoped reader and private evaluator. Keep unapproved policy outcomes bounded and keep ERP state unchanged.

## 8. Technical design expectations

| Surface | Technical expectation and approved change |
| --- | --- |
| Database | Add approved, deduplicated supplier and cost projections. Verify currency, tax, period and linked customer exposure. |
| API and engine | Extend the versioned evaluation within approved scope. Preserve deterministic reason and quantity semantics. Align examples and schema after any approved change. |
| UI | Compare options on the quotation detail with reasons and evidence. Respect field scope for total, rank, ordering, counts and links. |

Check the confirmed provider and reusable application paths. Human users make decisions in the existing ERP workflow. The deterministic engine evaluates permitted facts under the approved rules.

## 9. Ordered execution

1. **Add supported supply projections** — Separate owned, investor and supplier source facts and link the same supplier sub-rental only once across quote and order.

2. **Reproduce time and coverage** — Split the interval at confirmed commitment boundaries. Apply fit, site, operator, maintenance and supplier conditions where approved.

3. **Reconcile cost and exposure** — Align commercial basis, preserve unknown cost, compute scoped customer exposure separately and validate with Finance-approved examples.

4. **Prove permission and usable comparison** — Compare broad and narrow roles on changed restricted inputs. Complete evidence, failure and accessible native states.

## 10. Build, run, API and data verification

Build and exercise the full native path using controlled fixtures. Reproduce the two-unit comparison, known-cost and exposure independently. Test source truncation, stale, failure and verified zero. Record exact commands, environment, tested revisions, provider and the applicable contract and policy versions. Use only approved test data and access.

## 11. Master AI execution prompt

```text
Act as the phase engineer described in this post and assist Nabeela.
Read this full post, its mandatory feeders, the paired current Server and Client
Repomix, and the reviewed predecessor closure when applicable.
Inspect the matching repository and report actual touch points, reusable code,
scope boundaries, missing inputs and a concise verification plan.

Extend P01 into the integrated native quotation decision. Use confirmed supply links, unique per-interval capacity and approved monetary basis. Compute only from authorized facts. Independently reproduce material values, run differential restricted-role and failure checks, and submit the integrated candidate and scope limits for P03.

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
| EL-W02-01 | Review phase entry | Reviewed baseline, scope and dependency record | EL-T07, EL-T08, EL-T09, EL-T10, EL-T11, EL-T12, EL-T14, EL-T22, EL-T23 |
| EL-W02-02 | Add supported supply projections | Scoped source mappings and deduplication test | EL-T08 |
| EL-W02-03 | Reproduce time and coverage | Independent EL-S01 and EL-S04 reproduction | EL-T07, EL-T09, EL-T12 |
| EL-W02-04 | Reconcile cost and exposure | Known-cost comparison and exposure oracle | EL-T10, EL-T11 |
| EL-W02-05 | Prove permission and usable comparison | Negative role comparisons and UI/API captures | EL-T14, EL-T22, EL-T23 |
| EL-W02-06 | Review and close | Reviewed evidence, source checkpoint and next dependency | EL-T07, EL-T08, EL-T09, EL-T10, EL-T11, EL-T12, EL-T14, EL-T22, EL-T23 |

## 13. Validation checklist and negative scenarios

| Check | Trace | Scenario | Expected evidence |
| --- | --- | --- | --- |
| EL-T07 | EL-G06, EL-A02, EL-S01 | Two units needed concurrently. One owned unit has a confirmed conflict. Supplier can provide the second unit only if confirmed. | Owned plan is infeasible for the requested start. Mixed plan is conditional with one verified and one conditional unit. Coverage, intervals and evidence match independent calculation. |
| EL-T08 | EL-G06, EL-A02, EL-S04 | Quantity two with one equipment ID. Repeat the same unit in concurrent claims and link the same sub-rental to two anchors. | Count the serialized unit and supplier capacity once for the assessed scope. Uncovered quantity remains visible. |
| EL-T09 | EL-G06, EL-G07, EL-A02 | Approved date policy with adjacent boundaries, open end, same-day turnaround and relevant maintenance, driver or site conditions | Exact boundary outcomes follow the approved calendar. Unknown release or readiness cannot become verified coverage. |
| EL-T10 | EL-G08, EL-A03, EL-S05 | Compare 18,000 known costs plus unknown transport against comparable 20,000 | Show authorized known costs and missing transport. Withhold cheapest-option ranking. Repeat with conflicting tax or currency basis and with a true zero. |
| EL-T11 | EL-G08, EL-A03, EL-S06 | Confirmed 10,000, linked payments 3,000, confirmed applied credits 1,000, unallocated receipt 500 | Independently reproduce 6,000 current and overdue for the sample. Show unallocated receipt separately where permitted. A missing approval blocks credit advice. |
| EL-T12 | EL-G07, EL-A03, EL-S08 | Separate stale, truncated, missing, failed and complete source reads | Preserve each state, and permit a zero or complete result only from verified coverage. A successful read with missing business facts can yield 200 insufficient evidence. |
| EL-T14 | EL-G03, EL-A07, EL-S07 | Compare two fixtures that differ only in a restricted rate or customer exposure. Run the broad role before and after the narrow role. | Narrow-role outputs reveal no restricted values or dependent differences in plan order, rank, totals, counts, reason or links. Normalize only explicitly approved volatile metadata. |
| EL-T22 | EL-G09, EL-A01 | Native quote view compares both plans, shows dates and revision, and opens evidence | Reviewer can locate the affected line and window, distinguish verified versus conditional coverage, and open an allowed source. Record UI and network evidence. |
| EL-T23 | EL-G09, EL-G10, EL-A07 | Exercise loading, errors, revision conflict, narrow viewport, keyboard and request race | Preserve quote usability and accessible status. Ignore superseded results and offer appropriate recovery. |

## 14. Regression and invariant review

Re-run P01’s shape-valid unsafe response checks and affected auth, evidence and owned-unit cases. Compare narrow-role outputs when only a restricted input changes, including sort, reason, totals and links. Trace the affected path from entry and server authorization through scoped reads, rule and output validation to the visible result. Check alternate paths, stale state, duplication or concurrent requests and source failure where applicable.

## 15. Evidence checklist and independent correction

- Record expected and actual test results, command output and links to applicable UI, API, data, denial or failure evidence.
- Include independently reproduced facts or calculations, reviewed changes, remaining limitations and owner decisions. Sanitize shared artifacts.
- Address findings and repeat impacted positive and negative cases. When repeated fixes leave a blocker, consolidate the remaining end-to-end invariant and test the corrected path for bypass.
- After review, pin tested commits and attach fresh sanitized Repomix for changed components, including the evaluator when applicable. Retain exact reviewed hashes for unchanged source and explain the carry-forward.

## 16. Risks, assumptions and stop conditions

Supplier interest is conditional capacity. Duplicated equipment or sub-rental records can inflate availability. Missing transport, currency or tax basis can change ranking. Withhold the corresponding conclusion until evidence supports it. Stop affected work if a material source, access, architecture or business decision is unresolved and the approved fallback cannot satisfy phase scope.

## 17. Completion criteria and next dependency

Primary P02 tests and affected P01 regressions pass. Independent review accepts the integrated quotation candidate, approved policy scope, covered fallback behavior and recorded limits.

**Next dependency.** P03 receives the tested integrated candidate, source checkpoint, staging path and approved business-case route.

## 18. GitHub completion update

```markdown
### P02 completion submission — Nabeela
- Status and approved scope — [actual review status and demonstrated capability]
- Implemented or verified — [work item IDs and evidence links]
- Validation and regression — [case IDs, actual results and tested environment]
- Findings and limits — [remaining item, owner and next action]
- Source checkpoint — [commits, paired Repomix and evaluator evidence as applicable]
- Independent review and next dependency — [decision, owner and readiness]
```
