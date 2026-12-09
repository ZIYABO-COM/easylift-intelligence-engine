# P04 Step 5 - Order performance endpoint (direct API)

Run: 2026-12-09 10:04:19 UTC, API http://localhost:5160/api, disposable database easylift_intel_test

| Id | Check | Expected | Actual | Result | Note |
|---|---|---|---|---|---|
| A | No sign-in -> preview | 401 | 401 | Pass |  |
| B | Order-only user -> GET rental order | 200 | 200 | Pass | the order itself opens for this user |
| C | Order-only user (no Intelligence permission) -> preview | 403 | 403 | Pass | requiredPermission: Intelligence.OrderPerformance.View |
| C2 | 403 names the Intelligence permission | Intelligence.OrderPerformance.View | Intelligence.OrderPerformance.View | Pass |  |
| C3 | 403 body contains no result | False | False | Pass |  |
| D | Intelligence-only user (no Sales.RentalOrders.View) -> preview | 404 | 404 | Pass |  |
| E | Narrow user, TP4-RO-50 -> preview | 200 | 200 | Pass |  |
| E2 | TP4-RO-50 state | covered_alternate | covered_alternate | Pass |  |
| E3 | Narrow: collections and costs withheld | True | True | Pass |  |
| E4 | Narrow: no invoice link (no Finance.Invoices.View) | False | False | Pass |  |
| F | Narrow user, TP4-RO-51 state | verified_gap | verified_gap | Pass | HTTP 200 |
| G | Admin, TP4-RO-50 -> preview | 200 | 200 | Pass |  |
| G2 | Admin: invoice link present | True | True | Pass |  |
| G3 | Admin: amounts null while the approval switch is off (default) | True | True | Pass |  |
| H | Admin, TP4-RO-01 (January 2027, assessed today) state | period_open | period_open | Pass | HTTP 200 |
| I | Admin, unknown order -> preview | 404 | 404 | Pass |  |
| J | Admin, unknown field -> preview | 400 | 400 | Pass |  |
| K | Admin, old stamp -> preview | 409 | 409 | Pass |  |
| L | Admin, returned stamp -> preview | 200 | 200 | Pass | stamp 2026-09-20T00:00:00Z |
| M | 200 answer is not cached | no-store | no-store | Pass |  |
| N | Quotation preview regression (admin, TST-QT-0006) | 200 | 200 | Pass |  |
| O | Clone host lines (map / catalog / page) | 1/1/2 | 1/1/2 | Pass |  |
