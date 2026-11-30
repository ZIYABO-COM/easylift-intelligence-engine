# EasyLift Intelligence Engine | P05 — Extension and Renewal

**GitHub Discussion · Internal phase execution post · v1.0 · 7 November 2026**

Hi Team,

| Phase control | Value |
| --- | --- |
| Programme | Rental Contract Decision & Performance |
| Phase and track | P05 · Order lifecycle |
| Developer | Nabeela |
| Status | Designed · execution pending |
| Predecessor | P04 reviewed closure |
| Requirements | EL-C03 · EL-FN06 |
| Rules | EL-R01–EL-R04, EL-R07–EL-R09 |
| Acceptance | EL-A03, EL-A05, EL-A07 |
| Guardrails | EL-G02–EL-G10 |
| Decisions to resolve | EL-D02–EL-D05, EL-D08–EL-D10 |
| Primary validation | EL-T30 |

## 1. Strategic clarification

P04 supplies supported performance evidence. A proposed extension is a separate decision and may conflict with a future job even where the current rental is performing well.

## 2. Phase objective and business outcome

The reviewer can compare a proposed additional window with confirmed commitments, readiness and known order performance, and see the permitted next decision or missing prerequisite.

## 3. AI persona and accountable working model

Rental extension engineer with interval, effective-term and native UI skills. Nabeela implements. Commercial and Operations verify calendar, readiness and conflict policies. Review the existing repository first. Present the concise implementation or verification plan and blockers before changing behavior.

## 4. Entry gate and previous-phase Repomix

Require reviewed P04 closure, current paired source and evaluator evidence, verified order terms and approved date, commitment and visibility rules. Review the typed extension contract and fixtures before implementation.

Inspect the current paired Repomix and prior source checkpoints. Keep the order and quote contracts and existing evaluation behavior stable. The [source register](../08_Reference_Baseline/00_Source_and_Method_Register.md) identifies the supplied baseline. Use actual reviewed source and evidence for the phase. Record material drift before proceeding.

## 5. Mandatory feeder documents

| Document | Purpose |
| --- | --- |
| [01_Product_Bible.md](../01_Product_Bible/01_Product_Bible.md) | Product scope and human authority |
| [02_Requirements_and_Acceptance.md](../01_Product_Bible/02_Requirements_and_Acceptance.md) | Capability, rule and acceptance IDs |
| [00_Source_and_Method_Register.md](../08_Reference_Baseline/00_Source_and_Method_Register.md) | Mandatory source provenance and reference fingerprints |
| [01_Business_Process_Guide.md](../02_Feeder_Documents/01_Business_Process_Guide.md) | Business sequence and accountable roles |
| [03_Domain_and_Data_Guide.md](../02_Feeder_Documents/03_Domain_and_Data_Guide.md) | Verified joins, fields and open source assumptions |
| [04_Decision_Rulebook.md](../02_Feeder_Documents/04_Decision_Rulebook.md) | Deterministic behavior and supported fallbacks |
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

Use EL-UI02 for a distinct proposed extension view on the actual order. Show the existing term, proposed additional dates, affected conflict interval and available performance. Label incomplete or stale information. Use the existing EasyLift style and authorized source routes.

## 7. Phase boundary

### Included

- Typed read-only extension preview, additional-window conflict and supported alternatives.
- Scoped reuse of verified performance and commercial facts.

### Excluded

- Scheduling and reservation actions, automated renewal or repricing, and portfolio queue.

### Do Not Change

Preserve the original rental order and native transaction authority. Preserve prior quote and performance views and keep scenario state transient.

## 8. Technical design expectations

| Surface | Technical expectation and approved change |
| --- | --- |
| Database | Use authorized existing order evidence and independent future commitments with approved interval boundaries. |
| API and evaluator | Review separate typed extension request/result. Reuse coverage semantics with explicit additional-window provenance and no ERP write. |
| UI | Show original and proposed dates, conflict, supported alternatives and authorized history on order detail. |

Check the confirmed provider and reusable application paths. Human users make decisions in the existing ERP workflow. The deterministic engine evaluates permitted facts under the approved rules.

## 9. Ordered execution

1. **Bind scenario and baseline** — Select the current effective order period, keep proposed dates separate, and validate the approved calendar and turnaround.

