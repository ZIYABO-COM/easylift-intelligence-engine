# P02 Step 5 (EL-W02-05) — Permission and usable comparison

**Status:** implemented; evidence in `docs/P02/evidence/step5_*` and `docs/P02/evidence/step5_screens/`.

## 1. EL-T14 / EL-S07 — restricted values cannot change what a narrow caller sees (server)

`ScopeDifferentialTests` (needs the admin connection only to change one value and restore it):

| Restricted value changed | Narrow caller (no permission) | Broad caller (permission) |
|---|---|---|
| Supplier rate `SubRentalOrders.UnitRate` 1,500 → 9,999 | answer **byte-identical** (only the correlation ID normalised) | answer changes |
| Customer receivable `Invoices.GrandTotal` 10,000 → 12,000 | identical | changes |
| Sub-rental status Confirmed → Cancelled | identical (sub-rentals not read) | changes |

Order: broad → narrow → (change) → narrow → broad → (restore) → broad → narrow: nothing carries over between callers (no cache, no shared state). A quotation-only caller's answer contains no rate, cost, exposure, supplier / investor identity, plate, sub-rental, unsupported unit code or restricted link.

How the scope is enforced (from Steps 3–4): restricted sources are **not read** (sub-rentals, rates, receivables) or **removed before the evaluator input** (investor units); text and links follow `Sales.RentalOrders.View` / `Operations.Equipment.View`.

## 2. EL-T22 — native quotation view compares the options (React)

- **Options table** (`rental-decision-comparison`): one row per plan in the server's order — owned fleet, investor-owned, supplier sub-rental, combined — with result badge, **weakest period** (units covered of required, verified count, UAE dates, evidence reference), **known cost so far** (only when costs are shown) and the **main open point**. Caption: "Options are listed, not ranked."
- Each option opens (keyboard: `details` / `summary`) to its coverage rows by period and its reasons; evidence references open allowed EasyLift screens only (approved routes, as P01).
- Header shows revision, rental period (UAE days) and check time; costs and exposure blocks as in Step 4.

## 3. EL-T23 — loading, errors, conflicts, narrow screens, keyboard, races (React)

| Case | Behaviour |
|---|---|
| Loading | `aria-busy` on the panel; polite live status "Checking the rental options for this revision…"; inputs and button disabled |
| Errors | `role="alert"`; problem text per status; correlation reference shown; quotation page stays usable |
| Revision conflict (409) | message + **Reload quotation** button |
| Superseded request | request counter + abort: an answer for older dates, an older revision or an earlier click is ignored |
| Narrow viewport | tables scroll sideways inside a focusable region (`role="region"`, `tabIndex=0`); inputs wrap |
| Keyboard | native date inputs, buttons, `details/summary`; links are normal anchors |

## 3b. What the screen keeps apart (Step 4 review §5)

| Kind of information | Where |
|---|---|
| Operational feasibility | "Operational result" column + option details (verified / conditional / infeasible / insufficient evidence) |
| Conditional or unverified supply | "Conditional" units per period; supplier / draft never shown as verified |
| Known financial amounts | "Known amount so far" — derived from recorded rates; labelled not a contractual total, confirmed payable or profit |
| Missing financial components | "What is missing" under the amounts (transport, owned cost, …) |
| Customer exposure facts | "Customer exposure (facts only)" — no credit advice |
| Decisions needing business confirmation | "To confirm before deciding" — one list across options (supplier commitment, fit, driver, site, return, commercial basis, requirement, dates) |

## 3c. Response to the Step 4 review

| Item | Change |
|---|---|
| §4 Supplier payable interpretation | New customer question **P02-D7** (Finance, Procurement). Evidence text now says "Derived supplier amount … not a confirmed payable, contractual total or profitability"; the UI heading is "Known amounts so far (not a ranking)" with the same caveat. Ranking stays withheld. |
| §5 UI distinctions | Section 3b above. |
| SQL Server finance / cost grants | Still not prepared or verified (G-P02-10). |

## 4. Evidence

- `step5_dotnet_tests.txt`, `step5_python_tests.txt`.
- `step5_screens/`: UI captures (broad user with both approval switches on in the local test API only; narrow viewer; narrow viewport; loading; 409; network panel showing one request and its response). See the list in the GitHub update.

## 5. Limitations

- UI behaviour is verified by manual captures (no automated browser test suite in the ERP client).
- The approval switches are turned on **only** in the local test API for the broad-user captures; their default stays off.
