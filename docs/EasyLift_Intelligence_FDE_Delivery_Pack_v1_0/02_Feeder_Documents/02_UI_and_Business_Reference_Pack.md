# UI and Business Reference Pack
## Native EasyLift reviewer journeys

Use current EasyLift navigation, styles and permissions. The supplied Repomix provides source anchors. Capture approved current-screen evidence during baseline and engineering verification. Sample values below are synthetic. Use outside screenshots only as workflow guidance and preserve EasyLift’s own identity.

## 1. Source references

| ID | Verified source anchor | What the reviewer should recognize | Verification needed |
| --- | --- | --- | --- |
| EL-UI01 Quote | `src/App.tsx`, `src/pages/quotations/QuotationDetailPage.tsx` | Existing quote detail and actions at `/quotations/:id` | Confirm actual role and revision workflow in P00/P01. |
| EL-UI02 Order | `src/App.tsx`, `src/pages/orders/RentalOrderDetailPage.tsx` | Existing rental-order detail at `/rental-orders/:id` | Capture effective-period context and prior quote regression for P04. |
| EL-UI03 Supplier | `src/pages/sub-rental-orders/SubRentalOrderDetailPage.tsx` and the matching route in `src/App.tsx` | Native supplier evidence for authorized users | Verify deep links and protected fields before use. |
| EL-UI04 Shared interaction | `src/layouts/AppLayout.tsx`, `src/components/ProtectedRoute.tsx`, `src/api/apiClient.ts` | Navigation, protected route and authenticated API conventions | Confirm server permission checks independently of UI visibility. |

## 2. First release screen contract

| Order on screen | Required content | Interaction and acceptance |
| --- | --- | --- |
| 1. Decision header | Quote identifier and revision, service window and provenance, assessment time | The reviewer confirms the selected quote and dates. Changing revision or scenario invalidates the previous rendered result. |
| 2. Decision summary | Most relevant supported next step or blocker, with state | Label feasible, conditional, insufficient evidence and infeasible in text. State the covered scope and the action that can resolve a missing fact. |
| 3. Fulfilment comparison | Supported plans with required, verified, conditional and uncovered units by interval | Use a table on wide screens and stacked, labeled plans on smaller screens. Keep reasons with the affected row or plan. |
| 4. Commercial evidence | Authorized amounts with unit, basis and period, known costs, missing components and separate exposure | Withhold ranking if a material cost is unknown. Avoid placeholders or visible differences that disclose restricted data. |
| 5. Evidence details | Source label, observation time, effective period where known, and permitted EasyLift link | Restore focus on close. Preserve context on navigation. An unauthorized link stays outside the response. |

### Worked screen state

| Plan for two required lifting units | Coverage in first conflicting interval | Reviewer sees |
| --- | --- | --- |
| Two owned units | 1 verified, 0 conditional, 1 uncovered | Infeasible for the original start. Show the verified conflict at the permitted detail level. |
| One owned and one supplier unit | 1 verified, 1 conditional, 0 unassigned to a proposed candidate | Conditional. One unit remains unverified until Procurement confirms the commitment. |
| Later-start scenario | Evaluated separately | Clearly label changed dates and show the supported readiness evidence. |

Use the [rulebook](04_Decision_Rulebook.md) for the distinction between verified shortfall and any remainder after conditional coverage.

## 3. Required states and accessibility

| State | Expected behavior |
| --- | --- |
| No assessment or disabled scope | Keep existing quote detail. Show an assess action only where permitted. |
| Loading or superseded request | Show scoped progress. Ignore the result if quote revision, identity or scenario has changed. |
| Missing requirements or stale facts | Explain the missing fact and its effect. Offer a labeled dates scenario when approved. |
| Dependency unavailable | Give safe retry guidance. Preserve native EasyLift use. |
| Revision conflict | Reload the selected quote and let the reviewer reconfirm scenario intent. |
| Narrow view and keyboard | Keep quantity, interval and reason associated. Provide logical focus, visible labels and non-color status cues. |

## 4. Later surfaces and business records

P04 adds effective terms, delivery and billing reconciliation to the order detail. P05 adds a separate extension comparison on the same order. P06 adds an authorized actionable queue with scope-safe counts and stable navigation. Each post identifies the evidence captures required for its release. Actual customer screenshots, print layouts, manual forms and branding changes require approved discovery inputs. This pack defines in-app decision views and references existing ERP records.

Use the [architecture guide](../03_Architecture/01_Architecture_Guide.md), [API contract](../03_Architecture/02_API_and_Engine_Contracts.md) and [validation matrix](../07_Validation_and_Evidence/02_Acceptance_and_Regression_Matrix.md) for implementation and acceptance.
