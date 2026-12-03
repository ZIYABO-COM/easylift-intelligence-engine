# P01 Step 5 - Rental Decision panel on the quotation detail page

- **Date:** 2026-12-03 (IST)
- **Environment:** local laptop; private clone (ERP reference `273a07b0d07cfd2f168c6cbc664336137bf72612`); API `http://localhost:5160` started with `EASYLIFT_DIAGNOSTICS=true` (no seeder, migrations, bootstrap or HR job) on the **disposable database `easylift_intel_test`** only; reader `easylift_intel_reader`; Python evaluator `127.0.0.1:8090`; React client `http://localhost:5173` (`npm run dev`).
- **Test data:** synthetic TST fixtures (TST-QT-0001, TST-QT-0005, units TST-CR-01..06). No real customer data.

## 1. What was built

| File | Kind | Purpose |
|---|---|---|
| `integration/react/src/features/intelligence/intelligenceTypes.ts` | new, intelligence-owned | v1 public contract types (`assessment_result`, `problem`, request) |
| `integration/react/src/features/intelligence/intelligenceApi.ts` | new, intelligence-owned | One POST to `/api/intelligence/v1/quotations/{id}/assessments:preview` through the existing EasyLift `apiClient` (same base URL and sign-in token) |
| `integration/react/src/features/intelligence/RentalDecisionPanel.tsx` | new, intelligence-owned | The panel: dates, check button, result, reasons, next step, evidence |
| `EasyLift-Client/src/pages/quotations/QuotationDetailPage.tsx` (private clone) | host edit, **+2 lines** | `import` + `<RentalDecisionPanel quotationId={quotation.id} revisionNumber={quotation.revisionNumber ?? 0} />` above the existing sub-rental panel |
| `scripts/sync_to_clone.ps1` | tooling | Also copies `integration/react` into `EasyLift-Client` |

**Behaviour**
- **Shown only when all three hold:** build switch `VITE_INTELLIGENCE_ENABLED=true` (off by default), `Intelligence.QuotationPreview.View`, `Sales.Quotations.View`. Otherwise the component renders nothing. The server checks everything again on every request (P00 rule 12).
- **Scope statement (G3-4):** "Equipment coverage only — driver, site and commercial readiness are not assessed in P01. Owned fleet only. Advisory preview: the dates are used for this check and nothing is saved."
- **Read-only:** one POST to the preview endpoint; no other API call; nothing is saved; normal quotation actions are untouched.
- **Exact revision:** the request sends `expectedRevision` = the revision on screen; the panel shows "Quotation revision N"; an answer for another quotation or revision is not shown; the result is cleared when the page shows another quotation or revision.
- **Dates:** Start date + Return date ("unit free again on this day") = `endDateExclusive`; both or none; return after start; without dates the server reports Insufficient Evidence and never uses Valid Until (EL-T06).
- **Outcomes:** Verified (feasible) / Conditional / Infeasible / Insufficient Evidence, each with its own badge.
- **Links:** only `/quotations/{guid}`, `/rental-orders/{guid}`, `/equipment/{guid}` are rendered as links (defence in depth; the server builds them only with the matching permission). Anything else is shown as text.
- **Failures (G3-3):** handled by HTTP status, independent of the body format: 0 network, 400 (v1 message), 401 session expired, 403 no permission, 404 not available (feature off or no quotation access), 409 quotation changed, 429 too many checks, 5xx service unavailable (with the v1 correlation ID as "Reference" when present). No partial result is ever shown.
- **Display de-duplication:** a limitation that repeats a plan reason word for word is shown once (under WHY).

## 2. Build

