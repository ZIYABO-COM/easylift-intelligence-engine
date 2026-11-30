# EasyLift Intelligence — Feeder 07
## Development Clone, Independent Module, and Future Production Reintegration

**Status:** Proposed mandatory architecture addendum for P01–P06; subject to project-lead acceptance.  
**Purpose:** Clarify how Nabeela may develop against an isolated EasyLift clone without making the cloned ERP the final intelligence product, and how to integrate the completed intelligence module into a newer EasyLift production candidate.  
**Supersedes:** Nothing in FDE Delivery Pack v1.0. Read together with `03_Architecture/01_Architecture_Guide.md`, `02_API_and_Engine_Contracts.md`, `04_Deployment_and_Operations.md`, `01_Engineering_and_Security_Guardrails.md`, and P01/P03 phase posts.

### 1. Approved development strategy

1. The `273a07b`-based EasyLift clone is an **isolated development and end-to-end test harness**, not a second ERP product and not the future production deployment artifact.
2. Nabeela may implement a **native, feature-gated integration** in the cloned React and .NET application so she can verify authentic request, identity, query and evidence flows against approved local/synthetic data.
3. The **decision evaluator must be a separately built, tested, versioned and deployable service**, with no reference to ERP transaction handlers, database context or credentials.
4. The **read adapter and host integration** must be small, explicit, separable and replaceable. Avoid direct modifications to quote approval, allocation, invoice, payroll, mobilization or other business command handlers. Any exceptional change requires a separate, explicit ERP change request and approval.
5. All assessment results and what-if inputs are transient/advisory. No ERP business record or schema is changed by an assessment.
6. The clone may be refreshed against a later approved EasyLift baseline. A refresh must not silently import, overwrite or mutate production business data.

### 2. Component ownership and permitted integration

| Component | Lives where | Permitted responsibilities | Not permitted |
|---|---|---|---|
| Deterministic Python evaluator | `easylift-intelligence`, its own service/package | Pure calculation, scenario comparison, typed conclusions, versioned rules | ERP database access, transaction commands, ERP secrets, approvals or persistence of ERP business data |
| Intelligence integration contract and DTOs | Versioned, independently testable contract package/specification | Scenario inputs, scoped facts, opaque evidence keys, output schema and semantic checks | Hidden dependency on full ERP models or unversioned internal query behavior |
| Scoped read adapter | Additive, isolated component exposed through approved EasyLift .NET boundary or an independently authorized read service | Apply authorization before source projection; read allowlisted fields using dedicated read-only identity | ERP transaction orchestration; write-capable repository grants; migrations/seeders/background jobs |
| Native .NET entry/orchestrator | Minimal feature-gated endpoints in EasyLift API/Application integration surface | Authenticate and scope caller, obtain read projection, call private evaluator, validate response | Changing existing business workflow behavior or invoking business commands |
| Native React UI | Feature-gated EasyLift integration component | Display assessments and evidence links, accept temporary scenario input | Persist scenarios into ERP or modify quotation/order state |
| Existing EasyLift ERP | Independently maintained authoritative application | Its original quotation, rental, finance, fleet and HRMS operations | Coupling release or availability of business workflows to intelligence availability |

**Interpretation of independence:** The evaluator is deployable and testable alone. The EasyLift host integration is deliberately native but modular and reversible; 'pluggable' does **not** mean it will automatically run against every future ERP version without an adapter compatibility check or minimal approved host integration.

### 3. Repository separation and change accounting

- Preserve the EasyLift upstream repository/commit as an immutable reference for every assessment baseline. In P00, Nabeela pinned `273a07b`; the target production candidate will likely advance.
- Keep independent evaluator source, policy/rule versions, fixture tests and contracts separated from the copied ERP source (prefer a dedicated directory/repo for the evaluator and a clearly isolated integration package/folder for host changes).
- Maintain a **change manifest** listing every intelligence-owned new/modified host file and reason. For each file record: target repository, source path, change class (`new host integration`, `isolated UI`, `adapter/query`, `config/flag`, `test`, `protected ERP change`), commit, owner and integration status.
- Use additive files and feature flags where possible. Do not rebase by wholesale copying the cloned ERP repository into the latest EasyLift repository.
- The cloned test environment must have no path to production writes or production outbound actions. Existing ERP startup routines such as seeders and background services must not start during read-only intelligence-only tests; prefer the standalone evaluator/adapter tests and locked-down credentials over relying solely on a diagnostics flag.

### 4. Contracts and compatibility

- Pin the normalized input/output schema version, policy/rule version, quotation revision, source observation timestamp and request correlation ID.
- Define stable adapter projections for quotations, equipment, rental commitments, mobilizations, ownership, permitted commercial facts and evidence.
- Keep the semantics of each source field explicit: equipment `Status` is not identical to future time-window availability; a `Mobilized` row may be created at allocation; a Draft may be a blocking ERP commitment; `ValidUntil` is not a rental window.
- An incompatible schema/semantics change must fail closed for intelligence **only**: show unavailable/incompatible assessment, never fabricate 'available' or disrupt normal ERP screens.
- Test at least one supported current host version and the actual target release candidate before enablement. Never claim universal forward compatibility.

