# P05 Change Manifest — Extension and Renewal (EL-W05-03 … EL-W05-06)

Same rules as `docs/P01/Change_Manifest.md` and `docs/P04/P04_Change_Manifest.md`: the public repository is the source of truth; `integration/dotnet` and `integration/react` are copied into the private clone with `scripts/sync_to_clone.ps1`; ERP files are touched only through listed host lines, in the private clone only, never in the original ERP folder. No ERP handler, transaction, permission of an existing role, or shared database is changed. Nothing is deployed.

## A. New Intelligence-owned files

| File | Step | Purpose |
|---|---|---|
| `contracts/order-extension-v1/*` (+ packaged copy in the evaluator) | 2 | Typed contract, examples, independent oracle |
| `evaluator/src/easylift_evaluator/extension_contract.py` | 2 | Shape + semantic checks (input, evaluation, public result) |
| `evaluator/src/easylift_evaluator/extension_engine.py` | 3 | Rules `EL-EXT-1.0` (contract §3.7 – §3.9) |
| `evaluator/src/easylift_evaluator/service.py` (route added) | 3 | `POST /internal/v1/order-extension:evaluate` (same token rule; quotation and order routes unchanged) |
| `…/Contracts/OrderExtensionContracts.cs` | 3 | C# shapes of the internal messages |
| `…/Common/IIntelligenceExtensionReadStore.cs` | 3 | Four read-only reads: planned return date, completed mobilizations (release evidence), this order's mobilizations (handover evidence), sub-rentals linked to the order (supplier cover) |
| `…/Extensions/ExtensionScenarioBuilder.cs` | 3 | Order status, current last day, additional window (§3.1 – §3.3) |
| `…/Extensions/CommitmentClassifier.cs` | 3 | Hold classes and release evidence (§3.4 rev 1.1) |
| `…/Extensions/ExtensionFactsReader.cs` | 3 | All reads of one preview (inside the P01 snapshot transaction) |
| `…/Extensions/ExtensionInputBuilder.cs` | 3 | Evaluator input with opaque keys, supplier cover, replacement candidates, bounds (§3.5, §4) |
| `…/Extensions/ExtensionEvaluationValidator.cs` | 3 | .NET check of the evaluator answer (§5) |
| `…/Extensions/IExtensionEvaluatorClient.cs`, `EvaluatorHttpClient.cs` (`ExtensionEvaluatorHttpClient`) | 3 | Private evaluator call (bounded, token) |
| `IntelligenceReadStore.cs`, `IntelligenceServiceCollectionExtensions.cs` (additive) | 3 | The four reads; registration of the read interface and the evaluator client |
| `EasyLift.Intelligence.Tests/Extension*.cs` | 3 | Scenario, hold-class, input, validator and database read tests |
| `…/Contracts/OrderExtensionPublicContracts.cs` | 4 | C# shapes of the public request and result (contract §2, §6) |
| `…/Extensions/ExtensionHistoryBuilder.cs` | 4 | History = the accepted P04 result of the same order and caller, summarised, never recomputed (§3.10) |
| `EasyLift.Intelligence.Tests/ExtensionHistoryTests.cs` | 4 | History scope, P04 reuse, failure isolation |
| `…/Extensions/ExtensionResultMapper.cs` (+ `ExtensionAccess`) | 5 | Public result with field scope levels A / B / C, gap-free evidence numbering, links only to approved screens (§6 – §7) |
| `…/Extensions/OrderExtensionPreviewService.cs` | 5 | Request check (400), scope (404), one read snapshot, stamp (409), not-assessable without the evaluator, evaluator + validation (503), history, mapping |
| `EasyLift.API/Controllers/Intelligence/IntelligenceOrderExtensionController.cs` | 5 | `POST /api/intelligence/v1/rental-orders/{id}/extension:preview`; feature flag; 4 KB body limit; `no-store`; access built from permissions and the default-off switch `Intelligence:OrderExtension:OtherOrderIdentityApproved` |
| `IntelligenceServiceCollectionExtensions.cs` (additive) | 5 | Registers the preview service |
| `integration/react/src/features/intelligence/OrderExtensionPanel.tsx`, `orderExtensionApi.ts`, `orderExtensionTypes.ts` | 5 | Extension check panel on the rental order page (date picker, result per line, options, history, limitations) |
| `EasyLift.Intelligence.Tests/ExtensionPreviewServiceTests.cs` | 5 | 400 / 404 / 409 / 503, not assessable, field scope levels A / B, narrow caller, history failure, repeated previews |
| `scripts/p05_host_lines.ps1` | 5 | Adds the three host lines (section B) to the private clone; idempotent; refuses the original ERP folder |
| `scripts/p05_api_checks.ps1` | 5 | Live API checks A – L (+ R06 with the identity switch on) on the disposable database |
| `integration/db/postgres/29_test_fixtures_p05_api.sql` | 5 | Three TST extension roles and users (disposable DB only) |
| `docs/P05/Gap_Register.md`, `docs/Post_P06_Deferred_Validation/P04_P06_Deferred_Items.md` (DV-P05-01 – 05) | 5 | Technical gaps and deferred validations |
| `…/Extensions/ExtensionResultMapper.cs` (correction) | 6 | G-P05-08: only evidence used by the result is published, renumbered without gaps |
| `evaluator/src/easylift_evaluator/extension_contract.py` (check added) | 6 | Public-result semantic check rejects evidence not referenced by the result |
| `integration/db/postgres/p05_state_snapshot.sql`, `scripts/p05_step6_regression.ps1` | 6 | EL-T17 before / after record checksums (10 tables + write counters, read-only session), repeated / concurrent previews, evaluator-down and feature-off modes |
| `docs/P05/P05_Closure_Summary.md` | 6 | Closure summary and acceptance matrix |
| `integration/db/postgres/28_test_fixtures_p05_extension.sql` | 2 | Fixtures C01 – C15 (disposable DB only) |

**Reader grants:** none added — every P05 read uses columns already granted in P01 / P02 (`RentalOrders.PlannedReturnDate`, `Mobilizations.*` read columns incl. `Status`, `SubRentalOrders` linked-order and plate columns).

## B. Existing EasyLift files touched (private clone only, by `scripts/p05_host_lines.ps1`)

| File | Change | Lines |
|---|---|---|
| `EasyLift-Server/EasyLift.Application/Common/Permissions/EndpointPermissionMap.cs` | `["IntelligenceOrderExtension.Preview"] = "Intelligence.OrderExtension.View"` (never `*`) | +1 |
| `EasyLift-Server/EasyLift.Application/Common/Permissions/PermissionCatalog.cs` | Screen "Order extension (extension check)" with `Intelligence.OrderExtension.View` (no role gets it automatically) | +5 |
| `EasyLift-Client/src/pages/orders/RentalOrderDetailPage.tsx` | Import + `<OrderExtensionPanel orderId={order.id} />` below the order performance panel | +2 |

No ERP handler, query, transaction, existing permission or existing role is changed. EL-W05-03 and EL-W05-04 touched no ERP file.
