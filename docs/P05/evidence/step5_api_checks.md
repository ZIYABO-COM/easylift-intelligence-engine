# P05 Step 5 - Order extension endpoint (direct API)  Run: 2026-12-14 12:39:47 UTC, API http://localhost:5160/api, disposable database easylift_intel_test  | Id | Check | Expected | Actual | Result | Note | |---|---|---|---|---|---|
| A | No sign-in -> preview | 401 | 401 | Pass |  |
| B | Order-only user (no extension permission) -> preview | 403 | 403 | Pass |  |
| B2 | 403 names the extension permission | Intelligence.OrderExtension.View | Intelligence.OrderExtension.View | Pass |  |
| B3 | 403 body contains no result | False | False | Pass |  |
| C | Extension-only user (no Sales.RentalOrders.View) -> preview | 404 | 404 | Pass |  |
| D | Narrow, EL-S11 -> outcome | conflict_confirmed | conflict_confirmed | Pass | HTTP 200 |
| D2 | Narrow, EL-S11 -> conflict 10-15 Feb, 6 days | 2027-02-10/2027-02-16/6 | 2027-02-10/2027-02-16/6 | Pass |  |
| D3 | Narrow: other order identity withheld (level A) | True | True | Pass |  |
| D4 | Narrow: other order number / customer not in the answer | False | False | Pass |  |
| D5 | Narrow: no equipment link, history not in scope | True | True | Pass |  |
| D6 | Narrow: scenario labelled not saved | proposed_extension_not_saved | proposed_extension_not_saved | Pass |  |
| E | Broad, EL-S11 -> outcome | conflict_confirmed | conflict_confirmed | Pass | HTTP 200 |
| E2 | Broad: shortened extension to 9 Feb (9 days) | 2027-02-09/9 | 2027-02-09/9 | Pass |  |
| E3 | Broad: replacement candidate | TP5-U01R | TP5-U01R | Pass |  |
| E4 | Broad: history from P04 shown | shown | shown | Pass | counts: {"not_assessable":0,"period_open":1,"reconciliation_required":0,"covered_confirmed":0,"covered_alternate":1,"pending_draft":0,"verified_gap":0} |
| E5 | Broad: equipment link present | True | True | Pass |  |
| E6 | Broad: identity still withheld (switch off) | True | True | Pass |  |
| F-C02 | Broad, oracle C02 -> outcome / reason | conditional/provisional_hold_overlaps | conditional/provisional_hold_overlaps | Pass | HTTP 200 |
| F-C03 | Broad, oracle C03 -> outcome / reason | no_conflict_found/ | no_conflict_found/ | Pass | HTTP 200 |
| F-C04 | Broad, oracle C04 -> outcome / reason | conflict_confirmed/confirmed_commitment_overlaps | conflict_confirmed/confirmed_commitment_overlaps | Pass | HTTP 200 |
| F-C05 | Broad, oracle C05 -> outcome / reason | no_conflict_found/ | no_conflict_found/ | Pass | HTTP 200 |
| F-C06 | Broad, oracle C06 -> outcome / reason | conditional/release_not_evidenced | conditional/release_not_evidenced | Pass | HTTP 200 |
| F-C07 | Broad, oracle C07 -> outcome / reason | conditional/release_not_evidenced | conditional/release_not_evidenced | Pass | HTTP 200 |
| F-C08 | Broad, oracle C08 -> outcome / reason | conditional/supplier_cover_unconfirmed | conditional/supplier_cover_unconfirmed | Pass | HTTP 200 |
| F-C09 | Broad, oracle C09 -> outcome / reason | no_conflict_found/ | no_conflict_found/ | Pass | HTTP 200 |
| F-C10 | Broad, oracle C10 -> outcome / reason | conflict_confirmed/confirmed_commitment_overlaps | conflict_confirmed/confirmed_commitment_overlaps | Pass | HTTP 200 |
| F-C11 | Broad, oracle C11 -> outcome / reason | not_assessable/order_is_draft | not_assessable/order_is_draft | Pass | HTTP 200 |
| F-C12 | Broad, oracle C12 -> outcome / reason | not_assessable/order_ended | not_assessable/order_ended | Pass | HTTP 200 |
| F-C13 | Broad, oracle C13 -> outcome / reason | not_assessable/line_not_assessable | not_assessable/line_not_assessable | Pass | HTTP 200 |
| F-C14 | Broad, oracle C14 -> outcome / reason | no_conflict_found/ | no_conflict_found/ | Pass | HTTP 200 |
| F-C15 | Broad, oracle C15 -> outcome / reason | no_conflict_found/ | no_conflict_found/ | Pass | HTTP 200 |
| F-C04b | C04: one conflict day (15 Feb), shortened to 14 Feb | 1/2027-02-14 | 1/2027-02-14 | Pass |  |
| F-C10b | C10: no eligible replacement (other unit booked 12-20 Feb) | True | True | Pass |  |
| F-C10c | C10 broad: only evidence used by the result (order, line, unit, 1 booking) | order,order_line,unit,other_order_line | order,order_line,unit,other_order_line | Pass | G-P05-08 |
| F-C10d | C10 broad: ineligible unit TP5-U10R not in the answer | False | False | Pass | G-P05-08 |
| F-C10e | C10 narrow: only evidence used by the result | order,order_line,unit,other_order_line | order,order_line,unit,other_order_line | Pass | G-P05-08 |
| G | Narrow (no sub-rental view), C09 supplier unit | conditional/supplier_cover_unconfirmed | conditional/supplier_cover_unconfirmed | Pass | HTTP 200 |
| H1 | R01: proposed day = current last day | not_assessable/proposed_not_after_current_end | not_assessable/proposed_not_after_current_end | Pass |  |
| H2 | R02: more than 366 extra days | not_assessable/extension_too_long | not_assessable/extension_too_long | Pass |  |
| H3 | R03: malformed date -> 400 | 400 | 400 | Pass |  |
| H3b | R03: unknown field -> 400 | 400 | 400 | Pass |  |
| H4 | R04: old stamp -> 409 | 409 | 409 | Pass |  |
| H5 | Current stamp -> 200 | 200 | 200 | Pass | stamp 2026-12-11T00:00:00Z |
| H6 | Unknown order -> 404 | 404 | 404 | Pass |  |
| H7 | 200 answer is not cached | no-store | no-store | Pass |  |
| I | R10: same day -> same answer (apart from IDs and times) | True | True | Pass |  |
| I2 | R10: the offered shorter day (9 Feb) has no conflict | no_conflict_found | no_conflict_found | Pass |  |
| I3 | R10 / EL-T17: order stamp unchanged after the previews | 2026-12-11T00:00:00Z | 2026-12-11T00:00:00Z | Pass | the order was not changed |
| J | Admin, EL-S11: identity withheld while the switch is off | True | True | Pass | HTTP 200 |
| K1 | P04 regression: order performance TP4-RO-50 | 200 | 200 | Pass |  |
| K2 | P01/P02 regression: quotation preview TST-QT-0006 | 200 | 200 | Pass |  |
| L | Clone host lines (map / catalog / page) | 1/1/2 | 1/1/2 | Pass |  |
