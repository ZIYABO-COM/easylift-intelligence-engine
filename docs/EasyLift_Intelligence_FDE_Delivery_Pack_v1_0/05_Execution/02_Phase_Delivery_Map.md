# Master Phasewise Delivery Plan

**Authority:** [Product Bible](../01_Product_Bible/01_Product_Bible.md), business feeders, architecture, engineering guardrails and [release gates](../07_Validation_and_Evidence/03_Release_and_Rollback_Gates.md). These phases govern the quotation-first plan once approved. Use earlier queue-first handover material as historical source context.

## 1. Sequence

| Phase | Visible outcome | Depends on | Exit decision |
| --- | --- | --- | --- |
| P00 — Baseline and source readiness | Confirmed source baseline and decision scope | Current paired Repomix, repository and owner access | EL-K01 |
| P01 — Native owned-fleet quotation preview | Reviewer opens the real EasyLift quote screen and sees a scoped, read-only owned-fleet preview using approved test data | Reviewed P00 closure | Engineering slice accepted, release stays gated |
| P02 — Complete quotation decision | Reviewer compares supported owned, investor, supplier and mixed plans with evidence, permitted economics and customer exposure | Reviewed P01 closure | Integrated EL-C01 candidate ready for acceptance |
| P03 — Quotation acceptance and controlled release | Approved real quote validated, operational gates reviewed and rollout scope decided | Reviewed P02 closure | EL-K02 through EL-K05 in order |
| P04 — Active rental performance | Operations and Finance can review effective terms, work, billing and supported costs on an order | P03 closure and release-scope decision | EL-C02 validated for its declared scope |
| P05 — Extension and renewal | Reviewer compares an extension with future commitments and known job performance | P04 closure | EL-C03 validated for its declared scope |
| P06 — Portfolio review queue | Authorized reviewers see actionable quote and order items and can open the decision | P05 closure | EL-C04 validated for its declared scope |

**First usable capability milestone:** P02 completes the integrated quotation experience in the approved engineering environment. P03 establishes the business and operational evidence for release. P04 through P06 are follow-on capabilities.

## 2. Phase boundaries and exit evidence

### P00 — Baseline and source readiness

- **Outcome:** Nabeela can begin implementation against confirmed branches, role scopes and source facts.
- **Included:** Verify current Server and Client commits, paired Repomix, intended database provider, candidate private runtime and integration ownership. Reconcile the domain and data map. Record approved rules, unknowns, and fallback behavior for the first quote slice. Capture the protected EasyLift workflow baseline plan and establish the approved test environment and data route.
- **Excluded:** Product feature implementation, staging enablement and real-case acceptance.
- **Exit:** EL-T01 passes and EL-K01 is reviewed. Save baseline identifiers, source mapping deltas, known gaps, agreed prerequisites and scope. Retain exact pinned input hashes or links where no source changed.
- **Next:** P01 starts from the reviewed baseline and approved access and calendar policy for its test scope.

### P01 — Native owned-fleet quotation preview

- **Outcome:** An authorized reviewer can open a quotation revision and inspect an owned-fleet date and coverage preview in native EasyLift.
- **Included:** Add the feature-gated UI entry point, .NET preview route and authorized read projection, private deterministic evaluator contract, and evidence navigation. Support exact quote revision, approved scenario dates, basic owned-fleet requirement mapping, multi-unit partial coverage, and explicit insufficient-evidence handling. Establish the dedicated read identity in the approved engineering environment and verify ERP state preservation. Build the fixture-based end-to-end slice through the real application boundaries.
- **Excluded:** Investor and supplier comparison, cost ranking, customer exposure, production enablement and real-case acceptance.
- **Exit:** Primary P01 cases pass. Supply sanitized examples of scoped success, missing dates, denied access and invalid evaluator response, plus read grants, before/after business-state proof and a native preview capture. Record the prototype capability as an engineering slice.
- **Next:** P02 extends the same entry point, contracts and evidence model.

### P02 — Complete quotation decision

