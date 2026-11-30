# EasyLift Intelligence Engine
## Forward Deployed delivery pack

**Version 1.0 · 7 November 2026 · Internal · Designed · Developer: Nabeela**

**Product:** Rental Contract Decision & Performance, inside the existing EasyLift ERP. The first release helps a manager compare fulfilment options on the actual quotation. The later phases extend the same decision model to active rental performance, renewal and portfolio review.

This pack is the single documentation baseline for the quotation-first programme. Use its folder structure for handover and its numbered posts for execution. Treat Phase 6 as the supplied source baseline until P00 confirms the actual target revisions. Implementation, runtime verification and business acceptance are pending.

## Find the right document

| Folder | Authority | Start with |
| --- | --- | --- |
| 01 Product Bible | Product, business scope, requirements and acceptance | [Product Bible](01_Product_Bible/01_Product_Bible.md) and [requirements and acceptance](01_Product_Bible/02_Requirements_and_Acceptance.md) |
| 02 Feeder documents | Current and target business process, native UX, data, decision rules and identity | [Business Process Guide](02_Feeder_Documents/01_Business_Process_Guide.md) and [Domain and Data Guide](02_Feeder_Documents/03_Domain_and_Data_Guide.md) |
| 03 Architecture | Existing integration points, target boundaries, runtime and interface contracts | [Architecture Guide](03_Architecture/01_Architecture_Guide.md) and [API and Engine Contracts](03_Architecture/02_API_and_Engine_Contracts.md) |
| 04 Engineering guardrails | Enforceable controls and protected behavior | [Engineering and Security Guardrails](04_Engineering_Guardrails/01_Engineering_and_Security_Guardrails.md) |
| 05 Execution | Phase map, execution and review protocol, decision register and detailed workbook | [Execution Protocol](05_Execution/01_Execution_Protocol.md) and [Execution Workbook](05_Execution/EasyLift_Detailed_Execution_Workbook.xlsx) |
| 06 GitHub phase posts | One complete Markdown post per phase with entry, instructions, tests, evidence and completion comment | [P00](06_GitHub_Phase_Posts/P00_Baseline_and_Source_Readiness.md) |
| 07 Validation and evidence | Case matrix, invariant review, business acceptance, release and handover | [Validation and Evidence Standard](07_Validation_and_Evidence/01_Validation_and_Evidence_Standard.md) |
| 08 Reference baseline | Provenance and both mandatory supplied source snapshots, kept once | [Source Register](08_Reference_Baseline/00_Source_and_Method_Register.md) |

## How Nabeela starts

1. Read the Product Bible, process and domain feeders. Read the architecture, guardrails and validation standard before proposing changes.
2. Open the workbook and [phase map](05_Execution/02_Phase_Delivery_Map.md). Start with P00. Confirm the approved Server and Client repositories and commits against the paired Repomix.
3. Give the coding assistant the full active phase post, its mandatory feeders and the matching source. From P01 onward, attach the prior reviewed closure and latest completed-phase source evidence.
4. Execute the current phase. Capture the requested build, workflow, permission, numerical and regression proof as applicable. Submit for independent review, address findings and capture the reviewed source checkpoint before moving on.

## Phase posts

| Phase | Observable outcome |
| --- | --- |
| [P00 — Baseline and source readiness](06_GitHub_Phase_Posts/P00_Baseline_and_Source_Readiness.md) | Approved source and test scope for the owned-fleet slice |
| [P01 — Native owned-fleet quotation preview](06_GitHub_Phase_Posts/P01_Native_Owned_Fleet_Quotation_Preview.md) | First read-only preview in the actual quotation screen |
| [P02 — Complete quotation decision](06_GitHub_Phase_Posts/P02_Complete_Quotation_Decision.md) | Supported alternatives, conditions and scoped commercial comparison |
| [P03 — Quotation acceptance and controlled release](06_GitHub_Phase_Posts/P03_Quotation_Acceptance_and_Controlled_Release.md) | Real-quotation acceptance and release gate evidence |
| [P04 — Active rental performance](06_GitHub_Phase_Posts/P04_Active_Rental_Performance.md) | Delivery and billing evidence against the verified order obligation |
| [P05 — Extension and renewal](06_GitHub_Phase_Posts/P05_Extension_and_Renewal.md) | Proposed dates checked against future commitments and verified history |
| [P06 — Portfolio review queue](06_GitHub_Phase_Posts/P06_Portfolio_Review_Queue.md) | Authorized actionable items linked back to their decisions |

The [source and method register](08_Reference_Baseline/00_Source_and_Method_Register.md) records the RealRails ProductFactory v1.1 mapping, reference projects, missing discovery evidence and source fingerprints.
