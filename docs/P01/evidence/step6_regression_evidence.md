# P01 Step 6 - Final regression, unchanged ERP state and Step 5 review corrections

- **Date:** 2026-12-03 (IST)
- **Environment:** local laptop; private clone (ERP reference `273a07b0d07cfd2f168c6cbc664336137bf72612`); API `http://localhost:5160` with `EASYLIFT_DIAGNOSTICS=true` (no seeder, migrations, bootstrap or HR job) on the **disposable PostgreSQL database `easylift_intel_test`** only; reader `easylift_intel_reader`; Python evaluator on `127.0.0.1:8090`; React client `http://localhost:5173`.
- **Target environment of this evidence:** PostgreSQL. SQL Server is prepared (R2-C) but **not validated and not claimed**.

## 1. Step 5 review corrections

### A. Scenario-result consistency and date labels (`RentalDecisionPanel.tsx`)
- Editing either date **clears the previous result immediately** (and any error or request in progress). A result is only ever shown for the dates that produced it.
- The answer is also rejected when its `serviceWindow` does not match the dates that were submitted (or is present when no dates were submitted).
- Labels: **"First rental day"** and **"Last rental day (included)"**, with the note "Both days are included; the unit is free again the day after the last rental day." The UI sends `endDateExclusive` = last rental day + 1 (contract unchanged).
- Result line: "rental period 10 Jan 2027 – 19 Jan 2027 (UAE days; unit free again 20 Jan 2027)". Coverage periods are shown as UAE days ("10 Jan 2027 – 14 Jan 2027").
- Validation message: "The last rental day cannot be before the first rental day." (a one-day rental, first = last, is allowed).
- TypeScript strict build: OK (§4).

| Verification step (review item A) | Result | Screenshot |
|---|---|---|
| Valid assessment 10–19 Jan 2027 | Conditional; periods 10–14 and 15–19 Jan 2027 | `T2b_conditional.png` |
| Change the last day to 16 Jan without clicking Check | previous result cleared at once | `T8a_date_changed_result_cleared.png` |
| Re-run | result for 10–16 Jan 2027 (free again 17 Jan); evidence "Scenario dates 10 Jan 2027 to 16 Jan 2027" | `T8b_rerun_matches_new_dates.png` |

### B. Screenshot reconciliation
All 13 screenshots in `docs/P01/evidence/step5_screens/` were **retaken on 2026-12-03 between 17:31 and 18:25 with the final UI code** (after correction A) and each was checked against its name. The earlier set (including the wrong `T2b_conditional.png`) was replaced.

| File | Scenario shown |
|---|---|
| `T1_feature_off.png` | UI build switch off: admin, TST-QT-0001, normal page, no panel |
| `T2_panel_visible.png` | Panel with scope statement and the new date labels |
| `T2a_no_dates.png` | Missing dates → Insufficient Evidence, "no rental period entered", Valid Until not used |
| `T2b_conditional.png` | Conditional assessment with period-based coverage (10–14, 15–19 Jan 2027; required 2 / verified 1 / conditional 1) |
| `T2c_one_date.png` | Invalid dates: only the first day → "Enter both dates, or leave both empty." |
| `T2d_return_before_start.png` | Invalid dates: last day before first day → "The last rental day cannot be before the first rental day." |
| `T3_evaluator_down.png` | Evaluator unavailable → "temporarily unavailable", Reference, no result |
| `T4_server_feature_off.png` | Server `Intelligence:Enabled=false` → "not available for this quotation", no result |
| `T5_no_quotation_view_blocked.png` | Restricted: intelligence permission only (no `Sales.Quotations.View`) → quotation page blocked by the ERP |
| `T6_quote_view_only_no_links.png` | Restricted: `Sales.Quotations.View` only → only the quotation link; unit evidence plain text; order number hidden ("a draft rental order", "another rental order") |
| `T7_no_intelligence_permission_hidden.png` | Restricted: quotation view without the intelligence permission → normal page, no panel |
| `T8a_date_changed_result_cleared.png` | Review item A: result cleared after a date change |
| `T8b_rerun_matches_new_dates.png` | Review item A: re-run matches the new dates |

Test-role changes for T5–T7 were made on the disposable database only and **restored** (`TST Quote Viewer`: 1 permission, `Intelligence.QuotationPreview.View`).

## 2. EL-T02 and EL-T17 — regression script (`scripts/p01_step6_regression.ps1`)
The script signs in once (before the measured period), takes a **read-only snapshot as `easylift_intel_reader`** (`integration/db/postgres/04_state_snapshot.sql`: row count + MD5 of every row, ordered by Id, for `Quotations`, `QuotationLines`, `Equipment`, `RentalOrders`, `RentalOrderLines` (equipment allocation lives on the order lines), `Mobilizations`; plus the **database-wide write counters** inserted / updated + deleted rows over all tables), sends the requests, waits for the statistics, and takes the snapshot again.

