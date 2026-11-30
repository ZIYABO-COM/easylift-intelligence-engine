# Rental decision rulebook

**Authority:** Product Bible EL-R01 through EL-R09. These proposed deterministic rules govern implementation after the relevant business decisions are approved. Use the [domain mapping](03_Domain_and_Data_Guide.md), [discovery register](../05_Execution/03_Discovery_and_Decision_Register.md) and [API contract](../03_Architecture/02_API_and_Engine_Contracts.md).

## 1. Assessment inputs and result semantics

Each assessment names the quotation revision or rental order, relevant line or unit, customer and site where permitted, service window, as-of time, source observation times, and rule version. Each material input is labeled as an **observed fact**, **derived value**, **scenario assumption**, **missing**, **stale**, or **source unavailable**. Apply a separate access check to every input and derived output. Use an explicit numeric zero only when scope and data completeness establish it.

| Outcome | Use | Next action |
| --- | --- | --- |
| **Feasible on verified facts** | All applicable fulfilment gates are evidenced for the required scope and time | The authorized manager may consider this plan in EasyLift, with any separate commercial conditions visible |
| **Conditional** | A credible plan exists with a specific prerequisite that can be checked, such as a supplier commitment or expected return | Name the condition, affected line or period, and verifying function |
| **Insufficient evidence** | Required facts cannot be established, such as the equipment class, period or scope | Show the missing input and which decision it prevents |
| **Infeasible** | A verified constraint rules out the candidate for the stated scope | Show the conflict and a supported alternative or changed assumption when available |

A known blocker proves infeasibility for the candidate only when it prevents that plan regardless of unresolved inputs. A restricted input cannot be used to leak a protected outcome. Uncertain or stale facts cannot create a verified positive result. Fulfilment, economics and commercial exposure are evaluated separately and brought together only for the permitted advisory outcome.

## 2. EL-R01 through EL-R03 — Build and check a fulfilment plan

1. **Resolve the requirement.** Pin the exact quote revision or order. Resolve required dates, quantity, units, equipment class, site, driver or shift, and site clearance where applicable. Use explicit matches, an approved mapping, or a labeled scenario. Missing required semantics stop a definitive assessment of the affected scope.
2. **Normalize the window.** After business confirmation of local timezone, day inclusivity, and turnaround treatment, represent intervals with a start and exclusive end. Two complete intervals overlap when each starts before the other ends. Missing endpoints, same-day changes, and open-ended commitments follow approved policy. A known current commitment with unknown release remains a condition or an evidence gap for the requested future window.
3. **Build candidate plans.** Evaluate company-owned, investor-owned, supplier sub-rental and mixed plans where supported. A plan can specify a changed date as a separate scenario. Treat Sponsor, COSponsor, Muroor and other observed source variants according to an explicitly approved mapping. An unmapped classification stays visible for verification with its recorded source type.
4. **Check simultaneous coverage.** For each requirement and concurrent interval, count each eligible serialized equipment unit at most once across the plan. A proposed substitute covers only the verified eligible interval. Independently verify supplier quantities and time windows. De-duplicate supplier rows by source ID across quotation and order links. Do not assume a record in a separate supplier or fleet path represents an additional physical unit.
5. **Check readiness.** Check existing orders and mobilizations, date overlap, pending return, fit and availability, maintenance, certifications, driver assignment and site requirements as applicable. Interpret current status, planned return and completed return separately. A confirmed hire or deployment is evidence of commitment. Use explicit approval policy to classify draft or provisional holds. A basic availability query alone cannot establish coverage.
6. **Return a plan or an evidence gap.** Report covered and uncovered quantities and intervals, reason per failed or pending gate, evidence links, and the action needed. If one verified required unit cannot be provided by the candidate, a verified gap makes that plan infeasible for the full requirement. If coverage could be satisfied by a named pending condition, keep the plan conditional.

### Quantity presentation

For each requirement and interval, verified plus conditional coverage cannot exceed demand. Keep both quantities distinct. Show the **verified shortfall** as demand minus verified coverage and the **unassigned remainder** as demand minus verified minus conditional coverage when both are useful. In a two-unit plan with one verified unit and one conditional supplier unit, the verified shortfall is one and the unassigned remainder is zero. The plan remains conditional.

