# P06 Change Manifest — Portfolio Review Queue (EL-W06-03 … EL-W06-05)

Same rules as `docs/P05/P05_Change_Manifest.md`: the public repository is the source of truth; `integration/dotnet` and `integration/react` are copied into the private clone with `scripts/sync_to_clone.ps1`; ERP files are touched only through the listed host lines, in the private clone only. Contract: `docs/P06/P06_Portfolio_Queue_Contract_v1.md` rev 1.1 (accepted, P06-A5 option A).

## A. New Intelligence-owned files

| File | Step | Purpose |
|---|---|---|
| `evaluator/src/easylift_evaluator/queue_engine.py` | 3 | Rules `EL-QUEUE-1.0` (contract §4.1 – §4.6): quotation findings from the decision plan, order findings per (state, next check), reviewer-function table, decision date and order, counts, completeness, limitations. Pure, no clock / database / network |
| `evaluator/src/easylift_evaluator/service.py` (route added) | 3 | `POST /internal/v1/portfolio-queue:evaluate` (same token rule; shape + semantic checks of the input and of its own answer; earlier routes unchanged) |
| `evaluator/tests/test_queue_engine.py`, `test_queue_service.py` | 3 | Oracle Q01 – Q18 equal to the hand-calculated answers; example 03 → 04; rule unit tests; route token / contract / regression tests |
| `…/Contracts/PortfolioQueueContracts.cs` | 3 | C# shapes of request, input, evaluation and public result; fixed code tables (§4.2, §4.4) |
| `…/Common/IIntelligenceQueueReadStore.cs`, `EasyLift.Infrastructure/Intelligence/IntelligenceQueueReadStore.cs` | 3 | Two bounded candidate reads (§3.2): open, latest, rental quotations (Valid Until ≥ assessment day; Revised excluded); billable orders. Same scoped read-only context, one snapshot |
| `IntelligenceReadDbContext.cs` (additive) | 3 | Keyless `QueueQuotationRow` on `Quotations` (adds `ValidUntil`); the P01 / P02 `QuotationRow` read is unchanged |
| `…/Queue/QueueAccess.cs` | 3 | Caller capabilities (§3.1) and the authorization fingerprint for page tokens (§6) |
| `…/Queue/QueueSignalMapper.cs` | 3 | The caller's own P01 / P02 or P04 result → opaque signals (plan refs, codes, periods); failed / degraded source → `not_assessed` with reason |
| `…/Queue/QueueInputBuilder.cs` | 3 | `portfolio_queue_input`: keys A1…, tie-break rank by (number, id), source counts and bounds |
| `…/Queue/QueueEvaluationValidator.cs` | 3 | .NET check of the evaluator answer (§7, mirrors `check_queue_evaluation_semantics`) |
| `…/Queue/IQueueEvaluatorClient.cs`, `EvaluatorHttpClient.cs` (`QueueEvaluatorHttpClient`) | 3 | Private evaluator call (token, timeout, size bound) |
| `…/Queue/QueuePageTokens.cs` | 4 | Stateless HMAC-SHA256 page tokens bound to caller authorization context, normalized filters, rule version and assessment day (§6 rev 1.1); key derived from the reader connection string (server-only) |
| `…/Queue/PortfolioQueueService.cs` | 3 / 4 | Request check (400), token check (400), scope first, candidate reads, each candidate through the accepted P01 / P02 or P04 service as the same caller (budget 25 s; later candidates `deadline_exceeded`), evaluator + validation (503), links from the anchor id, one page |
| `EasyLift.API/Controllers/Intelligence/IntelligencePortfolioQueueController.cs` | 4 | `POST /api/intelligence/v1/portfolio-queue:query`; feature flag; 4 KB body; `no-store`; queue permission checked again; source access built with the same rules as the P01 / P02 and P04 controllers |
| `IntelligenceServiceCollectionExtensions.cs` (additive) | 3 / 4 | Registers the queue read store, evaluator client, page tokens and service |
| `integration/react/src/features/intelligence/PortfolioQueuePage.tsx`, `portfolioQueueApi.ts`, `portfolioQueueTypes.ts` | 4 | Review queue page: filters, list with finding / next check / reviewer, links to the exact record, loading / partial / no-source / verified-empty / unavailable states, paging with restart on 400, limitations, "not saved" |
| `EasyLift.Intelligence.Tests/QueueUnitTests.cs`, `QueueTestData.cs` | 3 / 4 | Signals, input, validator, page tokens (no database, no evaluator) |
| `EasyLift.Intelligence.Tests/PortfolioQueueServiceTests.cs` | 3 – 5 | Service with in-memory candidates, canned P01 / P02 / P04 results and the real evaluator: Q01 – Q18, S06, S08 – S14, 400 / 503 |
| `EasyLift.Intelligence.Tests/QueueReadTests.cs` | 3 | Candidate reads on fixture 31 as the reader (S01 – S03, order, bound) |
| `integration/db/postgres/30_reader_grants_p06_queue.sql` | 3 | Reader grant `Quotations.ValidUntil` (only new column) |
| `integration/db/postgres/31_test_fixtures_p06_queue.sql` | 3 / 5 | TP6 quotations and orders (EL-S12 real path, selection negatives, bound), four TST queue users (disposable DB only) |
| `scripts/p06_host_lines.ps1` | 4 | Adds the host lines of section B to the private clone; idempotent; refuses the original ERP folder |
| `scripts/p06_api_checks.ps1`, `scripts/p06_check_evidence.py` | 5 | Live API checks A – L; schema + result-rule check of the saved answers |
| `scripts/p06_regression.ps1` | 5 | EL-T17 checksums (reuses `p05_state_snapshot.sql`), repeated / concurrent queries, evaluator-down and feature-off modes |

