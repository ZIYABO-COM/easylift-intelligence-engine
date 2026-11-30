# EasyLift Intelligence Engine | P01 — Native Owned-Fleet Quotation Preview

**GitHub Discussion · Internal phase execution post · v1.0 · 7 November 2026**

Hi Team,

| Phase control | Value |
| --- | --- |
| Programme | Rental Contract Decision & Performance |
| Phase and track | P01 · First release engineering slice |
| Developer | Nabeela |
| Status | Designed · execution pending |
| Predecessor | P00 reviewed closure |
| Requirements | EL-C01 · EL-FN01 and initial EL-FN02/04 |
| Rules | EL-R01–EL-R03, EL-R07–EL-R09 |
| Acceptance | EL-A01 readiness, EL-A02, EL-A07 |
| Guardrails | EL-G02–EL-G07, EL-G09–EL-G11 |
| Decisions to resolve | EL-D01, EL-D02, EL-D09, EL-D10 |
| Primary validation | EL-T02, EL-T03, EL-T04, EL-T05, EL-T06, EL-T13, EL-T15, EL-T16, EL-T17 |

## 1. Strategic clarification

Use the P00 source and role baseline to prove the first complete application path through the existing quotation. Owned equipment limits the scope while proving authorization, the dedicated reader, private evaluator and native evidence display.

## 2. Phase objective and business outcome

An authorized reviewer can preview a specific quotation revision and date scenario on the native quote screen and see verified, conflicting or unresolved owned-fleet coverage with source evidence.

## 3. AI persona and accountable working model

EasyLift integration engineer with ASP.NET Core/MediatR, typed read projections, React and deterministic Python experience. Nabeela implements. The independent reviewer verifies the reader and access boundary. Review the existing repository first. Present the concise implementation or verification plan and blockers before changing behavior.

## 4. Entry gate and previous-phase Repomix

Require reviewed P00 closure with EL-K01, approved engineering isolation and test data, provider, date policy, role scope, and a permitted private evaluation path. Confirm the current paired source and intended existing quote action.

Read the approved P00 record and pinned Server/Client Repomix before changes. Confirm the checkout matches. Record the new evaluator revision after it exists. The [source register](../08_Reference_Baseline/00_Source_and_Method_Register.md) identifies the supplied baseline. Use actual reviewed source and evidence for the phase. Record material drift before proceeding.

## 5. Mandatory feeder documents

| Document | Purpose |
| --- | --- |
| [01_Product_Bible.md](../01_Product_Bible/01_Product_Bible.md) | Product scope and human authority |
| [02_Requirements_and_Acceptance.md](../01_Product_Bible/02_Requirements_and_Acceptance.md) | Capability, rule and acceptance IDs |
| [00_Source_and_Method_Register.md](../08_Reference_Baseline/00_Source_and_Method_Register.md) | Mandatory source provenance and reference fingerprints |
| [03_Domain_and_Data_Guide.md](../02_Feeder_Documents/03_Domain_and_Data_Guide.md) | Verified joins, fields and open source assumptions |
| [04_Decision_Rulebook.md](../02_Feeder_Documents/04_Decision_Rulebook.md) | Deterministic behavior and supported fallbacks |
| [05_Identity_Permissions_and_Field_Scope.md](../02_Feeder_Documents/05_Identity_Permissions_and_Field_Scope.md) | Record, field and derived-output scope |
| [01_Architecture_Guide.md](../03_Architecture/01_Architecture_Guide.md) | Integration responsibilities and runtime architecture |
| [03_Read_Projections_and_Evidence.md](../03_Architecture/03_Read_Projections_and_Evidence.md) | Read grain, coverage and evidence keys |
| [02_API_and_Engine_Contracts.md](../03_Architecture/02_API_and_Engine_Contracts.md) | Versioned interface and semantic validation |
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

Use EL-UI01 on the existing quotation detail. Show revision, labeled scenario dates, result state, unit/period coverage and permitted evidence. Keep normal quote actions accessible during errors. Use the existing EasyLift style and authorized source routes.

## 7. Phase boundary

### Included

