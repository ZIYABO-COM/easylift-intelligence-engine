# P04 Closure Summary — Active Rental Performance (EL-C02)

**Status:** engineering closure submitted for review (EL-W04-06). Local engineering only: no staging, production or cloud deployment; no real customer data. External, customer and release validation remains outstanding in `docs/Post_P06_Deferred_Validation/` (DV-P04-01 … DV-P04-07).

The exact final tested public commit and private clone checkpoint are recorded in the EL-W04-06 closure post (a document cannot contain the SHA of the commit that contains it).

## 1. Work items

| Work item | Content | Review |
|---|---|---|
| EL-W04-01 | Entry review and plan (`P04_Entry_Review_and_Plan.md`) | Accepted |
| EL-W04-02 | Typed `order-performance v1` contract (Step 2a), schema, examples, contract tests, effective-obligation projection, grants 20 / 21 (Step 2b) | Accepted |
| EL-W04-03 | Reconciliation: reads (grants 22 / 23), evaluator input with §3a line-copy proof, rules `EL-ORDER-1.0`, .NET validation, EL-T28 / EL-T29 oracles | Accepted |
| EL-W04-04 | Collections (per-invoice aggregation, EL-M14) and attributable costs (grants 24 / 25), default-off scope switches | Accepted |
| EL-W04-05 | Endpoint, permission `Intelligence.OrderPerformance.View`, native rental-order panel, API checks, regression | Accepted subject to one authorization correction |
| EL-W04-06 | Correction G-P04-16 (invoice evidence only with `Finance.Invoices.View`, at the server boundary), re-verification, this summary, deferred register | This submission |

## 2. Acceptance coverage (local)

| Requirement | Evidence |
|---|---|
| EL-C02 / EL-FN05 — order performance assessment | Contract §1–§9; `OrderPerformancePreviewService`; panel screenshots `evidence/step5_screen/` |
| EL-R06 / EL-T28 — alternate coverage only with demonstrated obligation | `OrderOracleTests` S09, S09-N1 … N8 (fixture 19); live TP4-RO-50 (`api_RO50_*.json`) |
| EL-T29 — draft, verified gap, missing attribution | `OrderOracleTests` S10a, S10b, S10b-N1 / N2; live TP4-RO-51 |
| EL-A03 / EL-A04 — states, reasons, next checks, no invented values | Engine order of evaluation (contract §3 notes); amounts always withheld (`basis_not_approved`); limitations on every result |
| EL-A07 / EL-P01 / EL-P02 / EL-P05 — authorization of contributing and derived information | 401 / 403 / 404 API checks; EL-T14 narrow / broad differential; G-P04-16 tests and API checks E5, F2, G4 |
| EL-M14 — collections without multiplication | `OrderEconomicsTests` (11,500.00 / 500.00, not 23,000 / 1,000) |
| EL-T17 — no ERP writes | `p01_step6_regression.ps1 -Mode on` (EL-T17 rows) |
| Quotation capability unchanged | P01 regression 21 / 21; API check N; quotation route tests |
| Read-only database access | Proofs 21, 23, 25 (`default_transaction_read_only = on`, refused reads and writes) |

## 3. Final test totals

Recorded in `docs/P04/evidence/step6_*` and in the closure post (.NET, Python, API checks, regression, schema check).

## 4. Registers

- **Technical gap register:** `docs/P04/Gap_Register.md` — G-P04-01 … G-P04-16 (G-P04-02, -07, -08, -16 fixed; others nonblocking and recorded).
- **Customer validation queue:** `docs/Customer_Validation_Queue/P04_Business_Questions.md` — P04-A1 … A5, B1, B2, C1, D1 (open; fallbacks documented, none turned into customer policy; P04-A2 alternate coverage remains open for Finance).
- **Post-P06 deferred validation:** `docs/Post_P06_Deferred_Validation/P04_P06_Deferred_Items.md` — DV-P04-01 … DV-P04-07.

## 5. Preserved limitations

EL-D07 (billing policy and period allocation), EL-D08 (no historical terms), EL-D09 (role and field scope), P04-A2 (alternate coverage evidence), unsupported rate bases `not_assessable`, gap amounts withheld, G-P04-09 … G-P04-15.

## 6. ERP touch points

Three host lines in the private clone only (`P04_Change_Manifest.md` §B): `EndpointPermissionMap.cs` (+1), `PermissionCatalog.cs` (+5), `RentalOrderDetailPage.tsx` (+2). No ERP handler, transaction, existing role or shared database changed. Reconciliation with the latest ERP source: DV-P04-06 (with Mubashira after P06).

## 7. Next

After acceptance of this closure: P05 according to its published instructions, then P06, then local integration with Mubashira's latest authorized ERP source.
