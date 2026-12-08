# EasyLift Intelligence Engine

Read-only management decision intelligence for EasyLift ERP.

**Read → Analyze → Compare → Explain → Recommend.**
No ERP transaction writes. No automatic business actions.

## What is in this repository
- `docs/` — FDE Delivery Pack v1.0 and Feeder 07 (architecture, contracts, phase posts).
  The Phase 6 reference Repomix exports are intentionally **not** included (ERP proprietary source).
- Intelligence-owned code (evaluator, contracts, tests, integration components) will be added from P01.

## What is NOT in this repository
- EasyLift ERP source code, customer data, credentials, environment configuration or database exports.

## Source baseline
- EasyLift ERP reference: commit `273a07b0d07cfd2f168c6cbc664336137bf72612` (kept in a private repository).

## Project documentation
- Phase records and evidence: `docs/P01/`, `docs/P02/`, `docs/P03/` (later phases add their own folders).
- Technical gap registers: `docs/P02/Gap_Register.md`, `docs/P03/Gap_Register.md`.
- Business questions: `docs/Customer_Validation_Queue/`.
- **Deferred environment-dependent validation and release gates (after P06):** [`docs/Post_P06_Deferred_Validation/`](docs/Post_P06_Deferred_Validation/README.md) — deployment is not authorized; the first post-P06 validation is local ERP integration with Mubashira.
