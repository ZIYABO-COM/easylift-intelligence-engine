# Architecture Guide
## Native EasyLift integration, decisions and boundaries

**Status:** Proposed engineering baseline. The paired source snapshots show the integration points. P00 confirms current repositories and intended provider. Later gates establish runtime proof.

## 1. Observed integration points

| Area | Direct evidence in the supplied baseline | Proposed use |
| --- | --- | --- |
| API and Application | `EasyLift.API/EasyLift.API.csproj` and `EasyLift.Application/EasyLift.Application.csproj` target .NET 8. `EasyLift.API/Program.cs` wires MediatR, bearer auth and provider-specific contexts. | Add a controller entry and Application query to the existing boundary. Respect the checked-out stack and established conventions. |
| Data access | `EasyLift.Application/Common/Interfaces/IEasyLiftDbContext.cs` exposes source entities and write-capable context methods. `EasyLift.API/Program.cs` contains both PostgreSQL and SQL Server branches. | Give the new query a narrow read dependency and provider-specific read identity. Verify the deployed provider before claiming support. |
| Identity | `EasyLift.Infrastructure/Services/JwtTokenGenerator.cs` issues role claims. Quotation and rental-order controllers show existing authentication and mutation restrictions. | Use existing server identity, then check intelligence entitlement, record scope and field scope. |
| Experience | `package.json`, `src/App.tsx`, `src/api/apiClient.ts` and native quotation/order detail pages show React, TypeScript and existing route/API conventions. | Add intelligence to native quotation and order workflows. Preserve the existing client base URL, route patterns and business actions. |

## 2. Target architecture

```mermaid
flowchart LR
    UI["Native EasyLift React"] --> API["EasyLift .NET API"]
    API --> Q["MediatR read query"]
    Q --> DB["Scoped ERP read adapter"]
    Q --> PY["Private Python evaluator"]
```

| Component | Responsibility | Boundary |
| --- | --- | --- |
| Native client | Approved scenario inputs, status, comparison, evidence navigation and recovery | Existing authentication context and the browser-facing .NET API |
| API and Application | Identity, access decisions, request validation, application query orchestration, private caller and result validation | Existing API/project boundaries. Owns authorized links and response templates. |
| Read adapter | Minimal projections, verified joins, grain, completeness and observation | Dedicated provider-specific read identity. Explicit read interface. |
| Private Python evaluator | Deterministic interval, capacity, approved financial and advisory rules | Scoped DTOs and opaque evidence keys. No ERP access, user bearer token, provider model or business mutation. |
| Existing ERP | Source of truth and business actions | Approvals, reservations, dispatch, invoicing and edits stay in established workflows. |

The flow is browser → .NET API → scope authorization → read projection → private evaluation → result and evidence validation → native response. Scope travels with the request. Each result is bound to the request correlation, exact anchor, service window, policy and rule version. Reviewers act through EasyLift’s existing workflow.

## 3. Architecture decisions

| ADR | Decision and reason | Consequence and proof |
| --- | --- | --- |
| EL-ADR01 Native integration | Use EasyLift’s existing React and .NET entry points to preserve the decision context and avoid a separate sign-in or workflow. | Prove quote and order behavior with intelligence off, on and unavailable. |
| EL-ADR02 Clean Architecture and CQRS | Put orchestration behind an Application query. Keep ERP infrastructure and private HTTP behind narrow interfaces. Keep rule evaluation out of the controller and UI. | Inspect dependencies, reuse safe existing queries where compatible, and test the route through the real boundary. |
| EL-ADR03 Dedicated read identity | Read the existing ERP source through restricted provider grants. A write-capable context would expose unnecessary authority. | Verify effective grants and prove representative writes fail. Inspect indirect privilege paths and unchanged ERP business state. |
| EL-ADR04 Private deterministic evaluator | Use the approved Python boundary for versioned pure evaluation and independent scenario testing. .NET stays responsible for source access and authorization. | One additional runtime dependency. Prove identity, schema/semantic compatibility, deadlines and graceful degradation. Resolve the approved hosting path before release. |
| EL-ADR05 Transient preview | Keep quotation and extension assessment request-scoped. The engine’s purpose is to support a decision in the source workflow. | Preview creates no ERP records. Any later persistence or external action requires reviewed architecture and business scope. |
| EL-ADR06 Add capabilities in order | Quote first. Derive later performance, renewal and queue views only after their source and authority are verified. | Review separate order, extension and queue contracts before building those phases. |

## 4. Database strategy

Use a narrow, typed read repository adapted to the confirmed provider. Keep ERP schema and the existing transactional repository protected. Build allowlisted projections with provider-verified query behavior. Filter eligible statuses, deletion and business scope explicitly. Select only required fields and bounded windows. Correlate joins at the business grain before aggregation and keep independently observed periods separate.

For staging, provision a dedicated identity with approved object reads and verified absence of direct and indirect writes. Confirm the provider’s effective grants and a representative denied-write test. Keep evaluator credentials limited to approved service identity and never provision it with an ERP connection. A proposed new view, index or deployment change needs impact review and separate approval if it changes the ERP schema or operational scope.

## 5. Contract, operations and later phases

The initial HTTP boundary is defined in [API and Engine Contracts](02_API_and_Engine_Contracts.md), with machine-readable examples beside it. Use the [read projection feeder](03_Read_Projections_and_Evidence.md) for source grain and evidence obligations and [deployment design](04_Deployment_and_Operations.md) for provider, identity, deadlines and disablement. P04 through P06 each define and review their own typed contracts using the same invariants and current source.

See [engineering guardrails](../04_Engineering_Guardrails/01_Engineering_and_Security_Guardrails.md) for enforcement and [validation](../07_Validation_and_Evidence/01_Validation_and_Evidence_Standard.md) for proof.
