# Identity, Permissions and Field Scope

**Authority:** Product Bible EL-R07 through EL-R09 and EL-A07. This document defines business intent and minimum read scopes. Proposed mappings require EasyLift owner approval and runtime verification.

## 1. Business roles

| Persona | Candidate EasyLift roles to verify | Required intelligence view | Authority for subsequent action |
| --- | --- | --- | --- |
| Commercial or rental reviewer | Management, SalesUser where scoped | Authorized quotation and its commercial terms, proposed fulfilment, and permitted review outcomes | Existing quotation review and approval workflows. Finance inputs appear only when separately authorized. |
| Fleet or operations reviewer | OperationsUser, Management where scoped | Equipment requirement, readiness, booking conflicts, permitted deployment evidence and actions to verify | Existing equipment, allocation, mobilization and delivery processes |
| Supplier or procurement reviewer | InventoryUser, Management where scoped | Authorized sub-rental requirement, supplier availability, terms and confirmations within procurement scope | Existing supplier order and confirmation workflow |
| Finance reviewer | AccountsUser, Management where scoped | Authorized billing, collections, credit exposure, supplier bills and approved cost attribution | Existing invoicing, collection, credit and finance policies |
| Management approver | Management or Admin where existing authority applies | Decision summary and facts within authorized record and field scope | Existing delegated approvals. Final quote approval in the observed controller is Admin. |

## 2. Observed implementation boundary

- `QuotationsController.cs` protects the controller with `[Authorize]`. It uses explicit roles on mutations, including Admin or Management for sales review approval and Admin for final approval.
- `RentalOrdersController.cs`, `EquipmentController.cs`, `TimesheetsController.cs`, `InvoicesController.cs` and `SubRentalOrdersController.cs` also show controller-level authorization. Read action attributes alone establish neither the deployed record scope nor authorization to combine these records in a decision.
- The client’s `src/App.tsx` shows protected routes for quotations and rental orders. `src/utils/permissions.ts` reads role information from local storage for presentation. The engine’s effective authorization must be verified server-side.
- The observed controller roles describe ERP behavior. New intelligence views require affirmative mapping to role, record, and field permissions.

## 3. Business access rules

| ID | Rule | Acceptance evidence |
| --- | --- | --- |
| EL-P01 | Authorize the decision anchor and each contributing field before exposing a result. Require approved customer, site, business or record scope as applicable. Deny access when scope cannot be established. | A user with quote access and no finance scope sees the permitted quotation assessment only. |
| EL-P02 | Recompute a scoped result from permitted inputs or suppress a dependent result. Apply this to comparisons, counts, priorities, cached results, links, and explanations. | A restricted financial value cannot be inferred from a rank, threshold alert, queue count, alternative order, or reason text. |
| EL-P03 | Minimize workforce data. Use readiness status or permitted operational identifiers. Exclude payroll, bank details, Emirates ID, license number, and raw HR records from general rental assessment. | Fleet sees the permitted readiness result without sensitive payroll or identity fields. |
| EL-P04 | Restrict supplier rates, ownership terms, customer balances, and cost detail to the approved field scopes. Scope conflicts to the minimum authorized detail. | A reviewer may see an equipment conflict without seeing another customer, supplier rate, or protected job details. |
| EL-P05 | Apply the same scope to detail views, queue summaries, and links. Use a neutral unavailable state if the user cannot access a supporting fact. | A restricted source cannot be exposed via direct links, search, or a different view of the same decision. |
| EL-P06 | Keep assessment outputs advisory. ERP approval, reservations, billing, payment and work assignment remain in existing authorized actions. | A reviewer can inspect the decision and supporting links. Engine activity introduces no ERP business record changes. |

An authorized restricted-data workflow may direct an authorized owner to verify a condition through EasyLift. Any message that depends on whether a protected condition actually exists requires the same authorization as that condition.

See the [engineering controls](../04_Engineering_Guardrails/01_Engineering_and_Security_Guardrails.md) and [validation matrix](../07_Validation_and_Evidence/02_Acceptance_and_Regression_Matrix.md) for end-to-end and differential proof.