## 3. EL-R04 and EL-R05 — Compare economics and customer exposure

| Rule | Apply when | Required result |
| --- | --- | --- |
| Common comparison basis | Same rental scope or clearly separated scenario | Align service window, quantities, unit basis, included obligations, tax treatment and currency. Use approved conversion and period rules. If any material basis remains unknown, show the source amounts and withhold the comparison. |
| Distinct financial measures | Relevant authorized source values exist | Keep proposed price, confirmed invoice amounts, applied credits, collections, attributable supplier or delivery costs, and estimates separate. Drafts are pending and cancelled items require the appropriate exclusion. State whether figures are tax-exclusive or inclusive. |
| Known cost | One or more verified costs belong to the assessed obligation and window | Sum attributable components once. Report missing or unallocated components by name. A supplier order commitment and its corresponding bill are separate stages of the same cost unless evidence shows separate obligations. |
| Estimated contribution | Finance approves a formula and material coverage is disclosed | Apply that approved formula. If missing costs could change the conclusion, withhold ranking. Full contract profit requires verified required costs and attribution. |
| Current customer exposure | Finance confirms the reconciled scope and all needed data are available | For the approved equivalent of the observed query, compute qualifying confirmed invoice total minus linked payments and confirmed applied credits per invoice, retaining positive balances for the customer aggregate. Track overdue amounts with a verified due date and clock convention. A null due date is unclassified. Keep unallocated receipts and credits visible separately where authorized. |
| Credit recommendation | A documented credit policy applies to this customer and decision | Show the policy basis and authorized next review. Display exposure separately from fulfilment feasibility. When policy is pending, present reconciled facts within authorized scope. |

The inspected customer query supports current exposure. Historical comparisons require evidence of record state and effective transaction timing as of the requested point. Preserve the distinction between service-period performance and transaction dates.

## 4. EL-R06 — Reconcile delivery and billing

1. Establish the agreed delivery and billing obligation for the period, including the accepted rate or quantity basis and any applicable non-billable periods.
2. Compare expected deployment with the linked mobilization and timesheet evidence. A complete dataset and an agreed coverage expectation are prerequisites for a verified missed obligation.
3. Match invoices by both source type and source ID. Review eligible order invoices, timesheet invoices, and any separately validated direct or alternate path. Verify customer, period, obligation and amount coverage before netting or calling a gap. Overlapping coverage is a review item until reconciled.
4. Distinguish draft, confirmed and cancelled. Draft status supports a pending billing review. A confirmed alternate invoice that demonstrably covers the obligation resolves the missing timesheet link as a billing-gap signal.
5. Quantify a gap only after verifying the covered amount, remaining obligation and applicable rate. Otherwise show the discrepancy and required verification. The current timesheet invoice handler uses 260 monthly, 10 daily and 60 weekly hours for specified conversions. Those values describe that handler and must not be generalized to other contracts or unsupported rate bases.

## 5. EL-R07 through EL-R09 — Recommend, renew and surface review items

- **Recommend conditionally.** Present the feasible or conditional options, trade-offs, relevant financial evidence, and the next authorized action. Rank comparable options only where agreed business criteria and material data support the ordering. Leave ties and incomplete comparisons visible.
- **Apply to renewals.** Run the coverage checks for the added window and compare observed billing, collections and known costs against the proposed change. Identify verified conflicts with later jobs. Evaluate alternative dates or substitution as scenarios. The current order remains the decision anchor.
- **Queue actionable decisions.** Group findings by authorized anchor and decision moment. Include a queue item only when it identifies an actionable issue and a likely reviewer. Give severity or ordering a documented basis. Keep authorization-dependent reason text, ordering and counts within the same permitted scope.
- **Preserve EasyLift authority.** Propose checks and options, show source evidence, and let authorized people act in existing EasyLift workflows.

Use the [worked cases](06_Business_Scenarios_and_Oracles.md) to reproduce the decision and check its negative variants.
