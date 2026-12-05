# P02 Step 4b (EL-W02-04, part 2) — Cost components and known-cost comparison

**Status:** implemented; evidence in `docs/P02/evidence/step4b_*`. Part 1 (customer exposure): `P02_Step4a_Customer_Exposure.md`.

## 1. Cost components per plan (CVQ fallbacks P02-D1..D6)

| Component | State | Why |
|---|---|---|
| Transport / mobilisation (every plan) | **missing** | No structured source (D3) |
| Owned units (if the plan has any) | **missing** | No approved internal cost (D4) |
| Investor-owned unit | **assumed**, no amount | Owner payable is monthly; period conversion not approved (D6). The rate is not read |
| Supplier, committed slice, **daily** rate | **verified** = rate × units × UAE days of the slice in the period, tax **exclusive** (D2) | Recorded fact |
| Supplier, weekly / monthly / custom rate, or different rates on the records, or invalid currency | **assumed**, no amount | Conversion not approved / not one clear rate |
| Supplier candidate (draft) units | none | Never counted |

Currency: company setting (D1); none → AED (ERP default, said in the evidence). A supplier component's obligation is its slice supply key.

## 2. Evaluator economics (one change, P02 rule)

- No components at all → `unavailable` (P01 unchanged).
- A component whose obligation is a supply key counts **only if the plan uses that supply** in its coverage (an offered but unused supplier costs nothing). Other obligations always count.
- `knownCosts` = per plan, the sum of its counted **verified** amounts, only when they share one currency and tax basis; a plan with no verified amount is left out (**never a verified zero for missing data**; a recorded 0 is shown as 0).
- missing → `material_cost_missing`; assumed → `commercial_basis_unconfirmed`; different bases → `commercial_basis_unconfirmed`.
- `comparable` only with an approved economic policy AND nothing missing or assumed AND one basis. The policy version stays **null** (D5) → always `insufficient_evidence` → no "cheapest" claim.

## 3. Validator (EL-T04 / EL-T15 for economics)

Each returned known cost must be reproducible from what .NET sent: plan-level verified amounts + the verified amounts of some of the plan's supplies, in the stated currency / tax basis; evidence IDs must exist; a plan without any verified component may not appear; `comparable` without a policy is rejected.

## 4. Authorization before the read (CVQ P02-F4 fallback: withheld until validated)

`PreviewAccess.CanViewCosts` = switch `Intelligence:FieldScope:CostsApproved` (default **false**) AND `Finance.VendorBills.View`. Otherwise no rate is read, no component is sent, economics is `unavailable`, and no rate appears anywhere (tested).

## 5. Reader access

`14_reader_grants_costs_p02_step4.sql`: column-level `SELECT ("RateBasis", "UnitRate", "TaxPercent")` on `SubRentalOrders` (test DB only). Read by a **separate keyless model** (`SubRentalRateRow`), so the normal sub-rental read never selects money. Proof as the reader: `15_readonly_proof_costs_p02_step4.sql`. Note: line "a" of the Step 2 proof (`07_…`, `SELECT "UnitRate"`) now succeeds by design.

## 6. Oracles (hand calculation)

- **EL-S05 / EL-T10** (Python): A = verified 18,000 + transport missing; B = verified 20,000 → subtotals 18,000 and 20,000 shown, `insufficient_evidence`, `material_cost_missing` (transport); repeated with a policy (still withheld), conflicting tax basis, conflicting currency inside a plan, a true zero, verified-without-amount, assumed not added, unused supplier not counted.
- **Builder:** 1,500/day × 1 unit × 10 days (10–19 Jan) = **15,000.00**.
- **Fixtures (QT-0006):** SR-0001 1,500/day, slice 8–19 Jan in the period = 12 days → **18,000.00** (shown only if the mixed plan uses the supplier).

## 7. Tests

`evaluator/tests/test_p02_economics.py` (10), `CostTests.cs` (12 incl. theory cases), `MixedPlanPreviewTests.cs` (+3: EL-T10 on fixtures, no permission → unavailable / no rate, costs do not change coverage), `SupplyReadStoreTests.cs` (+1: rate read; guard test covers the view-mapped row).

## 8. Limitations

- With today's fallbacks every real plan has a missing component (transport, owned cost) → never comparable; only verified supplier subtotals are shown.
- The supplier amount assumes the supply is used for its whole slice in the period (a confirmed sub-rental is paid for its booked days).
- Owner payable, vendor bills, fuel, Salik / Darb, driver cost: not read (D3).
- SQL Server: cost / finance grants not prepared (G-P02-10).
