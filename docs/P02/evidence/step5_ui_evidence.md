# P02 Step 5 — UI evidence (EL-T22 / EL-T23 / EL-T14 on screen)

Local test environment only: disposable database `easylift_intel_test`, local API with
`Intelligence__FieldScope__CostsApproved=true` and `Intelligence__FieldScope__ExposureApproved=true` set as terminal
environment variables for the broad-user captures (defaults stay **off**; no file changed). Quotation TST-QT-0006,
rental period 01–19 Jan 2027 (UAE days) unless stated.

| Screen | Case | Expected (hand calculation / rule) | Result |
|---|---|---|---|
| `S01_broad_options_table.png` | EL-T22 — admin, options table | 4 options listed, not ranked: Owned infeasible (1 of 2 on 1–14 Jan, unit committed elsewhere); Investor-owned infeasible (1 of 2); Supplier infeasible (0 of 2 on 1–7 Jan); Combined conditional (2 of 2, 0 verified — driver to confirm); known amount AED 18,000.00 only for supplier and combined | Pass |
| `S02_broad_amounts_exposure_confirm.png` | EL-T22 — amounts / missing / exposure / to confirm | "Known amounts so far (not a ranking)" with the not-a-contractual-total caveat; missing transport / owned cost; exposure 6,000.00 / 6,000.00 AED facts only; one "To confirm before deciding" list | Pass |
| `S03_broad_option_opened.png` | EL-T22 — option details | Combined: 1–7, 8–14, 15–19 Jan, each 2 conditional, 0 not covered; reasons | Pass |
| `S04_network_200.png` | Network | One `POST …/assessments:preview`, 200, one request per click | Pass |
| `S05_loading.png` | EL-T23 — loading | Button "Checking…" disabled, date inputs disabled, live status text, previous result cleared | Pass |
| `S06_narrow_screen.png` | EL-T23 — narrow viewport (768 px) | Inputs wrap; options table scrolls inside its own region; page not broken | Pass |
| `S06b_phone_width_erp_menu.png` | Finding (ERP shell) | At 390 px the ERP left menu keeps its full width and squeezes all page content (ERP layout, outside the Intelligence boundary) | Recorded as finding |
| `S07_keyboard_focus.png` | EL-T23 — keyboard | Tab from the button reaches the options table region and each option; Enter opens Combined; focus outline visible | Pass |
| `S08_evaluator_down_503.png` | EL-T23 / EL-T12 — service failure | Evaluator stopped → "temporarily unavailable, so no result is shown", reference shown, no partial result; rest of the quotation page usable | Pass |
| `S09a_test_role_temporary.png` / `S09c_test_role_restored.png` | Test-role change | `TST Quote Viewer` temporarily given `Sales.Quotations.View`, then restored to its single permission (disposable DB only, as in P01 T5–T7) | Done / restored |
| `S09_narrow_user.png` (+ `S09b_…`) | EL-T14 on screen — quotation-only user | Only Owned fleet; no amounts, no exposure; rental order number, unit code of the C/O Sponsor unit and links hidden; Owned fleet rows identical to the admin's | Pass |
| `S10_revision_conflict_409.png` | EL-T23 — revision conflict | Revision changed to 1 while the page was open → "This quotation has changed…", **Reload quotation** button, reference; revision restored to 0 | Pass |

Findings
- **F-P02-02** (ERP): Equipment list 500 for a supplier unit without a supplier — test data fixed (`16_fixture_fix_supplier_link.sql`).
- **F-P02-03** (ERP shell): at phone width the ERP left menu does not collapse (`S06b`). Intelligence panel itself wraps and scrolls; no ERP layout change made.
