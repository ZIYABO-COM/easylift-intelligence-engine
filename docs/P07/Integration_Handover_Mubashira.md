# EasyLift Intelligence — Integration handover for Mubashira (P01 – P07)

**Purpose:** verify the complete intelligence-enabled EasyLift on your machine against your latest authorized ERP source.
**Not authorized:** staging or production deployment, changes to ERP business rules, transactions, permissions or shared databases.

## 1. Accepted source checkpoints
| Item | Value |
|---|---|
| Engine repository | `ZIYABO-COM/easylift-intelligence-engine`, branch `main` |
| P07 closure / final tested engine source | `a9345f5` / see the P07 closure summary for the final tested commit |
| ERP reference used for development | `273a07b0d07cfd2f168c6cbc664336137bf72612` |
| Contracts (unchanged) | `assessment v1`, `order-performance v1`, `order-extension v1`, `portfolio-queue v1` rev 1.1 |

## 2. What to bring into your ERP source
1. **Intelligence files** (copy as-is): `integration/dotnet/**` into `EasyLift-Server`, `integration/react/**` into `EasyLift-Client` (or run `scripts/sync_to_clone.ps1` with your folder).
2. **Host lines** (small edits in ERP files — earlier phases' scripts `scripts/p0*_host_lines.ps1` plus the five P07 changes in `docs/P07/P07_Change_Manifest.md`):
   - quotation detail page — Insights button with the Rental Decision panel;
   - rental-order detail page — Insights button with Order Performance + Extension Check;
   - Quotations list — Insights button with the review queue (quotations);
   - Rental Orders list — Insights button with the review queue (rental orders);
   - `AppLayout.tsx` — "Review queue" menu entry only when the feature is on (kept as a compatibility fallback, P07-D1).
3. **Database (local disposable copy only):** the read-only reader role and grants in `integration/db/postgres/` (the `0x_*` role / grant scripts); test fixtures only in a test database.
4. **Configuration:** evaluator service token and reader connection through environment variables; feature switch `Intelligence:Enabled` (server) and `VITE_INTELLIGENCE_ENABLED` (client); identity switch `Intelligence:OrderExtension:OtherOrderIdentityApproved` stays **off**.

## 3. Verify on your machine
Follow `docs/P07/P07_Local_Run_and_Test.md`: builds, Python / .NET tests, API checks, then P07-VA-01 … 10 and the native ERP flows (quotation review and approval, conversion to a rental order, rental-order screens). Record exact ERP commit, results and any difference.

## 4. Open records to carry
- Technical gaps: `docs/P0x/Gap_Register.md` (P06: G-P06-01, 04, 05, 06; P07: G-P07-02, 04, 05, 06).
- Business questions: `docs/Customer_Validation_Queue/`.
- Deferred validation: `docs/Post_P06_Deferred_Validation/` (DV-P06-01 … 06, DV-P07-01 … 05).

## 5. Expected findings to report
Host-line conflicts with newer ERP pages, permission names or menu structure that changed, database column differences for the reader grants — record each as a compatibility finding; do not change ERP business behaviour to make a check pass.