| Mode | Requests | Checks | Result | Report |
|---|---|---|---|---|
| `on` | 20 repeated + 10 concurrent previews of TST-QT-0001; no dates; stale revision; TST-QT-0005; invalid body; unknown quotation; invalid dates | ERP quotation API 200 before/after; all previews 200; **1 identical decision** across all 30 (assessed / conditional); no dates → insufficient evidence; 409; 400; 404; 400; EL-T17 ×7 | **20/20** | `step6_regression_on.md` |
| `evaluator-down` | 20 repeated + 10 concurrent | ERP API 200 before/after; every preview **503**; EL-T17 ×7 | **11/11** | `step6_regression_evaluator-down.md` |
| `feature-off` (server `Intelligence:Enabled=false`) | 20 repeated + 10 concurrent | ERP API 200 before/after; every preview **404**; EL-T17 ×7 | **11/11** | `step6_regression_feature-off.md` |

**Conclusion (EL-T17):** across repeated, concurrent, invalid and failed preview requests, the protected quotation, equipment, rental-order, allocation and mobilization records are byte-for-byte unchanged, and the database-wide write counters did not move: **no row was inserted, updated or deleted anywhere** in the database. Assessments are transient and read-only (nothing is stored; the scenario dates are never saved).

**EL-T02 (feature behaviour):** UI switch off → no panel (T1); server switch off → 404 / "not available" (T4, `feature-off`); evaluator failure → 503 / "temporarily unavailable" (T3, `evaluator-down`); normal quotation page and the ERP quotation API keep working in every mode (R0/R9, T1, T7).

## 3. Security and source boundaries (reconfirmed)

| Boundary | Evidence |
|---|---|
| Restricted reader identity (R2-D, PostgreSQL target) | `step6_r2d_effective_privileges.txt` (`05_effective_privileges.sql` as the reader): not superuser, no create-role/create-db/replication/RLS bypass, no memberships, `default_transaction_read_only = on`, SELECT on **exactly the 6 tables**, **no** write privilege on any table, no CREATE in `public`. Connect to other databases remains possible through PostgreSQL's default PUBLIC CONNECT, with no readable tables there (R2-A); revoking it is an environment-owner action. |
| Database refuses writes from the reader | step 2 (`step2_db_readonly_evidence.md`) and `ReadStoreTests.Database_refuses_a_raw_write_from_the_reader_login` |
| Authorization | endpoint permission `Intelligence.QuotationPreview.View` + `Sales.Quotations.View` before any read; non-disclosing 404; record scope (R3-A); UI T5–T7 |
| Evidence links | built only by .NET from approved routes with the matching permission; evaluator links/text rejected (EL-T15); UI renders only approved routes (T6) |
| Fail-closed | evaluator down / wrong token / invalid answer → 503 with no result; feature off → 404; invalid input → 400; stale revision → 409 (`step6_regression_*`, `AnswerValidationTests`, `PreviewServiceTests`) |
| Private evaluator | listens on 127.0.0.1 only; service token required; no database driver or ERP credentials (evaluator independence tests) |
| Consistent source facts | one read-only REPEATABLE READ snapshot per preview; concurrent-change tests (R2-F) |

## 4. Final test logs (final code)

| Suite | Result | Log |
|---|---|---|
| Python evaluator | **67/67** | `step6_final_pytest_output.txt` |
| .NET intelligence tests | **83/83** | `step6_final_dotnet_tests_output.txt` |
| Client `npm run build` (`tsc && vite build`), after correction A | **OK**, 265 modules, no TypeScript errors | `step6_final_client_build_output.txt` |

The .NET and Python logs were taken after the last back-end change (R4-A/R4-B); the only later code change is the React panel (correction A), covered by the client build and the retaken browser screenshots.

## 5. Provider readiness and outstanding gaps

| Item | Disposition |
|---|---|
| **R2-C** SQL Server | Scripts **prepared for the authorized environment owner, not executed**: `integration/db/sqlserver/01_reader_user.sql` (reader, SELECT on 6 tables, explicit DENY of writes/DDL), `02_readonly_proof.sql` (denied-write proof, always rolled back), `03_effective_permissions.sql`, `04_snapshot_isolation.sql` (`ALLOW_SNAPSHOT_ISOLATION ON` commented, owner only), `README.md` (date mapping, connection string, next steps). **SQL Server compatibility is not claimed.** |
| **R2-D** effective privileges | Done for the P01 target (local PostgreSQL) — §3. Per deployment environment: the owner runs `05_effective_privileges.sql` (PostgreSQL) or `03_effective_permissions.sql` (SQL Server) and attaches the output. |
| **G3-2** rate limiting | Dispositioned: deferred for P01 with a justified recommendation (`docs/P01/G3-2_rate_limit_recommendation.md`); no host change made. |

## 6. ERP findings (reported for the core ERP owner, not changed)
1. `Quotations.GetAll`, `GetById`, `DownloadPdf` are mapped to `"*"` (any signed-in user can read any quotation through the API).
2. The quotation detail page shows action buttons such as **Revise** to a user with only `Sales.Quotations.View` (seen in `T7_no_intelligence_permission_hidden.png`); enforcement is left to the server.
3. Client dependencies: `npm audit` 11 vulnerabilities (3 moderate, 8 high); 1.59 MB JS chunk warning.
4. PostgreSQL default PUBLIC CONNECT on the other local databases (R2-A).
