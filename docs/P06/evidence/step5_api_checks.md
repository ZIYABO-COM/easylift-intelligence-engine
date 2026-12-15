# P06 Step 5 - Review queue endpoint (direct API)

Run: 2026-12-15 08:12:46 UTC, API http://localhost:5160/api, disposable database easylift_intel_test

| Id | Check | Expected | Actual | Result | Note |
|---|---|---|---|---|---|
| A | No sign-in -> queue | `401` | `401` | Pass |  |
| B | User without the queue permission -> 403 | `403` | `403` | Pass |  |
| B2 | 403 names the queue permission; no list in the body | `Intelligence.PortfolioQueue.View/False` | `Intelligence.PortfolioQueue.View/False` | Pass |  |
| C | Queue permission only -> no_sources_in_scope, nothing listed (Q03) | `no_sources_in_scope/0` | `no_sources_in_scope/0` | Pass | HTTP 200 |
| D0 | Broad caller, first page -> 200 | `200` | `200` | Pass |  |
| D1 | TP6-RO-02 (O2): one finding verified_gap / check_billing_record / Finance | `verified_gap/check_billing_record/finance` | `verified_gap/check_billing_record/finance` | Pass |  |
| D1b | TP6-RO-02 link built by the server; decision basis | `/rental-orders/62000000-0000-4000-8000-000000000002/earliest_actionable_period` | `/rental-orders/62000000-0000-4000-8000-000000000002/earliest_actionable_period` | Pass |  |
| D2 | TP6-RO-01 (O1, alternate coverage, next check none) is not listed | `0` | `0` | Pass |  |
| D3 | TP6-QT-01 (real undated path): dates_unverified / confirm_requirements / Sales | `dates_unverified/confirm_requirements/sales` | `dates_unverified/confirm_requirements/sales` | Pass |  |
| D3b | TP6-QT-01 decision date = Valid Until (labelled), rev 0, Sent | `2026-12-31/valid_until/0/Sent` | `2026-12-31/valid_until/0/Sent` | Pass |  |
| D4 | Order of EL-S12: TP6-RO-02 before TP6-QT-01 | `True` | `True` | Pass | positions 1 / 12 |
| D5 | Latest revision only: TP6-QT-03 rev 1 and TP6-QT-05 rev 1, once each | `1:/quotations/61000000-0000-4000-8000-000000000004|1:/quotations/61000000-0000-4000-8000-000000000006` | `1:/quotations/61000000-0000-4000-8000-000000000004|1:/quotations/61000000-0000-4000-8000-000000000006` | Pass | S01 |
| D6 | Selection negatives absent (Converted, Revised, older revision, Sales type, deleted, expired, Draft / deleted order) | `0` | `0` | Pass | S01 - S03 |
| D7 | Counts basis and completeness (25 TP6-QB quotations exceed the bound) | `assessed_candidate_set/partial/True` | `assessed_candidate_set/partial/True` | Pass | found >= assessed 40 |
| D8 | Limitations | `True` | `True` | Pass | rules_unconfirmed,bound_reached,quotation_dates_not_stored |
| D9 | Paging at 20: positions 1..N without gap or repeat; N = counts.groups | `True` | `True` | Pass | 26 groups on 2 page(s) |
| D10 | No customer, amount, unit, invoice or free text in the answer | `False` | `False` | Pass | S04 / P06-B1 |
| D11 | 200 answer is not cached | `no-store` | `no-store` | Pass |  |
| E0 | Narrow caller, first page -> 200 | `200` | `200` | Pass |  |
| E1 | Narrow: no rental order in groups | `0` | `0` | Pass |  |
| E2 | Narrow: order source not in scope, limitation shown | `rental_order/True` | `rental_order/True` | Pass |  |
| E3 | Narrow: no trace of TP6-RO-* / order ids / order findings | `False` | `False` | Pass | EL-T31 |
| E4 | Narrow TP6-QT-01 group = broad (findings, decision date, link) | `True` | `True` | Pass | differential Q01 / Q02 |
| F1 | Filter Finance: only Finance findings; TP6-RO-02 listed; no quotation | `True/1/0` | `True/1/0` | Pass | Q15 |
| F2 | Filter Finance: counts follow the filter | `True` | `True` | Pass |  |
| F3 | Filter Quotation (broad): no orders; a filter, not missing access | `0/0/False` | `0/0/False` | Pass | Q16 |
| G1 | Paging at 7: consecutive, no repeat, page sizes | `True` | `True` | Pass | sizes 7/7/7/7/7 |
| G2 | Paging at 7: counts and completeness identical on every page | `1` | `1` | Pass | S13 |
| H0 | Broad page 1 at 7 has a next page token | `True` | `True` | Pass |  |
| H1 | Token of another caller with the same permissions -> 400, nothing returned (S09) | `400/False` | `400/False` | Pass |  |
| H2 | Same caller, other filters -> 400 (S10) | `400` | `400` | Pass |  |
| H3 | Narrow caller with the broad caller's token -> 400 (S09 / S11) | `400` | `400` | Pass |  |
| H4 | Modified token -> 400 (S12) | `400` | `400` | Pass |  |
| H5 | Random token -> 400; token not echoed (S12) | `400/False` | `400/False` | Pass |  |
| H6 | Own valid token -> 200, page 2 starts at position 8 | `200/8` | `200/8` | Pass |  |
| I1 | Unknown field (sort) -> 400 | `400` | `400` | Pass |  |
| I2 | pageSize 21 -> 400 | `400` | `400` | Pass |  |
| J | Repeated queries give the same page (apart from IDs, times, token) | `True` | `True` | Pass | S06 |
| K1 | P04 regression: order performance TP4-RO-50 | `200` | `200` | Pass |  |
| K2 | P01 / P02 regression: quotation preview TST-QT-0006 | `200` | `200` | Pass |  |
| K3 | P05 regression: extension preview TP5-RO-01 | `200` | `200` | Pass |  |
| K4 | Native rental order page API still answers (TP6-RO-02) | `200` | `200` | Pass |  |
| L | Clone host lines (map / catalog / client route + import + navigation) | `1/1/3` | `1/1/3` | Pass |  |

**Summary:** 43 passed, 0 failed