- Gated native quote action and exact revision/date-only preview.
- Scoped .NET read query and dedicated reader with a private deterministic Python round trip.
- Owned unit coverage, evidence references, denied access and safe insufficient-evidence behavior.

### Excluded

- Investor, supplier and mixed plans and financial comparisons.
- Staging rollout, approved real-quote acceptance and later order or queue surfaces.

### Do Not Change

Preserve native quote, order, approval and conversion behavior. Preview is transient. No reader write access or evaluator ERP connection. Keep source and credentials within approved boundaries.

## 8. Technical design expectations

| Surface | Technical expectation and approved change |
| --- | --- |
| Database | Implement a narrow, provider-verified projection for authorized quote/line/owned fleet and applicable bookings with a separate reader. |
| API | Implement the v1 quote preview and private evaluator contract. .NET checks shape, correlation, rule version, source/evidence membership, intervals and coverage. |
| UI | Place Rental Decision within the existing quote workflow. Reuse API and authorization conventions and render missing evidence and safe failures. |

Check the confirmed provider and reusable application paths. Human users make decisions in the existing ERP workflow. The deterministic engine evaluates permitted facts under the approved rules.

## 9. Ordered execution

1. **Wire the native entry and scenario** — Use the exact quote ID and expected revision, approved scenario dates and existing client auth. Gate the API and UI consistently.

2. **Build scoped projections** — Authorize before reading and map the specific requirement, owned units and commitments by approved scope. Use representative read-only identity.

3. **Run deterministic coverage and validate return** — Count unique units by segment, keep unknowns distinct and reject a mismatched or shape-valid unsafe response. Resolve evidence and links only on .NET.

4. **Prove negative and unchanged ERP state** — Run authorized, denied, invalid, repeated/concurrent and unavailable cases with the correct fixture and compare records before and after.

## 10. Build, run, API and data verification

Build and start the affected application components in approved engineering scope. Test the v1 fixtures at both boundaries. Exercise the native quote, denied scopes, revision mismatch, unsafe evaluator output and missing dates. Record exact commands, environment, tested revisions, provider and the applicable contract and policy versions. Use only approved test data and access.

## 11. Master AI execution prompt

