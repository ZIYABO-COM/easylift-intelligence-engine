# Master Execution Protocol

**Developer:** Nabeela. **Method:** [RealRails Forward Deployed ProductFactory v1.1](https://chatgpt.com/library?file_id=libfile_6f7bdd51d5288191ac99f49c730f8cf7&account_id=personal). The [Product Bible](../01_Product_Bible/01_Product_Bible.md) and domain, architecture and guardrail feeders govern implementation. The [phase map](02_Phase_Delivery_Map.md) assigns sequence. The [workbook](EasyLift_Detailed_Execution_Workbook.xlsx) tracks actual work, decisions, checks and closure.

## 1. Start one phase

| Step | Developer action | Proof |
| --- | --- | --- |
| Confirm entry | Use the active post and its mandatory feeders. Pin Server and Client repositories, branches and commit IDs. Use the current supplied Repomix for initial source reconciliation. From P01, include the previous phase’s approved closure and latest source evidence. | Entry evidence and source hashes or links |
| Discover and design | Inspect existing schema, APIs, handlers, services, UI components, auth, provider and tests. List actual touch points and material differences. Resolve scope or policy conflicts in the owning feeder. | Concise technical approach, reusable components, unknowns and tests |
| Implement and build | Make the smallest change for the active phase. Keep existing transactions and prior completed behavior. Build and start the affected components with approved configuration. | Tested revisions, command results and approved fixtures |
| Validate and review | Run the assigned checks and relevant prior regression tests. Capture expected, actual and evidence. Independently verify blocker-level invariants across the full path. | Matrix, screenshots or runtime traces and review decision |
| Correct and close | Correct findings and rerun affected positive and negative cases. Refresh sanitized source evidence. Update the tracker and prepare the GitHub completion comment using the active post. | Closure record, current Repomix and next phase dependency |

Run existing project build/test scripts from the pinned checkouts. Record the actual commands, tooling and results. Use approved isolated data for checks that alter fixture state. A selected configuration file or passing mock alone cannot prove deployed provider, grants or role scope.

## 2. Source and Repomix discipline

- P00 reconciles both mandatory Phase 6 exports against approved checkouts. Record drift and regenerate the relevant source exports when the approved revisions differ or source identity cannot be demonstrated.
- From P01 onward, start with the reviewed predecessor source and evidence. Reconcile work already present and extend it. Preserve commits, baseline differences and current client/server/evaluator mappings.
- After implementation, validation and review, capture fresh sanitized exports for changed components, including the evaluator once it exists. For an unchanged component, retain the exact reviewed hash and record the reason. Link the paired snapshots and evaluator revision to the tested commits.
- Filter secrets, environment credentials, business data and irrelevant generated content before sharing. Record redactions and provenance in the source register.

## 3. Status and authority

Use Designed, Implemented-Unverified, Validated, Blocked and Complete as defined in the [validation standard](../07_Validation_and_Evidence/01_Validation_and_Evidence_Standard.md). Case results are Not run, Pass, Fail, Blocked or approved Not applicable. Use the workbook for these independent states. A passing phase test does not constitute production approval.

A phase post defines execution, and a reviewer authorizes closure. Keep feature enablement, access grants, infrastructure provisioning and real data use within their approved authority. For a material discrepancy, stop the affected work and record the owner and allowed fallback. After repeated unsuccessful corrections, restate the end-to-end invariant, combine the findings into a single bounded correction, retest positive and negative paths, and refresh source evidence after review.

## 4. GitHub use and handover

Use each Markdown file in [GitHub Phase Posts](../00_START_HERE.md#phase-posts) as the active discussion body. Attach or link the actual governing documents and previous phase evidence when issuing the post. Submit the post’s completion comment with links to approved evidence. The phase post itself is a designed instruction. Use the [templates](../07_Validation_and_Evidence/04_Evidence_and_Closure_Templates.md) to record execution, review, findings, configuration and next dependencies.

P00 begins with baseline verification. P03 includes real-quotation acceptance only after the P02 integrated candidate is implemented and reviewed. P04 through P06 use separately reviewed typed contracts and equivalent scoped release gates.
