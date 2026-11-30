# EasyLift Intelligence Engine — Product Bible
## Rental Contract Decision & Performance

| Control | Baseline |
| --- | --- |
| Document | EL-PB-01 · v1.0 · 7 November 2026 |
| Audience | EasyLift owner, Commercial, Fleet Operations, Finance and Nabeela |
| Delivery | Single developer, phase-wise with independent review |
| State | Designed for owner review. Source behavior observed in supplied Repomix. Runtime and customer acceptance pending. |
| Governs | Product scope, business authority, user outcomes and acceptance |

## 1. Business problem and product definition

A rental decision cuts across information EasyLift holds in several places. A commercial reviewer must resolve what a specific quote actually requests, whether the equipment and driver can cover the full period, which supplier commitments are firm, and which costs or customer exposure they are entitled to consider. After the job starts, Operations and Finance need to distinguish what was delivered, what was approved or billed, and what still needs reconciliation. When an extension is requested, the same unit may already be committed elsewhere.

**Product definition:** A read-only decision capability inside EasyLift that brings these facts together for a specific quotation revision or rental order. It compares supported choices, names blockers and missing confirmations, and links each material finding to authorized evidence. Managers continue to approve, allocate, dispatch and invoice through EasyLift’s existing workflows.

## 2. Governing evidence

| Evidence class | Meaning for this product |
| --- | --- |
| Agreed direction | Quotation first, order and renewal next, portfolio queue later. Read-only decision support. Real-case acceptance after implementation. |
| Observed in source | The Phase 6 snapshots show native quotation/order screens and relevant entities, queries and controls. A code anchor supports a mapping claim, with runtime checks still required. |
| Proposed design | Scoped EasyLift .NET reads, a private deterministic Python evaluator, native React presentation and versioned output. Review and provider checks govern implementation. |
| Discovery open | Branch/provider parity, actual record completeness, operational calendar, policy, effective terms, access, and approved cases. Open decisions have an owner and a defined fallback. |

Consult the [source and method register](../08_Reference_Baseline/00_Source_and_Method_Register.md) for baseline provenance and the [decision register](../05_Execution/03_Discovery_and_Decision_Register.md) for the working approvals. Customer financial thresholds, calendar defaults, acceptance results and deployment approvals come from the accountable owners.

## 3. Users and decisions

| User | Decision | Authority |
| --- | --- | --- |
| Commercial or rental manager | Choose a fulfilment path, change the offer or request a confirmation | Uses existing EasyLift approval and commercial authority |
| Fleet Operations | Verify fit, overlapping commitments, maintenance, release and driver readiness | Confirms operational facts in the relevant workflow |
| Procurement | Verify external supplier capacity, dates, obligations and rate validity | Confirms supplier terms through existing authority |
| Finance | Reconcile billing, credits, collections and attributable costs | Controls financial policy and approved field visibility |
| Management | Review significant exceptions and verify who should act | Applies existing delegated approval rules |

These roles describe business responsibility. The [identity and permission feeder](../02_Feeder_Documents/05_Identity_Permissions_and_Field_Scope.md) defines the server checks and the evidence needed to map them to actual EasyLift roles.

## 4. Product scope and release commitment

| Capability | Business question | Required result | Release |
| --- | --- | --- | --- |
| EL-C01 Quotation decision | Can we fulfil this quote on these dates and under which conditions? | Exact quote revision, supported owned/investor/supplier/mixed plans, uncovered periods, verified evidence, scoped commercial comparison and next action | P01 owned-fleet preview, P02 integrated candidate, P03 gated release |
| EL-C02 Active rental performance | Are deployment, billing and known costs consistent with the effective obligation? | Period-level evidence, draft and confirmed billing distinction, alternate-path reconciliation and supported deviation | P04 |
| EL-C03 Extension or renewal | Can the unit stay, and do known job economics support the proposed extension? | Separate proposed dates, overlapping commitments and supported actual history and alternatives | P05 |
| EL-C04 Portfolio review | Which authorized quotation or order needs a decision now? | Actionable grouped findings, reviewing function and direct links to the underlying decision | P06 |

The first commitment is a working **native quotation decision**, with an independently reproduced approved real quotation at EL-A01 after implementation. Its release scope depends on supported records, approval and controlled enablement. General HR analytics, external-action automation, AI chat, predictive pricing, schedulers, a separate ERP and general dashboard replacement fall outside this baseline. Shone’s work contributes comparative analysis and evidence patterns. The first release uses deterministic rules and has no model dependency.

## 5. Decision quality requirements

- Assess the precise quotation revision or rental order, applicable line or unit, dates and evidence observation time. Require a verified mapping for a free-text requirement.
- A complete plan covers each required unit and interval. Evidence of an available status, expected return or supplier discussion has a narrower meaning. Separate verified, conditional and uncovered quantity.
- Show estimates only with disclosed coverage and a comparable approved basis. Keep quoted value, confirmed billing, payments, cost and customer exposure distinct. Use an approved financial policy for ranking, credit advice and any contribution estimate.
- Show a reason, evidence, missing condition and a next action appropriate to the reviewer’s authority. Where the facts are insufficient, say what would change the assessment.
- Preserve the existing ERP as system of record. Preview, scenario evaluation and portfolio review leave ERP business records unchanged. Source links take authorized users to existing records.

## 6. Representative management decision

A quotation needs two lifting units concurrently. The first owned unit has verified coverage. The second has a confirmed booking in the requested period. A supplier can potentially cover the second unit, with a commitment still pending. The owned-only plan cannot meet the original dates. The mixed plan can remain conditional. A separately labeled later-start scenario can test both owned units after release and readiness are verified. The manager can seek supplier confirmation or offer a different date. The same decision view can show scoped customer exposure and known costs when verified.

## 7. Success and acceptance

Measure elapsed review time using a repeatable baseline, the share of assessed quotes with sufficient decision evidence, and the share of reviewed findings judged actionable. Record the population, time period and owners before using those measures for outcomes. The [requirements and acceptance register](02_Requirements_and_Acceptance.md) defines delivery proof. The [validation standard](../07_Validation_and_Evidence/01_Validation_and_Evidence_Standard.md) separates engineering cases, owner acceptance and controlled release. The first real quotation is acceptance evidence after the integrated capability is implemented.

## 8. Authority and change control

This Bible governs product scope. Feeders specify semantics and existing source. Architecture and guardrails govern implementation. Phase posts consume these documents and the latest reviewed source. Resolve contradictions in the owning document and retest affected behavior before proceeding. Use earlier EasyLift design packs as historical references where useful.
