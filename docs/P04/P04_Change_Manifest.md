# P04 Change Manifest — Active Rental Performance (EL-W04-02 … EL-W04-05)

Same rules as `docs/P01/Change_Manifest.md`: the public repository is the source of truth; `integration/dotnet` and `integration/react` are copied into the private clone with `scripts/sync_to_clone.ps1`; ERP files are touched only through the listed host lines, in the private clone only, never in the original ERP folder. No ERP handler, transaction, permission of an existing role, or shared database is changed. Nothing is deployed.

## A. New Intelligence-owned files

| File | Step | Purpose |
|---|---|---|
| `contracts/order-performance-v1/*` (+ packaged copy in the evaluator) | 2b | Typed contract, examples |
| `evaluator/src/easylift_evaluator/order_contract.py` | 2b / 3 | Shape + semantic checks (input and own output) |
| `evaluator/src/easylift_evaluator/order_engine.py` | 3 | Rules EL-ORDER-1.0 (segment states) |
| `evaluator/src/easylift_evaluator/service.py` (route added) | 3 | `POST /internal/v1/order-performance:evaluate` (same token rule; quotation route unchanged) |
| `…/Common/OrderPerformanceReadModels.cs`, `IIntelligenceOrderReadStore.cs` | 2b–4 | Read-only order, source and economics reads |
| `…/Contracts/OrderPerformanceContracts.cs` | 3 / 5 | C# shapes of the internal and public messages |
| `…/Orders/EffectiveObligationBuilder.cs` | 2b / 3 | Obligations × calendar-month segments; order-term states |
| `…/Orders/OrderInputBuilder.cs` | 3 / 4 | Evaluator input (opaque keys, §3a line copies, collections, costs, field scope) |
| `…/Orders/OrderEvaluationValidator.cs` | 3 | .NET check of the evaluator answer (contract §5, G-P04-07) |
| `…/Orders/IOrderEvaluatorClient.cs`, `EvaluatorHttpClient.cs` (`OrderEvaluatorHttpClient`) | 3 | Private evaluator call (bounded, token) |
| `…/Orders/OrderPerformanceResultMapper.cs`, `OrderPerformancePreviewService.cs` | 5 | Public result; 400/404/409/503 handling; logging (F-P03-01 rule) |
| `EasyLift.API/Controllers/Intelligence/IntelligenceRentalOrdersController.cs` | 5 | `POST /api/intelligence/v1/rental-orders/{id}/performance:preview`; feature flag; 4 KB body; no-store |
| `IntelligenceReadDbContext.cs`, `IntelligenceReadStore.cs`, `IntelligenceServiceCollectionExtensions.cs` (additive) | 2b–5 | Separate keyless rows; registration |
| `integration/react/src/features/intelligence/OrderPerformancePanel.tsx`, `orderPerformanceApi.ts`, `orderPerformanceTypes.ts` | 5 | Native panel on the rental order page |
| `integration/db/postgres/19_…`, `20_…`–`25_…`, `26_…` | 2b–5 | Fixtures (disposable DB only), reader grants and read-only proofs |
| `scripts/p04_host_lines.ps1`, `scripts/p04_api_checks.ps1` | 5 | Host lines (clone only, idempotent); direct API checks |

## B. Existing EasyLift files touched (private clone only; minimal, additive) — `scripts/p04_host_lines.ps1`

| Existing file | Change | Change class |
|---|---|---|
| `EasyLift.Application/Common/Permissions/EndpointPermissionMap.cs` | `IntelligenceRentalOrders.Preview` -> `Intelligence.OrderPerformance.View` (1 line, never `"*"`) | config/flag |
| `EasyLift.Application/Common/Permissions/PermissionCatalog.cs` | Module "Intelligence" > new screen "Order performance (rental order billing check)" (view-only, no route) > `Intelligence.OrderPerformance.View` (5 lines) | config/flag |
| `src/pages/orders/RentalOrderDetailPage.tsx` | Import + `<OrderPerformancePanel orderId={order.id} />` above the linked sub-rentals panel (2 lines); the panel renders nothing unless `VITE_INTELLIGENCE_ENABLED=true` and the user has `Intelligence.OrderPerformance.View` and `Sales.RentalOrders.View` | isolated UI |
| `EasyLift.API/Program.cs` | Not changed in P04: `AddIntelligence(...)` (P01) now also registers the order services | — |

**Configuration (not committed, environment variables only):** `Intelligence__OrderPerformance__AmountsApproved` and `Intelligence__OrderPerformance__CostsApproved` (both default **off**; contract §7). Without them collections and costs are not read and are returned as `null`.

**Reader grants added (disposable DB):** 20 (order terms), 22 (timesheets, invoice source / period, invoice lines), 24 (vendor bills). Each has a read-only proof (21, 23, 25).
