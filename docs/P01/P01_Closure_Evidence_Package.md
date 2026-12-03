# P01 — Native Owned-Fleet Quotation Preview: Consolidated Evidence Package

**Project:** EasyLift Intelligence Center · **Developer:** Nabeela · **Status:** submitted for formal independent review (P01 Final Acceptance pending)
**Public repository:** https://github.com/ZIYABO-COM/easylift-intelligence-engine (`main`) · **ERP reference:** `273a07b0d07cfd2f168c6cbc664336137bf72612` (private clone)
The final public commit, the private clone commit and the Repomix checksum are given in the Step 6 update that accompanies this package.

## 1. What P01 delivers
An authorized reviewer opens an existing quotation in EasyLift, enters temporary first/last rental days and sees whether the **owned** fleet covers the requirement — **Verified, Conditional, Infeasible or Insufficient Evidence** — with reasons, a next step and source evidence. Nothing is saved; no ERP record changes. Equipment coverage only: driver, site and commercial readiness are not assessed in P01.

| Component | Location | Role |
|---|---|---|
| Python evaluator | public `evaluator/` | pure, deterministic coverage engine; no database driver or ERP credentials; private address + service token |
| Contract v1 | public `contracts/v1/` | `assessment-v1.schema.json` + examples; tested on both sides |
| .NET adapter | public `integration/dotnet/` → private clone | feature-gated endpoint, permission and record-scope checks, one read-only snapshot through a dedicated reader, projection builder (P00 rules), evaluator client, full answer validation, safe public result |
| React panel | public `integration/react/` → private clone | Rental Decision panel on the quotation detail page, feature + permission gated |
| Host integration (private clone only) | `Program.cs`, `PermissionCatalog.cs`, `EndpointPermissionMap.cs`, `QuotationDetailPage.tsx` | minimal, additive, feature-gated, reversible — listed in `docs/P01/Change_Manifest.md` |

## 2. Acceptance evidence by test ID

| ID | Requirement | Evidence |
|---|---|---|
| EL-T02 | Feature on/off, normal quotation behaviour, panel visibility, evaluator failure | `evidence/step6_regression_evidence.md` §2 (`on` 20/20, `evaluator-down` 11/11, `feature-off` 11/11); screenshots T1, T3, T4, T7 |
| EL-T03 | Contract on both sides | evaluator contract tests (`evaluator/tests/test_contract.py`); .NET strict JSON (`IntelligenceJson`) |
| EL-T04 | Full evaluator answer validation | `evidence/step4_validation_evidence.md` §2; `step5_review_r4_evidence.md` §2 (physical units) |
| EL-T05 | Stale revision → 409 | `PreviewServiceTests`; `step6_regression_on.md` R7 |
| EL-T06 | No dates → Insufficient Evidence; Valid Until never used | `PreviewServiceTests`; screenshot T2a; `step6_regression_on.md` R6 |
| EL-T13 | Authorization (401/403/404/200), record scope | `evidence/step3_preview_endpoint_evidence.md`; `step4_review_followup_evidence.md` §1; screenshots T5–T7 |
| EL-T15 | Evidence and link security | `step4_validation_evidence.md` §2; screenshot T6 |
| EL-T16 | Read-only database access | `evidence/step2_db_readonly_evidence.md`; `step6_r2d_effective_privileges.txt` |
| EL-T17 | Unchanged ERP state across repeated, concurrent, invalid and failed requests | `step6_regression_evidence.md` §2 (row checksums of 6 tables + database-wide write counters equal before/after in all 3 modes) |
| R2-F | One consistent source snapshot, concurrent changes | `step4_validation_evidence.md` §3; `step4_review_followup_evidence.md` §2 |
| Business correctness | Order-independent allocation, stale sources, partial fleet, physical units | `step4_validation_evidence.md` §1; `step5_review_r4_evidence.md` |
| Native UX | Panel behaviour, scenario consistency, final screenshots | `step5_ui_evidence.md`; `step6_regression_evidence.md` §1 |

## 3. Final test results (final code)
| Suite | Result | Log |
|---|---|---|
| Python evaluator | 67/67 | `evidence/step6_final_pytest_output.txt` |
| .NET intelligence tests | 83/83 | `evidence/step6_final_dotnet_tests_output.txt` |
| Client build (`tsc && vite build`) | OK, no TypeScript errors | `evidence/step6_final_client_build_output.txt` |
| Regression `on` / `evaluator-down` / `feature-off` | 20/20 · 11/11 · 11/11 | `evidence/step6_regression_*.md` |
| Browser scenarios (13 screenshots, final code) | all as named | `evidence/step5_screens/` |

## 4. Review items — final status (`docs/P01/Gap_Register.md`)
| Status | Items |
|---|---|
| Done / closed | R1-A, R1-B, R2-A (documented), R2-B, R2-E, R2-F (PostgreSQL), G3-1, R3-A, R3-B (APPROVED / CLOSED), R4-A, R4-B, R5-A, R5-B, G3-3 (dispositioned), G3-4, R2-D (P01 target) |
| Dispositioned for P01 | R1-C (contract proposal recorded), R2-C (SQL Server scripts prepared for the environment owner; not validated, not claimed), G3-2 (deferred with recommendation) |

## 5. Limitations
1. Validated on PostgreSQL only; SQL Server scripts are prepared but not run (R2-C). `ALLOW_SNAPSHOT_ISOLATION` must be reviewed and enabled by the environment owner before SQL Server use.
2. Tested on a disposable database with synthetic TST data; no real quotation acceptance in P01 (out of scope).
3. The UI switch is build-time (`VITE_INTELLIGENCE_ENABLED`); the server flag `Intelligence:Enabled` is the authoritative lock.
4. No rate limiting in P01 (G3-2 recommendation).
5. v1 has no dedicated reason codes for verified blockages (R1-C) or an incomplete candidate list (next action falls back to "confirm requirements").
6. The ERP client has no unit-test framework; UI behaviour is evidenced by the TypeScript build and browser screenshots.
7. The private clone is local and cannot be independently inspected; host edits are listed file by file in the change manifest.

## 6. ERP-owner findings (not changed under P01)
Quotation APIs mapped to `"*"`; view-only users see quotation action buttons (e.g. Revise); 11 `npm audit` findings and a large JS chunk; PostgreSQL default PUBLIC CONNECT on other local databases.