2. **Evaluate confirmed overlap** — Check the additional window against other confirmed commitments and applicable readiness. Show the conflicting segment and approved conditional alternatives.

3. **Expose supported history** — Reuse P04 facts and applicable scoped economics. Mark incomplete history or cost separately.

4. **Verify native experience and unchanged terms** — Exercise revised scenario dates, stale evidence, access denial and source failure. Compare business records and prior views.

## 10. Build, run, API and data verification

Build and run the typed extension flow in the approved environment. Reproduce the independent commitment conflict and missing release and cost cases. Check authorized links and revision/current state. Record exact commands, environment, tested revisions, provider and the applicable contract and policy versions. Use only approved test data and access.

## 11. Master AI execution prompt

```text
Act as the phase engineer described in this post and assist Nabeela.
Read this full post, its mandatory feeders, the paired current Server and Client
Repomix, and the reviewed predecessor closure when applicable.
Inspect the matching repository and report actual touch points, reusable code,
scope boundaries, missing inputs and a concise verification plan.

Implement a distinct read-only extension scenario over the verified order baseline. Confirm calendar and typed contract before coding. Compare only the additional window with confirmed independent commitments and supported history. Preserve original terms and existing ERP authority. Run the conflict, uncertainty, authorization and regression cases and return verified evidence.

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
| EL-W05-01 | Review phase entry | Reviewed baseline, scope and dependency record | EL-T30 |
| EL-W05-02 | Bind scenario and baseline | Versioned scenario contract and baseline trace | EL-T30 |
| EL-W05-03 | Evaluate confirmed overlap | Independent EL-S11 overlap result | EL-T30 |
| EL-W05-04 | Expose supported history | Permitted performance comparison with known limits | EL-T30 |
| EL-W05-05 | Verify native experience and unchanged terms | Native UI/API evidence and no-write regression | EL-T30 |
| EL-W05-06 | Review and close | Reviewed evidence, source checkpoint and next dependency | EL-T30 |

## 13. Validation checklist and negative scenarios

| Check | Trace | Scenario | Expected evidence |
| --- | --- | --- | --- |
| EL-T30 | EL-C03, EL-A03, EL-A05, EL-S11 | Proposed extension overlaps an independent confirmed booking | Show the conflicting interval and separately supported actual performance. Offer changed dates or eligible replacement only with evidence. |

## 14. Regression and invariant review

Repeat affected quote and performance cases. Verify correct inclusion of the independent future booking, boundary/date variants, access scope and unchanged rental terms after repeated previews. Trace the affected path from entry and server authorization through scoped reads, rule and output validation to the visible result. Check alternate paths, stale state, duplication or concurrent requests and source failure where applicable.

## 15. Evidence checklist and independent correction

- Record expected and actual test results, command output and links to applicable UI, API, data, denial or failure evidence.
- Include independently reproduced facts or calculations, reviewed changes, remaining limitations and owner decisions. Sanitize shared artifacts.
- Address findings and repeat impacted positive and negative cases. When repeated fixes leave a blocker, consolidate the remaining end-to-end invariant and test the corrected path for bypass.
- After review, pin tested commits and attach fresh sanitized Repomix for changed components, including the evaluator when applicable. Retain exact reviewed hashes for unchanged source and explain the carry-forward.

## 16. Risks, assumptions and stop conditions

Uncertain return does not establish release. A same-day date boundary needs approved semantics. Missing cost or past terms prevents a supported definitive comparison. Stop affected work if a material source, access, architecture or business decision is unresolved and the approved fallback cannot satisfy phase scope.

## 17. Completion criteria and next dependency

EL-T30 and applicable regression pass, with independent conflict reproduction and equivalent release gates for approved scope.

**Next dependency.** P06 consumes the reviewed quotation, order and extension findings with approved actionable criteria and visibility.

## 18. GitHub completion update

```markdown
### P05 completion submission — Nabeela
- Status and approved scope — [actual review status and demonstrated capability]
- Implemented or verified — [work item IDs and evidence links]
- Validation and regression — [case IDs, actual results and tested environment]
- Findings and limits — [remaining item, owner and next action]
- Source checkpoint — [commits, paired Repomix and evaluator evidence as applicable]
- Independent review and next dependency — [decision, owner and readiness]
```