**Reader grants:** one column added — `Quotations.ValidUntil` (script 30). Everything else uses columns granted in P01 / P02.

## B. Existing EasyLift files touched (private clone only, by `scripts/p06_host_lines.ps1`)

| File | Change | Lines |
|---|---|---|
| `EasyLift-Server/EasyLift.Application/Common/Permissions/EndpointPermissionMap.cs` | `["IntelligencePortfolioQueue.Query"] = "Intelligence.PortfolioQueue.View"` (never `*`) | +1 |
| `EasyLift-Server/EasyLift.Application/Common/Permissions/PermissionCatalog.cs` | Screen "Review queue (portfolio)" with `Intelligence.PortfolioQueue.View` (no role gets it automatically) | +5 |
| Client route file (the file with the `/rental-orders/:id` route) | Import + route `/intelligence/review-queue` → `PortfolioQueuePage` (copied from the rental order route line) | +2 |
| `EasyLift-Client/src/layouts/AppLayout.tsx` | Navigation entry "Review queue" (copied from the Rental Orders entry) | +1 |

No ERP handler, query, transaction, existing permission or existing role is changed. P01 – P05 contracts, rules, services and views are unchanged (the queue calls them).

## EL-W06-06 — closure changes

| File | Change |
|---|---|
| `evaluator/src/easylift_evaluator/queue_contract.py` | `_check_quotation_findings`: findings only from the decision plan (G-P06-07) |
| `…/Queue/QueueEvaluationValidator.cs` | `CheckQuotationFindings`: same rule in .NET (G-P06-07) |
| `evaluator/tests/test_queue_contract.py`, `EasyLift.Intelligence.Tests/QueueUnitTests.cs` | +3 Python, +2 .NET negative tests |
| `integration/react/src/features/intelligence/PortfolioQueuePage.tsx` | Page wrapped in `<AppLayout>` (G-P06-05) |
| `docs/P06/P06_Closure_Summary.md`, `Gap_Register.md`, `docs/Post_P06_Deferred_Validation/P06_Deferred_Items.md` | Closure records |
