# P02 Step 2 (EL-W02-02) — Supply source reads, de-duplication and reader grants

**Status:** implemented; validation evidence in `docs/P02/evidence/` (filled from the local run, see the GitHub update).
**Scope:** read and separate supply sources. No costs (EL-W02-04), no coverage / plan building (EL-W02-03), no UI (EL-W02-05).

## 1. Reader access (G-P02-01)

| Script | What | Run on |
|---|---|---|
| `integration/db/postgres/06_reader_grants_p02_step2.sql` | Column-level `SELECT` on `SubRentalOrders` (16 columns) and `EquipmentOwnershipShares` (5 columns). No `UnitRate`, `TaxPercent`, `GrandTotal`, `RateBasis`, `CustomerId`, `Notes`, `TermsAndConditions`, `EquipmentDescription`, `PartyName` | `easylift_intel_test` only (guarded) |
| `integration/db/postgres/07_readonly_proof_p02_step2.sql` | As the reader: allowed reads work; 10 forbidden reads/writes fail (savepoints); `transaction_read_only = on` | same |
| `integration/db/postgres/05_effective_privileges.sql` §4b | Column-level privileges actually held | same |
| `integration/db/sqlserver/05_reader_grants_p02_step2.sql` | Same grants for SQL Server — **prepared only, not run** (G-P02-10) | — |

Authorization: controlled test-environment access, Step 1 review. No ERP role, permission or shared database changed.

## 2. New reads (.NET, read-only context)

`IIntelligenceSupplyReadStore` (new interface; the accepted P01 `IIntelligenceReadStore` is unchanged). The same
scoped `IntelligenceReadStore` instance implements both, so P02 reads run in the P01 snapshot transaction.

| Method | Reads | Notes |
|---|---|---|
| `GetFleetUnitsInCategoriesAsync` | `Equipment` of every source type in the categories (active, not deleted) | Adds `PlateNumber`, `SourceSupplierId` to the snapshot (optional `init` properties; P01 constructor unchanged) |
| `GetSubRentalsForQuotationAsync` | `SubRentalOrders` linked to the quotation, or to a rental order whose `QuotationId` is the quotation | Each record once; sales-order links not followed |
| `GetOwnershipSharesAsync` | `EquipmentOwnershipShares` party type + percentage | Party **name not mapped** |

The EF model maps only granted columns (test `EF_model_maps_only_the_granted_columns`). `Equipment.SourceReferenceName`,
`PayableMonthlyRate` and `MonthlyRentalRate` are not mapped either (see G-P02-09).

## 3. Source separation and de-duplication — `SupplySourceProjector` (pure)

| Source | Rule (fallback until CVQ answer) | CVQ |
|---|---|---|
| `Own` | Owned unit | — |
| `Investor` | Same availability as owned, separate plan type later, identity hidden | P02-A2 |
| `Sponsor`, `COSponsor`, `Muroor` | Visible as unsupported class, never counted | P02-A1, A5 |
| `Supplier` equipment record | **Evidence only**, never capacity; linked to capacity when supplier + plate match | P02-A4 |
| Sub-rental order (linked) | The only supplier capacity. Cancelled / Closed / Returned / actually returned → no capacity. Draft only → candidate; Confirmed or later → commitment (still conditional) | P02-A3 |
| Unlinked sub-rental | Ignored | P02-A6 |

**EL-T08 — never double-count:**
1. by record ID (a record reached through two paths counts once);
2. same supplier + category + overlapping or touching period = the same supply, unless different plate numbers prove
   different vehicles; units = max(distinct plates, largest single whole quantity) — can under-count, never over-count;
3. a supplier equipment record adds no unit;
4. non-whole or non-positive quantity → `QuantityUnresolved`, only plate-proven vehicles count.

Fixture result (QT-0006, category 80T): owned CR-11, CR-12 · investor CR-13 · unsupported CR-14 ·
supplier capacity **1 unit** from SR-0001 (Confirmed, quote link) + SR-0002 (Draft, order RO-0012 link) + TST-SUP-11 evidence ·
SR-0003 excluded (Cancelled).

## 4. Tests

| File | Tests | Needs DB |
|---|---|---|
| `SupplySourceProjectorTests.cs` | 16 (incl. 3 theory cases): separation, EL-T08 (3 cases), touching periods, plates, suppliers/periods, statuses, candidate vs commitment, fractional quantity, investor shares without names, determinism | No |
| `SupplyReadStoreTests.cs` | 8: shared instance, fleet reads, linked sub-rentals once each, none for a P01 quote, shares, EL-T08 on fixtures, reader denied money / names, EF model column scope | Yes (reader) |

## 5. Limitations / not in this step

- Projector output is not yet used in the preview or sent to the evaluator (EL-W02-03).
- Field scope per caller (EL-T14) is applied when the projection is built (EL-W02-03/05); Step 2 only guarantees
  restricted columns are never read.
- G-P02-09: the P01 table-level grant on `Equipment` / `RentalOrders` still lets the reader login read name and rate
  columns at database level; narrowing it changes an accepted P01 setup and needs approval.
- SQL Server: script prepared only.
