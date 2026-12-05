# P02 Step 3 (EL-W02-03) — Time and coverage: mixed plan

**Status:** implemented (revision 2 — includes the Step 2 review §3 correction); evidence in `docs/P02/evidence/step3_*`.
**Scope:** coverage over time with owned, investor-owned and supplier supply. No costs (EL-W02-04), no new UI layout (EL-W02-05).

## 1. What changed

| Area | Change |
|---|---|
| Preview service | Also reads (same snapshot): all fleet units of the requested categories and the sub-rentals linked to the quotation or its orders; runs `SupplySourceProjector` (Step 2). Ownership shares are not read (not needed for coverage). |
| Projection builder | Plan `plan-owned` is **unchanged** (tested byte-for-byte against the P01 builder). A second plan `plan-mixed` (type `mixed`) = owned claims + investor-owned claims + supplier claims, sent **only** when investor or supplier supply exists inside the period for a requirement. |
| Investor-owned claims | Same rules as owned (bookings, mobilizations, status, return readiness); same-category units fit `pending`; selected investor unit fit `passed`. Label: "Investor-owned unit X (owner not shown)". |
| Supplier capacity (review §3) | `SupplySourceProjector` now gives **time slices** per supplier and category: time is cut at every sub-rental start and end; in each slice only records active for the **whole** slice count; records active together are never added up (max of distinct plates / largest whole quantity). **Committed** units come only from Confirmed / Mobilized records; Draft and PartiallyReturned records can only add **candidate** units on top (total − committed). |
| Supplier claims | One claim per slice and tier, each with its own supply key (`supplier-1-p2c` committed, `supplier-1-p2d` candidate) and its own window, so capacity is offered only where its records cover the slice, and slices never overlap (no unit counted twice in a segment). Committed → `supplier_commitment` **pending** (conditional at best, P02-A3); candidate → **unknown** (never counted). Window: slice start day → end day **not included** (P02-A6), cut to the period. No supplier name/ID, plate, sub-rental number or link. |
| Driver / site gates (EL-D03 fallback) | A line with `WithDriver = true` → `driver` gate **pending** for every unit of that line; `WithCICPA = true` → `site` gate **pending** (evidence kind `missing`: not read). Lines that do not ask keep `not_applicable` (P01 unchanged). |
| Caller authorization before evaluator input | `PreviewAccess.CanUseSupplierSupply` (`Purchase.SubRentalOrders.View`) — without it sub-rentals are **not read**; `CanUseInvestorSupply` (`Purchase.Investors.View`) — without it investor units are removed before the input is built. Default deny. Existing ERP permission keys only. |
| Unsupported classes | Sponsor / C/O Sponsor / Muroor units of the requested categories → .NET limitation `unsupported_supply_class` with evidence; never a claim. |
| `supplier` projection | `complete` when read (critical for the mixed plan, evaluator R1-B); `not_applicable` without supply facts. |
| Reason / action texts | Neutral wording ("A unit is committed elsewhere", "Not enough eligible units", "Review the supported plan"). |
| React | Plan title by type (`OWNED FLEET`, `OWNED + INVESTOR + SUPPLIER`). Layout unchanged (EL-W02-05). |
| Evaluator | One change: a segment outside a claim's candidate window is **not offered** (not counted and not used to explain a shortfall) instead of "unavailable" with `incomplete_coverage`. A shortfall with no offered unit still gives `incomplete_coverage`. P01 is unaffected (owned claims always cover the whole window; golden example unchanged). |
| Validator | No change: capacity per supply key and the R4-B physical-unit max-flow already cover slices. |

## 1b. Reader-grant hardening (G-P02-09, approved in principle by the Step 2 review)

`integration/db/postgres/09_reader_grants_hardening_g_p02_09.sql` (test DB only, guarded): table-level `SELECT` on the six P01 tables replaced by column-level `SELECT` on exactly the columns the read model maps (P01 + P02, including `QuotationLines.WithDriver` / `WithCICPA`). Proof as the reader: `10_readonly_proof_g_p02_09.sql` (allowed mapped columns; 12 must-fail reads/writes: names, rates, totals, whole rows, writes). A test checks that every mapped column is granted, so the model and the grants cannot drift apart.

## 2. Independent oracles (hand calculation)

**EL-S01 / EL-T07** (`evaluator/tests/test_p02_mixed.py`): need 2 units, 1 Dec – 30 Jan; u1 verified; u2 busy until 8 Dec; supplier from 1 Dec, pending.

| Plan | 1–8 Dec | 8 Dec – 30 Jan | State |
|---|---|---|---|
| Owned | 1 verified / 0 conditional | 2 / 0 | **infeasible** |
| Mixed | 1 verified / 1 conditional | 2 / 0 | **conditional**, next action `confirm_supplier` |

**Review §3 example** (projector, builder and Python tests): confirmed 1 unit 1–10 Jan + draft 2 units 5–20 Jan → 1–5 Jan: 1 committed; 5–10 Jan: 1 committed + 1 candidate; 10–20 Jan: 2 candidates. Never 2 confirmed units; candidates never counted.

**Fixture QT-0006** (`MixedPlanPreviewTests`), 1–19 Jan 2027, line asks for a driver: owned plan infeasible (1 of 2 units until 14 Jan, conditional); mixed plan conditional, every row 2 conditional; one supplier slice 8–24 Jan, 1 committed unit from 2 records + 1 vehicle record; CR-14 unsupported; cancelled SR-0003 not used. A caller without sub-rental / investor permission gets the owned plan only, identical to the broad caller's owned plan.

## 3. Tests

| File | Covers |
|---|---|
| `evaluator/tests/test_p02_mixed.py` (17) | EL-T07 (S01), EL-T08, EL-T09 (draft unknown, half-open boundary, gap, investor pending), EL-T12 (unavailable / stale / complete), review §3 (draft never committed, slice-only offer, no double use per segment, partially returned unknown), not-offered reasons, order independence |
| `SupplySourceProjectorTests.cs` | Slices: lead's example, gaps, partially returned, mobilized, max-not-sum, plates, suppliers, back-to-back, excluded statuses, actual return, draft, fractional, open end, shares, determinism |
| `MixedPlanBuilderTests.cs` | Owned plan unchanged; claims, gates, slice claims (review §3); driver / site gates; draft unknown; windows; EL-T08 key sharing; investor; unsupported; field scope |
| `MixedPlanPreviewTests.cs` | EL-T07 / EL-T08 on fixtures, unsupported limitation, no identity, caller without supply permissions (owned plan only and identical), investor-only caller |
| `SupplyReadStoreTests.cs` | Fixture slice: 1 committed, 0 candidate |

## 4. Limitations

- Driver and site readiness are not read (G-P02-03): a requested driver / CICPA is always `pending`, never verified. Supplier `DriverIncluded` is not used to pass the driver gate.
- Maintenance and return readiness are `not_applicable` for supplier units (no data; the supplier gate keeps them conditional).
- Separate `investor_owned` and `supplier_sub_rental` plans are not generated; one `mixed` plan shows the combined option.
- Identities are hidden for every caller; supply sources follow the caller's existing ERP view permissions. Full EL-T14 differential proof (restricted-value-only fixture pairs, rate / exposure) and UI: EL-W02-05.
