# P01 Step 3 - Preview endpoint evidence (EL-T05, EL-T06, EL-T13, EL-T02 partial)

- **Date:** 2026-12-03 (IST)
- **Environment:** local laptop. EasyLift API from the private clone (ERP reference `273a07b`) on `http://localhost:5160`, Development, `EASYLIFT_DIAGNOSTICS=true` (no seeder, migrations, role bootstrap or email job). PostgreSQL 18, disposable database `easylift_intel_test` with the TST fixtures. Python evaluator (step 1) on `http://127.0.0.1:8090` with a local service token.
- **Logins:** EasyLift uses its own connection; the intelligence code uses only the read-only `easylift_intel_reader` connection (`ConnectionStrings:IntelligenceReader`). Secrets were set as environment variables only.
- **Endpoint:** `POST /api/intelligence/v1/quotations/{quotationId}/assessments:preview`
- **Permission:** `Intelligence.QuotationPreview.View` (new tick-box "Intelligence > Rental Decision (quotation preview) > View" in Admin > Roles). Never `"*"`.
- **Feature flag:** `Intelligence:Enabled` (off by default).

## 1. Automated tests (51/51 passed)

Project `integration/dotnet/EasyLift.Intelligence.Tests`, run in the private clone. Full output: `step3_dotnet_tests_output.txt`.

| Group | Tests | Proves |
|---|---|---|
| Read store (step 2) | 11 | Read-only access, denied writes (EL-T16), start-up safety |
| Projection builder | 19 | P00 business rules: charge lines skipped; unresolved lines; ValidUntil never a period; UAE day boundaries; same-day handover; Draft = provisional block; open-ended and overdue commitments block; Returned releases only an Available unit; Allocated = conditional after release; maintenance = unknown; open mobilization blocks; supplier unit not owned; one supply key per unit; earlier-revision hint only (S5); order numbers and links hidden without permission (EL-P04); every evidence ID exists |
| Preview service (real DB + real evaluator) | 21 | 200 conditional plan for TST-QT-0001; 404 unknown and 404 out of scope with identical body (EL-T13); 409 stale revision and pinned historical revision (EL-T05); insufficient evidence without a selected unit and without dates (EL-T06); hint only for TST-QT-0004; 9 invalid requests -> 400 (EL-T03 request side); evaluator down and wrong service token -> 503; no order numbers without permission; 3 repeated + 3 concurrent previews leave the quotation unchanged |

## 2. HTTP checks through the real EasyLift API

| # | Caller | Case | Expected | Actual |
|---|---|---|---|---|
| A | none | Not signed in | 401 | 401 |
| B | admin | `expectedRevision` 1 for revision 0 | 409 `revision_conflict` | 409 `revision_conflict` |
| C | admin | Unknown quotation ID | 404 `not_found` | 404 `not_found` |
| D | admin | Unknown request field | 400 `invalid_request` | 400 `invalid_request` |
| E | admin | TST-QT-0001, 10-20 Jan 2027 | 200 `assessment_result` | 200 (full body: `step3_http_200_qt0001.json`) |
| F | test role: Quotations View only | Feature permission missing | 403 | 403, `requiredPermission: Intelligence.QuotationPreview.View` |
| G | test role: + Rental Decision | Permitted | 200, no rental order numbers or links | 200; order numbers hidden: True; only quotation links: True |
| H | test role: Rental Decision only | No quotation access | 404, same as unknown | 404 `not_found`, same message |
| I | admin | Evaluator stopped | Preview 503; normal quotation still 200 | 503 `temporarily_unavailable`; `GET /api/quotations/{id}` 200 |
| J | admin | Feature OFF, reader login and token removed | EasyLift starts; preview 404; normal quotation 200 | Started normally; preview 404; `GET /api/quotations/{id}` 200 |

Test role `TST Quote Viewer` and user `tst.viewer@easylift.local` were created in the test database only, through EasyLift's normal role and user endpoints.

## 3. Business result for TST-QT-0001 (10-20 Jan 2027)

Plan `owned`: **conditional**. TST-CR-01 (selected, Available) is verified for the whole period. The second unit is conditional: TST-CR-03 (Allocated, December order ends before the period: "after release", fit to confirm), then TST-CR-02 after its draft order (provisional hold until 15 Jan). TST-CR-04 (open mobilization) and TST-CR-06 (open-ended rental) are blocked; TST-CR-05 (under maintenance) is unknown; TST-SUP-01 (supplier) is not a candidate. Next action: Operations to confirm fit and readiness.

## 4. Host integration points (private clone only, file level)

| File | Change |
|---|---|
| `EasyLift.API/Program.cs` | The step 2 block now calls `AddIntelligence(...)` (read access + evaluator client + preview service), still only when `Intelligence:Enabled` is true |
| `EasyLift.Application/Common/Permissions/PermissionCatalog.cs` | New module "Intelligence" with one view-only screen and the permission `Intelligence.QuotationPreview.View` (8 lines) |
| `EasyLift.Application/Common/Permissions/EndpointPermissionMap.cs` | `IntelligenceQuotations.Preview` -> `Intelligence.QuotationPreview.View` (1 line) |

No quotation, order, allocation, mobilization, invoice or payroll handler was changed. `appsettings.json` was not changed (configuration by environment variables).

## Design notes

- The preview is a plain application service registered only when the feature is on (not a MediatR handler), so no intelligence service exists when the flag is off and the host's start-up validation cannot fail on missing intelligence dependencies.
- Intelligence messages use their own JSON settings (contract field names, nulls kept, unknown fields rejected), independent of EasyLift's MVC settings.
- All user-facing text and links are written by .NET from fixed templates; the evaluator returns codes and evidence IDs only.

## Limitations

1. Full semantic validation of the evaluator answer (EL-T04: evidence membership, window containment, totals, unknown codes) and evidence-link checks (EL-T15) are step 4. Step 3 checks kind, schema version, correlation ID, assessment key and rule version.
2. Driver and site readiness are not assessed in P01 (gates `not_applicable`); the UI must say "equipment coverage only".
3. Candidate units for unidentified quantity are owned units of the same category, with fit pending Operations confirmation.
4. 403 uses EasyLift's existing forbidden body, not the contract `problem` shape (decided by the existing permission filter). 401 has no body. Feature-off 404 uses ASP.NET's default body.
5. No rate limit (429) on the endpoint yet.
6. PostgreSQL only; SQL Server not run.