```text
Act as the phase engineer described in this post and assist Nabeela.
Read this full post, its mandatory feeders, the paired current Server and Client
Repomix, and the reviewed predecessor closure when applicable.
Inspect the matching repository and report actual touch points, reusable code,
scope boundaries, missing inputs and a concise verification plan.

Implement the narrow native owned-fleet quotation preview through the real EasyLift application and private evaluator boundaries. Start from the P00 checkout and reconcile actual interfaces. Keep the flow transient and bounded. Prove read-only permissions, deny unsafe evaluator responses, preserve ERP transactions and return the assigned evidence.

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
| EL-W01-01 | Review phase entry | Reviewed baseline, scope and dependency record | EL-T02, EL-T03, EL-T04, EL-T05, EL-T06, EL-T13, EL-T15, EL-T16, EL-T17 |
| EL-W01-02 | Wire the native entry and scenario | Native preview and revision/scenario request evidence | EL-T02, EL-T05, EL-T06 |
| EL-W01-03 | Build scoped projections | Projection map and effective reader grants | EL-T13, EL-T16 |
| EL-W01-04 | Run deterministic coverage and validate return | Private/public contract cases and reproducible owned-fleet result | EL-T03, EL-T04, EL-T15 |
| EL-W01-05 | Prove negative and unchanged ERP state | Denied writes, sanitized traces and native regression | EL-T16, EL-T17 |
| EL-W01-06 | Review and close | Reviewed evidence, source checkpoint and next dependency | EL-T02, EL-T03, EL-T04, EL-T05, EL-T06, EL-T13, EL-T15, EL-T16, EL-T17 |

## 13. Validation checklist and negative scenarios

| Check | Trace | Scenario | Expected evidence |
| --- | --- | --- | --- |
| EL-T02 | EL-G09, EL-G12 | Build and start EasyLift backend, frontend and private evaluator | Record toolchain, commands and output. Feature disabled and enabled cases match the approved configuration. |
| EL-T03 | EL-G05, EL-A01 | Validate both schema boundaries with the bundled contract examples | All four example messages validate. Unknown fields, incompatible versions, malformed dates and arbitrary URLs are rejected. Attach fixtures and test output. |
| EL-T04 | EL-G05, EL-A07 | Evaluator sends a shape-valid but unsafe response | Wrong correlation or policy version, unknown plan or evidence key, out-of-window segment, overlapping or inflated coverage or incompatible totals are rejected. When no valid result remains, return safe 503. |
| EL-T05 | EL-G06, EL-A01, EL-S03 | Select an exact historical quote revision. Separately request a stale expected revision for an authorized anchor. | Exact selection remains pinned and visibly historic. Mismatched expected revision returns 409. |
| EL-T06 | EL-G06, EL-G07, EL-A01, EL-S02 | Quote validity exists but service dates or a structured equipment match are missing | Show insufficient evidence without promoting ValidUntil or a description to a verified fact. Labeled dates scenario, if applicable, leaves the quote unchanged. |
| EL-T13 | EL-G03, EL-A07 | Unauthenticated request, user without feature access, authorized user with missing or out-of-scope quote, permitted quote | Observe 401, 403, 404 under the approved non-disclosing policy, and authorized 200 as applicable. Compare out-of-scope and nonexistent responses for disclosure. |
| EL-T15 | EL-G03, EL-G05, EL-A07 | Try guessed evidence IDs, unauthorized source links and evaluator-supplied URLs | Public evidence remains bound to the same allowed evaluation and server-approved EasyLift links. Unauthorized data and arbitrary URLs are rejected. |
| EL-T16 | EL-G02, EL-A07 | Inspect reader grants and test allowed read and denied write against a disposable representative DB | Record effective provider identity, grants and failed representative write attempts. Prove no migration or indirect write privilege. |
| EL-T17 | EL-G02, EL-A07 | Repeat and run concurrent previews, invalid requests and dependency failure against fixed fixtures | Compare business records and capture read-path evidence. No assessment or scenario record is persisted. |

## 14. Regression and invariant review

Smoke-test existing quotation and order detail with the feature off and on and with evaluator failure. Inspect alternate entry and write paths. Repeated and concurrent preview must preserve ERP state and caller scope. Trace the affected path from entry and server authorization through scoped reads, rule and output validation to the visible result. Check alternate paths, stale state, duplication or concurrent requests and source failure where applicable.

## 15. Evidence checklist and independent correction

- Record expected and actual test results, command output and links to applicable UI, API, data, denial or failure evidence.
- Include independently reproduced facts or calculations, reviewed changes, remaining limitations and owner decisions. Sanitize shared artifacts.
- Address findings and repeat impacted positive and negative cases. When repeated fixes leave a blocker, consolidate the remaining end-to-end invariant and test the corrected path for bypass.
- After review, pin tested commits and attach fresh sanitized Repomix for changed components, including the evaluator when applicable. Retain exact reviewed hashes for unchanged source and explain the carry-forward.

## 16. Risks, assumptions and stop conditions

One serialized ID cannot satisfy multiple concurrent units. Missing service dates, fuzzy equipment matches and incomplete coverage require explicit states. If the private path or reader authority is unverified, stop affected runtime work. Stop affected work if a material source, access, architecture or business decision is unresolved and the approved fallback cannot satisfy phase scope.

## 17. Completion criteria and next dependency

All primary P01 tests pass for the owned-fleet engineering slice. Independent review confirms scoped authorization, denied writes, unchanged records and reproducible native evidence. Retain the release gate for later phases.

**Next dependency.** P02 consumes the reviewed native path, typed contract, source checkpoint and approved supplier, cost and access decisions.

## 18. GitHub completion update

```markdown
### P01 completion submission — Nabeela
- Status and approved scope — [actual review status and demonstrated capability]
- Implemented or verified — [work item IDs and evidence links]
- Validation and regression — [case IDs, actual results and tested environment]
- Findings and limits — [remaining item, owner and next action]
- Source checkpoint — [commits, paired Repomix and evaluator evidence as applicable]
- Independent review and next dependency — [decision, owner and readiness]
```
