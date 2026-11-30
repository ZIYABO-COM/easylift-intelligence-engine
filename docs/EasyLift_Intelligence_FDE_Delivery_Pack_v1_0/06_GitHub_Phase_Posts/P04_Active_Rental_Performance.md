# EasyLift Intelligence Engine | P04 — Active Rental Performance

**GitHub Discussion · Internal phase execution post · v1.0 · 7 November 2026**

Hi Team,

| Phase control | Value |
| --- | --- |
| Programme | Rental Contract Decision & Performance |
| Phase and track | P04 · Order lifecycle |
| Developer | Nabeela |
| Status | Designed · execution pending |
| Predecessor | P03 reviewed closure |
| Requirements | EL-C02 · EL-FN05 |
| Rules | EL-R01, EL-R04, EL-R06–EL-R09 |
| Acceptance | EL-A03, EL-A04, EL-A07 |
| Guardrails | EL-G02–EL-G11 |
| Decisions to resolve | EL-D07–EL-D10 |
| Primary validation | EL-T28, EL-T29 |

## 1. Strategic clarification

The approved quotation baseline establishes the read-only decision path. P04 uses the same boundaries to review an order’s actual performance at an effective period.

## 2. Phase objective and business outcome

Operations and Finance can compare agreed terms with supported deployment, approved work, billing, collections and attributable costs, and can distinguish a verified gap from pending reconciliation.

## 3. AI persona and accountable working model

Rental performance engineer with evidence reconciliation, typed relational joins and native workflow experience. Nabeela implements. Commercial and Finance verify effective terms and applicable billing. Review the existing repository first. Present the concise implementation or verification plan and blockers before changing behavior.

## 4. Entry gate and previous-phase Repomix

Require P03 closure and the approved released or separately authorized source baseline. Confirm historical term evidence, billing definitions, scoped data access and independent Finance validation. Review the typed order contract before implementation.

Inspect the latest reviewed Server/Client pair and evaluator evidence. Pin the current quote behavior and contract tests. Compare the actual order, mobilization and invoice paths with the feeder. The [source register](../08_Reference_Baseline/00_Source_and_Method_Register.md) identifies the supplied baseline. Use actual reviewed source and evidence for the phase. Record material drift before proceeding.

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

Use EL-UI02 in rental-order detail. Show effective terms, delivery, approved work, draft/confirmed billing, supported amounts and precise evidence. Preserve source order actions and quote review. Use the existing EasyLift style and authorized source routes.

## 7. Phase boundary

### Included

- Effective order-period and delivery assessment.
- Typed invoice, alternate coverage, collections and attributable cost reconciliation.
- Native order evidence and independent verification.

### Excluded

- Extension scenarios, portfolio queue and write actions.
- Profitability beyond verified attribution or unsupported historical comparisons.

### Do Not Change

Preserve the quotation contract and native order, billing and approval authority. Use additive scoped reads and separate assessment states from ERP states.

## 8. Technical design expectations

| Surface | Technical expectation and approved change |
| --- | --- |
| Database | Project order, mobilization, timesheet and typed invoice links and service periods. Use verified supplier and cost attribution only. |
| API and evaluator | Review separate typed request/result and exact evidence grain. Distinguish draft, confirmed, alternate, unresolved and verified gap. |
| UI | Use the existing rental-order detail. Show policy limits and permitted source links and next check. |

Check the confirmed provider and reusable application paths. Human users make decisions in the existing ERP workflow. The deterministic engine evaluates permitted facts under the approved rules.

## 9. Ordered execution

1. **Establish effective obligation** — Resolve the selected order, applicable term revision, period and coverage expectations. Mark a missing historical baseline explicitly.

2. **Reconcile operational and billing sources** — Join typed record identities and periods. Compare deployment and approved work with eligible invoices and alternate paths.

3. **Separate performance from unsupported economics** — Show draft billing, confirmed coverage and collections separately. Attribute costs once using approved basis and scope.

4. **Integrate and verify native order view** — Render relevant period, reason and next check. Validate unauthorized, partial and unavailable states and preserve quote flow.

## 10. Build, run, API and data verification

