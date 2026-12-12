# P05 Change Manifest — Extension and Renewal (EL-W05-03 … EL-W05-05)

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
| `integration/db/postgres/28_test_fixtures_p05_extension.sql` | 2 | Fixtures C01 – C15 (disposable DB only) |

**Reader grants:** none added — every P05 read uses columns already granted in P01 / P02 (`RentalOrders.PlannedReturnDate`, `Mobilizations.*` read columns incl. `Status`, `SubRentalOrders` linked-order and plate columns).

## B. Existing EasyLift files touched (private clone only)

None in EL-W05-03 or EL-W05-04. The endpoint, permission and page host lines follow in EL-W05-05.
