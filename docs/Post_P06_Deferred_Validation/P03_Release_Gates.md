# P03 release gates — remaining requirements (quotation capability, EL-C01)

Original requirements: P03 phase post §9, §13, §17 and Release and Rollback Gates (Delivery Pack `07_Validation_and_Evidence/03_Release_and_Rollback_Gates.md`). This page only lists what is still open; it does not change those requirements. Item IDs refer to the [register](Deferred_Validation_Register.md).

| Gate | Already accepted / validated | Still required | Register items | Status |
|---|---|---|---|---|
| **EL-K02** Engineering validation | Local engineering accepted (Step 2 review): EL-T17, T18, T19, T20, T24, T25; cumulative index EL-T01 – T27 (`docs/P03/P03_Step2_K02_Engineering_Validation.md` §3) | D-03 values → configure / implement → rerun EL-T19, T20, T25 + full regression; D-04 decision → rerun EL-T18 | DV-01, DV-02 | PENDING — BLOCKED ON D-03 / D-04 |
| **EL-K03** Staging / environment readiness | Preparation only: runbooks, compatibility review, measurement tool (`docs/P03/P03_K03_*.md`) | Latest ERP source reconciliation; provider + grants; EL-T21 against signed budgets; EL-T26 drill; compatibility checks; reviewer decisions | DV-03 – DV-07, DV-10, DV-11 | DEFERRED (local integration first, then authorized environment) |
| **EL-K04** Approved real case | — (synthetic fixtures cannot close it) | Pinned real quotation revision and inputs; independent reproduction (EL-T27); business reviewer's supported next action; product-owner acceptance | DV-08 | BLOCKED — EXTERNAL DEPENDENCY |
| **EL-K05** Controlled enablement | — | Product and environment approval; approved user scope and exclusions; verification of enabled / excluded users; first operational review; recovery evidence | DV-09, DV-12 | NOT AUTHORIZED |

Order is unchanged: K02 → K03 → K04 → K05. Full controlled release requires EL-K05 approval and verification (P03 post §17).
