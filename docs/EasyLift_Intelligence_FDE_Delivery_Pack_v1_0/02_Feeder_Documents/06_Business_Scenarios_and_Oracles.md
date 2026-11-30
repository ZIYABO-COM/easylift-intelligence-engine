# Business Scenarios and Independent Oracles

**Authority:** Product Bible capabilities and acceptance outcomes. These scenarios specify expected business behavior for later implementation and validation. All identifiers, times, quantities and amounts used as examples below are synthetic.

Use the [requirements register](../01_Product_Bible/02_Requirements_and_Acceptance.md) for feature ownership and the [validation matrix](../07_Validation_and_Evidence/02_Acceptance_and_Regression_Matrix.md) for primary phase tests.

## 1. Worked quotation scenario

**EL-S01 — Two units on one job, with a genuine fulfilment decision**

Quotation revision Q-204-R2 requests two comparable lifting units concurrently for the normalized service window from 1 December 2026 through the start of 30 January 2027. Assume the requested class, site and required operator coverage are confirmed for the scenario. The first owned unit meets the verified gates. The second owned unit is committed elsewhere until 8 December. An external supplier has indicated possible coverage from 1 December, with a rate or delivery commitment still pending.

| Plan | Expected result | Evidence and next decision |
| --- | --- | --- |
| Two owned units from 1 December | **Infeasible for the requested start.** The second unit is unavailable in a verified segment. | Show one of two units covered in the affected period and the conflict within permitted scope. |
| One owned unit and one supplier unit from 1 December | **Conditional.** One owned unit is verified and the supplier unit is pending. | Show which supplier commitments still need confirmation. Withhold cost ranking until amounts are comparable and material components known. |
| Two owned units on a later start | **Conditional scenario** if the second unit’s actual return or readiness is pending. | Show the changed start and service window as assumptions. Verify the second unit’s release and readiness and rerun all gates before treating it as feasible. |

The manager can ask for the supplier confirmation or discuss the changed start date. The assessment makes the trade-off visible and leaves commitment to the authorized ERP workflow.

## 2. Scenario catalogue

| ID | Input and edge case | Expected business result | Acceptance |
| --- | --- | --- | --- |
| EL-S02 | Quote date and ValidUntil exist. Requested service dates have no verified source. | Keep both quote dates as quote context. Show insufficient evidence for date-based availability. A separately labeled scenario can be evaluated if the user supplies dates. | EL-A01, EL-A02 |
| EL-S03 | An old quote revision is selected, with a newer revision available. One line has only a free-text equipment description. | Pin the selected revision, show its state, and require a verified equipment mapping for the affected line. The assessment never silently moves to the new revision. | EL-A01, EL-A02 |
| EL-S04 | Rental line quantity is two, with one named equipment ID. The same supplier sub-rental appears under the quote and order. A candidate also contains an unmapped COSponsor unit. | Count at most one serialized allocation from the line, de-duplicate the supplier row, and flag the unmapped source type. Keep uncovered units visible. | EL-A02 |
| EL-S05 | Two options cover the same window. Option A has verified directly attributable costs of 18,000 in the agreed currency and tax basis, and a material transport cost is unknown. Option B has a verified comparable known cost of 20,000. | Show A’s known-cost subtotal and missing transport. Withhold a cheapest-option claim and show what evidence could change the comparison. | EL-A03 |
| EL-S06 | Complete authorized sample data show a qualifying confirmed invoice of 10,000, linked receipts of 3,000, confirmed applied credits of 1,000, and an overdue due date. A separate unallocated receipt of 500 exists. | The approved equivalent of the current outstanding calculation yields 6,000 outstanding and 6,000 overdue for this invoice. Keep the 500 unallocated receipt separate. When policy is pending, show exposure as evidence without credit clearance. | EL-A03 |
| EL-S07 | A user can view a quote but cannot view the supplier rate or customer exposure. A broader-scoped user has already assessed it. | Return only the scoped result. Restricted fields, ranks, counts, reasons, links and previously evaluated results reveal no restricted information. | EL-A07 |
| EL-S08 | Fleet data is stale and supplier retrieval fails. A different complete case has a verified zero known charge. | Preserve stale, unavailable and verified zero as distinct states. Withhold a definitive outcome dependent on the unavailable inputs. | EL-A03, EL-A07 |
| EL-S09 | Approved timesheet has no directly linked invoice, but a confirmed rental-order invoice demonstrably covers the same customer, unit, obligation and period. | Record the alternate billing evidence and clear the missing-link billing-gap signal for that obligation. If coverage cannot be proven, return reconciliation required. | EL-A04 |
| EL-S10 | An approved billing obligation has a draft invoice only. In another complete sample, a verified obligation has zero confirmed coverage and no alternate path. | Show the first as pending confirmation. In the second, classify the verified gap and quantify it only if the agreed basis and completeness support the amount. | EL-A04 |
| EL-S11 | An extension through 15 February overlaps a separate confirmed commitment beginning 10 February for the same unit. The rental has known billing and incomplete costs. | Flag the conflict in the additional period. Show known performance and missing costs. Offer a shortened period or eligible replacement only where supported. | EL-A03, EL-A05 |
| EL-S12 | A quote has one unresolved return condition and one missing supplier commitment. A separate order has no actionable condition. | Group related items under the correct authorized decision, provide next checks, and omit the unrelated order from the actionable queue. | EL-A06, EL-A07 |

For **EL-A01**, replace the illustrative quotation with an approved real case after implementation. Record the selected revision, role, source references, effective dates, rules and independent reviewer calculation. The reviewer must be able to state which option they would take or which specific confirmation is still needed. Keep the supplied synthetic scenarios separate from business validation evidence.
