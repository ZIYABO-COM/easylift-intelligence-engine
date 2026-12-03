# P01 — Gap and follow-up register

Open items from the independent reviews, with the planned resolution. Every item must be **resolved** or **explicitly dispositioned** before the P01 completion submission.

**Status key:** Open · In progress · Done (evidence linked) · Dispositioned (decision recorded)

## From the Step 1 review (evaluator)

| ID | Item | Planned resolution | Step | Status |
|---|---|---|---|---|
| R1-A | Shared equipment allocation must not depend on requirement or claim order | Min-cost max-flow allocation per segment on key-sorted inputs; tests over every input order | 4 | **Done**: `docs/P01/evidence/step4_validation_evidence.md` §1 (7 failed before, 62 passed after) |
| R1-B | Critical stale or unavailable evidence must never produce a verified result | Stale/missing/unavailable `requirements`, `fleet`, `driver_site` (and `supplier` for supplier plans) keep the plan `insufficient_evidence` with `data_stale`/`source_unavailable` | 4 | **Done**: `docs/P01/evidence/step4_validation_evidence.md` §1 |
| R1-C | A verified blockage must not be shown as an unconfirmed condition (v1 maps a `blocked` gate to an `*_unconfirmed` reason code) | P01 mitigation in place: .NET never sends `blocked` gates; verified conflicts are blocked windows reported as `equipment_conflict`. Proposal for a later contract version: dedicated `*_blocked` codes, through the phase decision process. No v1 contract change. | 4 (recorded) | **Dispositioned for P01; proposal recorded**: `docs/P01/evidence/step4_validation_evidence.md` §5 |

## From the Step 2 review (database access)

| ID | Item | Planned resolution | Step | Status |
|---|---|---|---|---|
| R2-A | PUBLIC keeps the default CONNECT right on other databases | Verified on a throwaway database: the reader can connect but cannot read ungranted tables; `REVOKE CONNECT ... FROM PUBLIC` blocks the connection. Shared/production setup is the environment owner's decision; no existing database was changed. | 3f | **Done (documented)**: `docs/P01/evidence/step3_r2_privilege_followup.md`; production setting with the environment owner | 
| R2-B | `EquipmentCategories` granted but not used | Grant revoked; script updated; effective grants = 6 tables; all 51 tests still pass | 3f | **Done**: `docs/P01/evidence/step3_r2_privilege_followup.md` |
| R2-C | SQL Server not validated | Prepare SQL Server scripts for the environment owner: restricted reader user, explicit SELECT grants, denied write and DDL proof, effective-permission check, date/time mapping cases, safe execution instructions. No access to the lead's database or credentials is needed. | 4–6 | Open |
| R2-D | Different connection strings do not prove different rights | Add an effective-privilege check script (and record its result) for every target environment; the database grants remain the primary boundary. | 4–6 | Open |
| R2-E | User permission and record scope before restricted data is read or returned; no `"*"` | New permission `Intelligence.QuotationPreview.View` (never `"*"`); quotation scope (`Sales.Quotations.View`) checked before any read; rental-order and equipment detail and links only with their own view permissions. HTTP tests F, G, H. | 3 | **Done**: `docs/P01/evidence/step3_preview_endpoint_evidence.md` §2 |
| R2-F | One evaluation must use a consistent set of source facts | All reads of one preview in one read-only REPEATABLE READ (SQL Server: SNAPSHOT) transaction; concurrent-change tests at store and preview level | 4 | **Done (PostgreSQL)**: `step4_validation_evidence.md` §3, `step4_review_followup_evidence.md` §2; SQL Server under R2-C |

## From Step 3 (own findings)

| ID | Item | Planned resolution | Step | Status |
|---|---|---|---|---|
| G3-1 | Full semantic validation of the evaluator answer (EL-T04) and evidence links (EL-T15) | `EvaluationResultValidator` + 17 tampering tests | 4 | **Done**: `docs/P01/evidence/step4_validation_evidence.md` §2 |
| G3-2 | No rate limit (429) on the preview endpoint | Propose a per-user limit; needs a small host change (Program.cs) | 6 | Open |
| G3-3 | HTTP response formats (401/403 bodies, feature-off) | Disposition: 401/403 bodies stay in the existing EasyLift formats (no host change); the React panel handles every failure by HTTP status (401, 403, 404 feature off / no access, 409, 429, 5xx) and shows no partial result; feature-off and evaluator-down tested in the browser | 5 | **Done (dispositioned)**: `docs/P01/evidence/step5_ui_evidence.md` §1, §3 (T3, T4) |
| G3-4 | UI must state the P01 equipment-only scope | Panel shows "Equipment coverage only — driver, site and commercial readiness are not assessed in P01" | 5 | **Done**: `docs/P01/evidence/step5_ui_evidence.md` §1, `step5_screens/T2_panel_visible.png` |
| R3-A | Step 3 review: quotation record scope must match EasyLift | Verified at `273a07b`: no record-level quotation scope (global, non-deleted). Preview applies the same record rule and additionally requires `Sales.Quotations.View`; positive and negative tests. Re-check if EasyLift adds record scope. | 4 | **Done**: `docs/P01/evidence/step4_review_followup_evidence.md` §1 |
| R3-B | Step 3 review: plain application service instead of the planned MediatR query | Variation recorded with rationale and impact (no contract, boundary or test-requirement change); naming and file-location differences included | 4 | **APPROVED / CLOSED — Product Lead decision (Step 4 review, 2026-12-03)**: applies to the Intelligence preview only; `docs/P01/evidence/step4_review_followup_evidence.md` §3 |
| R4-A | Step 4 review A: a partial (truncated, >100 candidates) fleet projection must not produce a definitive conclusion when omitted units could change it | Builder flags the cut list (`fleet` = `partial`, evidence `e-fleet-partial`); evaluator turns a would-be `infeasible` into `insufficient_evidence` with `incomplete_coverage`; .NET validator rejects `infeasible` with a partial list; bounded processing (100) and contract unchanged | 5 | **Done**: `docs/P01/evidence/step5_review_r4_evidence.md` §1 |
| R4-B | Step 4 review B: the .NET validator must reject claimed coverage that the eligible physical units cannot achieve, even when aggregate capacity looks sufficient | Per time segment max-flow over the real claimed units (capacity, eligibility, free and blocked windows, gates; verified vs conditional); shared-unit, conditional-as-verified and blocked-unit negative cases + controls; no contract change | 5 | **Done**: `docs/P01/evidence/step5_review_r4_evidence.md` §2 |