- **Outcome:** The reviewer can assess the whole requirement and compare supported plans and conditions.
- **Included:** Add approved investor, supplier and mixed supply paths. Evaluate readiness, simultaneous coverage, de-duplication and time segments across applicable obligations. Show comparable costs and approved customer exposure when authorized and available. Separate conditional capacity and unknown cost. Finish evidence and all material UI states, including failure and revision handling.
- **Excluded:** Staging rollout, order-performance view, renewal and queue. Unapproved supply types or policy-dependent financial conclusions remain visibly bounded by the rulebook.
- **Exit:** Primary P02 cases pass, including independent reproduction of the two-unit case, restricted-data comparisons and commercial calculations. Record the accepted policy scope and gaps. Capture end-to-end technical evidence and a fresh paired Repomix for the integrated EL-C01 candidate.
- **Next:** P03 stages the integrated candidate and exercises release gates.

### P03 — Quotation acceptance and controlled release

- **Outcome:** A product owner can accept the first capability based on one approved real quotation, with independent technical and operational evidence.
- **Included:** Verify cumulative engineering scope through EL-K02, including final private caller, failure and ERP regression tests. Verify staging parity, performance limits, disablement and compatibility under EL-K03. Run EL-T27 under EL-K04 after implementation. Verify controlled enablement under EL-K05 when the environment and product owners authorize that scope.
- **Excluded:** Expanding the feature set. Corrective work is limited to findings affecting this release and recorded in the phase review.
- **Exit:** Record the decisions for EL-K02 through EL-K05 in order, with test and UAT evidence and rollout result. Full controlled release depends on the EL-K05 approval and verification. Keep the gate pending where authorization, data or infrastructure is pending.
- **Next:** Later features build on the reviewed released baseline or a separately approved earlier baseline recorded by the owner.

### P04 — Active rental performance

- **Outcome:** Operations and Finance can review an order’s effective terms against deployment, work and billing evidence.
- **Included:** Define and review a typed order contract before implementation. Add order detail assessment, evidence links, draft versus confirmed billing, alternate billing paths, collections and verified cost attribution. Show review-needed and verified-gap outcomes distinctly.
- **Excluded:** Extension assessment, portfolio queue and any transactional change.
- **Exit:** EL-T28 and EL-T29 pass, together with applicable architecture and quotation regression checks. Confirm the order-period business evidence, field scope and decision authority. Use equivalent release gates for enablement.
- **Next:** P05 consumes verified performance context and reuses scoped coverage.

### P05 — Extension and renewal

- **Outcome:** A reviewer can compare a proposed extension with upcoming commitments and established job performance.
- **Included:** Define and review typed scenario and result contracts. Add proposed extension dates, verified overlap, conditional alternatives and known commercial evidence at the relevant time. Use a separate scenario and preserve agreed order terms.
- **Excluded:** Scheduling, auto-renewal, repricing transactions and portfolio queue.
- **Exit:** EL-T30 and applicable quotation and performance regression checks pass. Independent reviewer confirms effective windows and conflict evidence. Use equivalent release gates.
- **Next:** P06 can group implemented actionable decisions across the approved scope.

### P06 — Portfolio review queue

- **Outcome:** A reviewer can locate actionable decisions and open authorized evidence on the source quote or order.
- **Included:** Define a typed, scoped queue contract with filters, counts, pagination and approved ordering. Group authorized findings by source decision and preserve the next check and likely reviewer function.
- **Excluded:** Work assignment, scheduled persistence, general dashboard expansion and transaction automation.
- **Exit:** EL-T31 and shared access, direct-link and regression cases pass. Prove that a restricted role cannot infer hidden findings. Capture queue scope, limits and equivalent release gates.
- **Next:** Complete programme handover and record accepted follow-up work.

The [Execution Workbook](EasyLift_Detailed_Execution_Workbook.xlsx) maps work items and checks to each phase. The [GitHub posts](../00_START_HERE.md#phase-posts) define the active instructions.