Build and verify the typed order assessment through native UI and authorized API. Reproduce alternate coverage, draft-only, verified gap and missing-attribution cases using allowed fixtures. Confirm effective period and billing policy. Record exact commands, environment, tested revisions, provider and the applicable contract and policy versions. Use only approved test data and access.

## 11. Master AI execution prompt

```text
Act as the phase engineer described in this post and assist Nabeela.
Read this full post, its mandatory feeders, the paired current Server and Client
Repomix, and the reviewed predecessor closure when applicable.
Inspect the matching repository and report actual touch points, reusable code,
scope boundaries, missing inputs and a concise verification plan.

Implement the read-only native order assessment against effective terms and typed source links. Review the new order contract before code. Distinguish alternate confirmed billing, drafts, reconciliation and verified shortfalls. Preserve quotation and native ERP authority. Independently reproduce the material cases and stop affected claims where terms, link or attribution evidence is missing.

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
| EL-W04-01 | Review phase entry | Reviewed baseline, scope and dependency record | EL-T28, EL-T29 |
| EL-W04-02 | Establish effective obligation | Effective-term trace and scoped contract | EL-T28 |
| EL-W04-03 | Reconcile operational and billing sources | Provider projection and reconciliation evidence | EL-T28, EL-T29 |
| EL-W04-04 | Separate performance from unsupported economics | Independent calculation and review-needed case | EL-T29 |
| EL-W04-05 | Integrate and verify native order view | Order screenshot, API cases and regression evidence | EL-T28, EL-T29 |
| EL-W04-06 | Review and close | Reviewed evidence, source checkpoint and next dependency | EL-T28, EL-T29 |

## 13. Validation checklist and negative scenarios

| Check | Trace | Scenario | Expected evidence |
| --- | --- | --- | --- |
| EL-T28 | EL-C02, EL-A04, EL-S09 | Missing direct timesheet invoice with a verified alternate confirmed rental-order invoice | Confirm matching obligation, customer, scope and period. Clear the false gap. With incomplete linkage, return reconciliation required. |
| EL-T29 | EL-C02, EL-A03, EL-A04, EL-S10 | Draft-only invoice, verified zero confirmed coverage, and incomplete supplier cost attribution | Distinguish pending and verified gap. Quantify only with approved obligation, comparable basis and complete coverage. Missing cost remains visible. |

## 14. Regression and invariant review

Repeat affected quotation, auth, no-write and failure tests. Verify mismatched invoice type, ID, customer, period or obligation cannot create coverage. Search alternate query routes for visibility bypass. Trace the affected path from entry and server authorization through scoped reads, rule and output validation to the visible result. Check alternate paths, stale state, duplication or concurrent requests and source failure where applicable.

## 15. Evidence checklist and independent correction

- Record expected and actual test results, command output and links to applicable UI, API, data, denial or failure evidence.
- Include independently reproduced facts or calculations, reviewed changes, remaining limitations and owner decisions. Sanitize shared artifacts.
- Address findings and repeat impacted positive and negative cases. When repeated fixes leave a blocker, consolidate the remaining end-to-end invariant and test the corrected path for bypass.
- After review, pin tested commits and attach fresh sanitized Repomix for changed components, including the evaluator when applicable. Retain exact reviewed hashes for unchanged source and explain the carry-forward.

## 16. Risks, assumptions and stop conditions

A current mutable order may not prove historic terms. Missing timesheet-to-invoice link may have alternate order billing. Unattributed supplier bills cannot support a contract total. Stop affected work if a material source, access, architecture or business decision is unresolved and the approved fallback cannot satisfy phase scope.

## 17. Completion criteria and next dependency

EL-T28 and EL-T29 and applicable regression pass. Review accepts the order-period, cost and authorization boundaries and the equivalent release evidence for declared scope.

**Next dependency.** P05 starts from the reviewed performance evidence, effective-term scope and current source. Confirm additional-window and commitment rules first.

## 18. GitHub completion update

```markdown
### P04 completion submission — Nabeela
- Status and approved scope — [actual review status and demonstrated capability]
- Implemented or verified — [work item IDs and evidence links]
- Validation and regression — [case IDs, actual results and tested environment]
- Findings and limits — [remaining item, owner and next action]
- Source checkpoint — [commits, paired Repomix and evaluator evidence as applicable]
- Independent review and next dependency — [decision, owner and readiness]
```