| Check | Result |
|---|---|
| `npm ci` (lock file, no `package.json`/lock change) | OK, 142 packages |
| `npm run build` (`tsc && vite build`) | **OK, no TypeScript errors**; 265 modules (P00 baseline 263: +2 intelligence modules; the types file is erased at build). Existing notes unchanged: 1.59 MB chunk warning; `npm audit` 11 vulnerabilities (3 moderate, 8 high) in existing ERP dependencies (P00 recorded 11: 4 moderate, 7 high; same packages, newer advisory data) |
| Private clone `git status` after build | only `M QuotationDetailPage.tsx` and `?? EasyLift-Client/src/features/` |

## 3. Browser tests (screenshots in `docs/P01/evidence/step5_screens/`)

| ID | Scenario | Expected | Result | Screenshot |
|---|---|---|---|---|
| T1 (EL-T02 off) | UI build switch off, admin, TST-QT-0001 | Normal page, no panel | Pass | `T1_feature_off.png` |
| T2 | UI switch on, admin | Panel with scope statement, dates, button | Pass | `T2_panel_visible.png` |
| T2a (EL-T06) | No dates | Insufficient Evidence; "no rental period entered"; evidence states Valid Until is not a rental period | Pass | `T2a_no_dates.png` |
| T2b (EL-T02 on) | 10 Jan - 20 Jan 2027 | Conditional; 2 periods (split 15 Jan by the draft hold on TST-CR-02), each Required 2 / Verified 1 / Conditional 1 / Not covered 0; WHY, NEXT STEP, 17 evidence items; quotation, unit and rental-order evidence shown as links (admin) | Pass | `T2b_conditional.png` |
| T2c | Only a start date | "Enter both dates, or leave both empty."; no request | Pass | `T2c_one_date.png` |
| T2d | Return before start | "The return date must be after the start date."; no request | Pass | `T2d_return_before_start.png` |
| T3 | Evaluator stopped | "The decision service is temporarily unavailable, so no result is shown" + Reference; no badge or table | Pass | `T3_evaluator_down.png` |
| T4 (G3-3) | Server `Intelligence:Enabled=false`, UI switch on | "Rental Decision is not available for this quotation."; no result | Pass | `T4_server_feature_off.png` |
| T5 | User `TST Quote Viewer` with only the intelligence permission (no `Sales.Quotations.View`) | Quotation page blocked by the ERP route guard; panel unreachable | Pass | `T5_no_quotation_view_blocked.png` |
| T6 | Same user + `Sales.Quotations.View` only | Panel shown; only the quotation evidence is a link; unit evidence plain text; order number and link hidden | Pass | `T6_quote_view_only_no_links.png` |
| T7 | Same user, quotation view but intelligence permission removed | Quotation page normal; no panel | Pass | `T7_no_intelligence_permission_hidden.png` |

**Test-role changes (disposable database only):** for T5-T7 the role `TST Quote Viewer` was temporarily changed (quotation view added, then the intelligence permission removed) and **restored** to its original state (1 permission: `Intelligence.QuotationPreview.View`). The test user's password was reset on the disposable database only.

## 4. Fix found during the tests

T6 showed evidence text "provisional hold by a draft **another** rental order" when the order number is hidden. `OwnedFleetProjectionBuilder.cs` now writes "provisional hold by draft rental order {number}" (with rental-order permission) and "provisional hold by a draft rental order" (without). Text only; no logic or contract change.

## 5. Regression

| Suite | Result | Evidence |
|---|---|---|
| .NET intelligence tests after the fix and the R4-A/R4-B changes | **83/83** | `step5_dotnet_tests_output.txt`, `step5_review_r4_evidence.md` |

## Limitations

1. The UI switch is a build-time variable (`VITE_INTELLIGENCE_ENABLED`); the server flag `Intelligence:Enabled` stays the authoritative lock.
2. The ERP client has no unit-test framework (no Vitest/Jest in `package.json`); UI behaviour is evidenced by the TypeScript build and the browser tests above. Adding a test framework would change the ERP's dependencies and is not proposed in P01.
3. 401 and 403 are handled by status code in the UI; their bodies remain the existing EasyLift formats (G3-3 disposition). Over HTTP they were evidenced in step 3.