### 5. Mandatory reintegration workflow (repeat at every production candidate)

1. **Pin the target:** Record the latest approved EasyLift server/client commit pair, actual database provider, environment, role/permission changes, and approved source data scope.
2. **Compute drift:** Compare the production candidate with Nabeela's clone, including changed entities/queries, quote revision mapping, rental statuses, permission policy, client routes and build runtime. Record schema/semantic differences.
3. **Extract only intelligence-owned changes:** Deliver evaluator artifact, contracts, scoped adapter, minimal .NET entry, feature-gated React components and tests. Do **not** deploy or merge the entire cloned ERP source tree.
4. **Adapt:** Resolve changed upstream contracts via the adapter. Update contract version and source mappings with evidence. No direct changes to established ERP business command handlers unless a separately authorized change request exists.
5. **Validate offline/staging:** Build latest EasyLift without intelligence; then with intelligence disabled; then enabled with private evaluator; then with evaluator unavailable. Confirm existing ERP workflows operate normally in all states.
6. **Verify zero-transaction-write boundary:** Use restricted credentials, denied write test, and before/after ERP business-state comparison for preview scenarios, denial paths and failures. Independently verify the evaluator has no ERP connection or credentials.
7. **Validate security and business outputs:** Test role/field scope, confidential fields, evidence links, stale/changed quotation revisions, source failures and approved real business cases. Validate financial comparison only where costs and policy are complete.
8. **Release with rollback:** Ship the feature gated off, enable for approved scope after signoff, and demonstrate that disabling it removes all intelligence traffic and leaves EasyLift business endpoints unaffected.

### 6. Acceptance gates and ownership

| Gate | Required evidence | Phase |
|---|---|---|
| G-PLUGIN-01: Separation | Evaluator can build/test/run without EasyLift application startup; host changes isolated in change manifest | P01 |
| G-PLUGIN-02: Read-only guarantee | Reader effective privileges, denied writes, no evaluator ERP credentials, no unauthorized command dependencies | P01 and each relevant phase |
| G-PLUGIN-03: Business stability | Core quotation, order, allocation, invoicing and authentication regression baseline unchanged with feature off/on/down | P01, P03, then later releases |
| G-PLUGIN-04: Versioned compatibility | Contract tests, source mapping drift comparison and approved target-version adapter | P01, every release candidate |
| G-PLUGIN-05: Extract/reintegrate | Successful integration of **only** intelligence-owned files into a clean newer EasyLift candidate, without copying entire clone | P03 release gate; repeat when host advances |
| G-PLUGIN-06: Disable/remove | Kill-switch/rollback test: EasyLift operational while evaluator offline or intelligence disabled | P03 and every production rollout |

**Roles:** Nabeela owns implementation and change manifest; EasyLift repository maintainer owns review of additive .NET/React integration; environment/security owner validates credentials and isolation; independent technical reviewer verifies evidence; product/business lead approves management rules and release scope. Names to be entered in the P00 readiness record.

### 7. Deliverables to attach to phase evidence

- Architecture boundary diagram showing clone harness, private evaluator, host adapter and target production candidate.
- Intelligence-only host change manifest and impacted-path list.
- Versioned schema and adapter compatibility matrix (`clone commit`, `target host commit`, `contract version`, `rule version`, `provider`, `test status`).
- Denied-write evidence and ERP before/after state parity.
- Source drift and reconciliation report for each new target version.
- Feature-off/on/evaluator-down regression and rollback results.
- Independent code review and approval record for integration into the production candidate.

### 8. Scope interpretation and stop conditions

The phase post's instruction to preserve protected ERP functionality remains in force. **Native integration does not authorize edits to the operational business/transaction layer.** A changed host API route or additive read-only query is allowed only as a narrowly scoped, reviewed integration change. A migration, altered permission grant, direct write, ERP deployment from the clone, or modification of a protected business command requires explicit separate approval.

**Stop integration** if actual read-only grants cannot be proven, the target production version is not mapped, host changes cannot be isolated, sensitive scope is unclear, the evaluator depends on ERP startup, or business regression/disablement tests fail. Continue independent evaluator work with synthetic fixtures while the blocker is resolved.

### 9. Required short note to append to P01 and carry into P03

> The EasyLift clone is an isolated development/integration test harness. Nabeela may build the read-only intelligence adapter and gated native UI/API integration in the clone, but must isolate intelligence-owned changes from the full ERP copy. The Python evaluator is a separately buildable/deployable service. Before controlled release, merge or port only the approved intelligence integration components into a clean, current EasyLift production candidate, reconcile source drift and contract compatibility, and prove the existing ERP operates unchanged when intelligence is disabled or unavailable. Do not deploy or overwrite production with the cloned ERP repository.

---
**Document control:** This addendum clarifies integration and promotion expectations already implicit in FDE v1.0. It does not change the approved P00 business decisions, P01–P06 feature scope, or the strictly read-only intelligence boundary.
