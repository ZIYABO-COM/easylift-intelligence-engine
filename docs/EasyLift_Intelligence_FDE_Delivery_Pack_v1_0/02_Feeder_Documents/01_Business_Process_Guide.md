# Business Process Guide
## Rental decisions from quotation through renewal

**Authority:** [Product Bible](../01_Product_Bible/01_Product_Bible.md). Current workflow statements reflect the supplied source and discussion. Owners confirm the actual operating process, exception ownership and timing in discovery.

## 1. Current-to-target workflow

| Decision point | Current EasyLift source trail | Friction to confirm with the business | Target intelligence action | Human owns |
| --- | --- | --- | --- | --- |
| Quote and commitment | Quotation → exact revision → requirement lines. Bookings, equipment and supplier records are separate. Quote conversion can create a rental order with explicit rental dates. | Requested dates and equipment class may be absent or described in text. Cross-module checks can be manual. | Compare full-window plans, show the uncovered part and request the material confirmation. | Commercial selects terms. Operations confirms fleet readiness. Procurement confirms supplier capacity and terms. |
| Active rental | Rental order → order lines and mobilizations → timesheets → applicable invoicing and receipts. Supplier order and bills form a separate source trail. | The agreed obligation, work, billing and cost may use different time grains or source links. | Select the effective period, reconcile applicable invoice paths and identify verified gaps or review needs. | Operations validates delivery. Finance verifies billed and collected amounts and follows existing correction procedures. |
| Renewal | Current order, effective terms, projected end/release, future commitments and known performance. | A planned return and a confirmed commitment can have conflicting operational implications. | Evaluate a separate proposed additional window with evidence and available alternatives. | Commercial or management chooses the offer. Existing ERP processes own the resulting change. |
| Portfolio review | Verified findings from implemented quotation and order decisions. | A reviewer needs relevant work surfaced within their scope. | Group actionable findings and link to the source decision and evidence. | The existing responsible function handles the action. |

## 2. Before commitment — operating steps

1. Start from the actual quotation, identify the exact revision and select the requirement line and rental period. Use the stated period when its provenance is verified. A changed-date scenario is visibly distinct from the quote.
2. Commercial confirms required quantity, equipment class, site and any staffing or clearance obligation. Missing date or fit evidence leads to a specific check.
3. Compare supported company-owned, investor-owned, supplier and mixed plans over the same interval. Operations or Procurement validates a material pending condition.
4. Review scoped economics and customer exposure where authorized. A commercial unknown limits the affected recommendation. Operational feasibility remains a separate result.
5. The authorized manager acts through the existing quote or order workflow. The engine leaves no booking or approval behind.

## 3. During delivery and renewal

**Performance:** Pick an effective order period. Verify the obligation and applicable revision. Match observed deployment and approved work to the obligation. Compare draft, confirmed and applicable alternate billing for the same period. Distinguish a verified gap from incomplete reconciliation. Link the next verification to the relevant order or billing evidence.

**Renewal:** Enter a proposed additional interval, compare it with confirmed independent commitments and known job performance, and show a changed date or eligible substitute only when supported. If the planned return is uncertain, identify the release confirmation needed. Existing order dates remain the observed baseline throughout the preview.

## 4. Exception ownership

| Exception | Route to | Decision boundary |
| --- | --- | --- |
| Free-text requirement or missing service dates | Commercial | Use approved scenario dates or request structured evidence before claiming a verified match. |
| Overlap, incomplete unit coverage or uncertain release | Fleet Operations | Identify the affected unit or period at the approved visibility level. |
| Unconfirmed supplier capacity or rate | Procurement | Keep the plan conditional and identify the specific commitment still needed. |
| Pending billing, possible alternate invoice, missing cost attribution | Finance with Operations or Commercial | Present reconciliation required until period and source coverage establish the result. |
| Restricted facts | Access owner | Provide the permitted assessment. Suppress any result that reveals a restricted input. |
| Failed or stale read | Technical/environment owner | Show the status and relevant limitation. Keep native EasyLift work available. |

See the [rulebook](04_Decision_Rulebook.md), [UI and business references](02_UI_and_Business_Reference_Pack.md), and [discovery register](../05_Execution/03_Discovery_and_Decision_Register.md) for rule details, field evidence and decisions to confirm.
