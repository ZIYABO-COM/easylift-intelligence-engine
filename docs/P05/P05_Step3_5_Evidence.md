# P05 â€” EL-W05-03 â€¦ EL-W05-05 implementation evidence (consolidated submission)

Submitted together as approved in the EL-W05-02 review (Â§9), in the published order, with the evidence of each work item kept separate. Disposable environment only (`easylift_intel_test`, fixtures 28 / 29, local API and evaluator). Nothing deployed. EL-W05-06 (closure) follows.

**Baseline:** contract `order-extension v1` rev 1.1 (release-evidence clarification, public `e0bc173`); ERP reference `273a07b`; P04 accepted baseline `b54c28f` / `5e0e896`.

## EL-W05-03 â€” Evaluate confirmed overlap

| Item | Evidence |
|---|---|
| Commits | public `7642a9b`, private clone `4f10144` (local) |
| Rules `EL-EXT-1.0` | `evaluator/src/easylift_evaluator/extension_engine.py`; private route `/internal/v1/order-extension:evaluate` (token, shape and semantic checks of input and own output) |
| Source projections | `ExtensionFactsReader` (one read snapshot), `ExtensionScenarioBuilder` (Â§3.1 â€“ Â§3.3), `CommitmentClassifier` (Â§3.4 rev 1.1: hold classes; release only on evidence â€” unit Available, completed return, subsequent handover to this order), `ExtensionInputBuilder` (opaque keys, supplier cover, candidates, bounds) |
| .NET validation | `ExtensionEvaluationValidator` (same rules as `check_extension_evaluation_semantics`) |
| Reads | four read-only reads on columns already granted (no new grants) |
| Independent oracle | Python: every data case C01 â€“ C10, C13 â€“ C15 equals the hand-written expectation (`test_extension_engine.py`). Cross-language: .NET builder â†’ Python engine â†’ .NET validator for all 13 evaluator cases, every answer accepted and equal to the oracle; the .NET EL-S11 message equals contract example 03 |
| Tests | Python 291 passed (167 P01 â€“ P04 + 124 P05). .NET 367 passed at this step (301 + 66), incl. database reads of fixture 28 (release evidence C06 / C14 / C15, supplier cover C08 / C09) |

## EL-W05-04 â€” Expose supported history

| Item | Evidence |
|---|---|
| Commits | public `f9d7a24`, private clone `df855b9` (local) |
| Behaviour | `ExtensionHistoryBuilder`: calls the accepted P04 service for the same order and caller, pinned to the same order stamp; copies P04's counts and window; collections / known costs only where P04 shows them; nothing recomputed or projected onto the additional window. No P04 permission â†’ `not_in_scope` (P04 not called). P04 failure â†’ `unavailable`, conflict result still returned |
| Tests | .NET 378 passed (11 new history tests) |

## EL-W05-05 â€” Native integration and verification

| Item | Evidence |
|---|---|
| Endpoint | `POST /api/intelligence/v1/rental-orders/{id}/extension:preview` (`IntelligenceOrderExtensionController`, `OrderExtensionPreviewService`, `ExtensionResultMapper`) |
| Permission | `Intelligence.OrderExtension.View`, default deny; host lines applied by `scripts/p05_host_lines.ps1` (map +1, catalog +5, page +2); API start-up permission check clean |
| Field scope (Â§7) | Level A (minimum assessment, neutral evidence) for every caller; level B (order number + link) only with the default-off switch `Intelligence:OrderExtension:OtherOrderIdentityApproved`; customer never shown |
| Panel | `OrderExtensionPanel.tsx` on the rental order page (date picker, result per line, options with "Check this day", P04 history, limitations; "not saved" label) |
| .NET tests | **400 passed, 0 failed** (301 P01 â€“ P04 + 99 P05) |
| Python tests | **291 passed** |
| Live API checks | `docs/P05/evidence/step5_api_checks.md`: 46 checks, all Pass â€” 401 / 403 (names `Intelligence.OrderExtension.View`) / 404; EL-S11 narrow and broad (10 â€“ 15 Feb, 6 days; shortened 9 Feb; TP5-U01R; history from P04; identity withheld); oracle cases C02 â€“ C15; C09 without sub-rental scope; R01 â€“ R04 (not assessable, 400, 409); unknown order 404; `no-store`; R10 repeated previews equal, the offered day 9 Feb has no conflict, order stamp unchanged (EL-T17); admin identity withheld; P04 and P01 / P02 regression 200; host lines present |
| Identity switch | `docs/P05/evidence/step5_api_checks_identity_on.md`: R06 â€“ R06d Pass (TP5-RO-02 and its link shown with the switch on; customer never; no withheld limitation). Switch turned off again afterwards |
| Saved answers | `docs/P05/evidence/api_*.json`, each checked against the contract schema and the public-result semantic rules (`check_extension_result_semantics`) |
| Screen | Admin: "Conflict found" 10 â€“ 15 Feb (6 days), "Free until 09 Feb 2027", shorter extension to 09 Feb (9 days) with "Check this day" â†’ "No conflict found (not a confirmation)", replacement TP5-U01R (possible only), billing history of the current term from P04, limitations. Narrow user: same conflict, no unit links, no history, "Other bookings are shown without their order or customer" |
| EL-T17 | No write path in the extension code; repeated previews leave the order stamp unchanged (R10) |

## Findings and corrections

- **G-P05-07 (fixed, expectation only):** oracle C01 history figures assumed the full order period; the accepted P04 window ends with the assessment month, so the live answer (copied from P04) is Nov â€“ Dec 2026. Oracle, example 02 and contract Â§9 corrected; no code change.
- Nonblocking technical gaps G-P05-01 â€“ 06: `docs/P05/Gap_Register.md`.
- Deferred validations DV-P05-01 â€“ 05: `docs/Post_P06_Deferred_Validation/P04_P06_Deferred_Items.md`.
- Business questions P05-A1 â€“ B2 stay open; engineering fallbacks labelled `rules_unconfirmed`.

## Not done here (by design)

No staging / production deployment; no customer data; identity switch stays off; no ERP write, reservation, repricing, renewal automation or P06 portfolio function.
