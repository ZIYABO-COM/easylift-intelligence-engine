# Post-P06 Deferred Validation

**Purpose.** One place that tracks every **environment-dependent or externally owned** validation and release activity that is deferred until after P06 engineering completion, so that P04–P06 development is not stopped for deployment approvals while every mandatory acceptance criterion stays visible.

**Approved execution-sequence change** (programme direction, 8 Dec 2026 — "Deferred Validation Register | Post-P06 Execution"):

| Item | Decision |
|---|---|
| P03 local engineering | ACCEPTED |
| P03 remaining release gates (EL-K02 – EL-K05) | DEFERRED AND TRACKED here |
| P04 | Proceed with development |
| P05 – P06 | Continue sequentially, with the established phase review checkpoints |
| After P06 | Local ERP integration and validation with Mubashira on the latest authorized ERP source |
| Deployment (cloud, staging, production) | **NOT AUTHORIZED** |

## Boundaries

- This folder is a **register**, not a development phase and not an approval cycle.
- Only genuinely **external or environment-dependent** validation is deferred. Critical defects that can invalidate a phase's engineering results are **not** deferred; they are fixed in that phase.
- Original phase requirements and historical evidence are **not rewritten**; entries reference them.
- An unexecuted staging, integration, customer-acceptance or rollout test is **never** marked as passed.
- Local validation on Mubashira's machine does **not** by itself satisfy staging, real-customer acceptance or production release criteria; those keep their original authorizations.

## Status vocabulary

| Status | Meaning |
|---|---|
| ACCEPTED | Reviewed and accepted by the technical reviewer |
| VALIDATED LOCALLY | Executed in the authorized local disposable environment; not staging / production |
| DEFERRED | Executable after P06 (integration on Mubashira's machine or later environment) |
| BLOCKED — EXTERNAL DEPENDENCY | Cannot run until an owner decision, environment or data route exists |
| NOT AUTHORIZED | Requires release authority that has not been given |

## Documents

| File | Content |
|---|---|
| [Deferred_Validation_Register.md](Deferred_Validation_Register.md) | All deferred items with acceptance IDs, what is validated, what remains, why, owner, dependency, evidence and planned validation |
| [P03_Release_Gates.md](P03_Release_Gates.md) | Remaining EL-K02 – EL-K05 requirements for the quotation capability |
| [P04_P06_Deferred_Items.md](P04_P06_Deferred_Items.md) | Environment-dependent validation identified during P04 – P06 |
| [Mubashira_Integration_Checklist.md](Mubashira_Integration_Checklist.md) | Final local ERP integration and regression checklist |

Sources referenced throughout: P03 phase post (`docs/EasyLift_Intelligence_FDE_Delivery_Pack_v1_0/06_GitHub_Phase_Posts/P03_Quotation_Acceptance_and_Controlled_Release.md`), Release and Rollback Gates (`07_Validation_and_Evidence/03_Release_and_Rollback_Gates.md`), `docs/P03/` records and evidence, `docs/P02/Gap_Register.md`, `docs/P03/Gap_Register.md`, `docs/Customer_Validation_Queue/`.
