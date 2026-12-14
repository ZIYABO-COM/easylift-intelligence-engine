# P05 Step 5 - Order extension endpoint (direct API) - identity switch ON  Run: 2026-12-14 06:22:41 UTC, API http://localhost:5160/api, disposable database easylift_intel_test  | Id | Check | Expected | Actual | Result | Note | |---|---|---|---|---|---|
| R06 | Identity switch ON: conflicting order number shown | TP5-RO-02 | TP5-RO-02 | Pass | HTTP 200 |
| R06b | Identity switch ON: link to that order | /rental-orders/f5400000-0000-4000-8000-000000000002 | /rental-orders/f5400000-0000-4000-8000-000000000002 | Pass |  |
| R06c | Identity switch ON: customer never shown | False | False | Pass |  |
| R06d | Identity switch ON: no identity-withheld limitation | False | False | Pass |  |
