# P02 Step 3 (EL-W02-03) — Time and coverage: mixed plan

**Status:** implemented; evidence in `docs/P02/evidence/step3_*` (from the local run, see the GitHub update).
**Scope:** coverage over time with owned, investor-owned and supplier supply. No costs (EL-W02-04), no new UI layout (EL-W02-05).

## 1. What changed

| Area | Change |
|---|---|
| Preview service | Also reads (same snapshot): all fleet units of the requested categories and the sub-rentals linked to the quotation or its orders; runs `SupplySourceProjector` (Step 2). Ownership shares are not read (not needed for coverage). |
| Projection builder | Plan `plan-owned` is **unchanged** (tested byte-for-byte against the P01 builder). A second plan `plan-mixed` (type `mixed`) = owned claims + investor-owned claims + supplier claims, sent **only** when investor or supplier supply exists inside the period for a requirement. |
| Investor-owned claims | Same rules as owned (bookings, mobilizations, status, return readiness); same-category units fit `pending`; selected investor unit fit `passed`. Label: "Investor-owned unit X (owner not shown)". |
| Supplier claims | One claim per requirement of the same category, all with the **same supply key** per de-duplicated capacity (EL-T08). Capacity = de-duplicated units. Gates: `equipment_fit` pending; `supplier_commitment` **pending** for a confirmed sub-rental (conditional, P02-A3) or **unknown** for draft only (never counted). Window: start day → end day **not included** (shorter reading, P02-A6), cut to the period. No supplier name, plate, sub-rental number or link. |
| Unsupported classes | Sponsor / C/O Sponsor / Muroor units of the requested categories → .NET limitation `unsupported_supply_class` with evidence; never a claim. |
| `supplier` projection | `complete` when read (critical for the mixed plan, evaluator R1-B); `not_applicable` without supply facts. |
| Reason / action texts | Neutral wording ("A unit is committed elsewhere", "Not enough eligible units", "Review the supported plan"). |
| React | Plan title by type (`OWNED FLEET`, `OWNED + INVESTOR + SUPPLIER`). Layout unchanged (EL-W02-05). |
| Evaluator / validator | **No code change**: mixed plans, capacity > 1 and the R4-B physical-unit max-flow already work per supply key. |

## 2. Independent oracles (hand calculation)

**EL-S01 / EL-T07** (`evaluator/tests/test_p02_mixed.py`): need 2 units, 1 Dec – 30 Jan; u1 verified; u2 busy until 8 Dec; supplier from 1 Dec, pending.

| Plan | 1–8 Dec | 8 Dec – 30 Jan | State |
|---|---|---|---|
| Owned | 1 verified / 0 conditional | 2 / 0 | **infeasible** |
| Mixed | 1 verified / 1 conditional | 2 / 0 | **conditional**, next action `confirm_supplier` |

**Fixture QT-0006** (`MixedPlanPreviewTests`), 1–19 Jan 2027: owned plan infeasible (1 of 2 units until 14 Jan); mixed plan conditional, every row 1 verified + 1 conditional; one supplier capacity from 2 records + 1 vehicle record; CR-14 unsupported; cancelled SR-0003 not used.

## 3. Tests

| File | Cases | Covers |
|---|---|---|
| `evaluator/tests/test_p02_mixed.py` | 12 | EL-T07 (S01), EL-T08 (shared supply key, capacity 2), EL-T09 (draft unknown, half-open boundary, one-day gap, investor pending), EL-T12 (supplier unavailable / stale, complete), order independence |
| `MixedPlanBuilderTests.cs` | 14 | owned plan unchanged, claims and gates, draft = unknown, end day not counted, cut / open end, outside period, other category, EL-T08 key sharing, selected investor, investor booking, unsupported limitation, field scope, non-whole quantity |
| `MixedPlanPreviewTests.cs` | 4 | EL-T07 on fixtures, EL-T08 on fixtures, unsupported limitation, no identity in the answer |

## 4. Limitations

- Driver and site gates stay `not_applicable` for all supply (G-P02-03 open: no driver/certificate reads yet). Supplier `DriverIncluded` is read but not yet used.
- Maintenance and return readiness are `not_applicable` for supplier units (no data; the supplier gate keeps them conditional).
- Separate `investor_owned` and `supplier_sub_rental` plans are not generated; one `mixed` plan shows the combined option.
- Field scope is the fixed fallback for every caller (identities hidden for everyone); per-role differences are EL-W02-05 (EL-T14).
