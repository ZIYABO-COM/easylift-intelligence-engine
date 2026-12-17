# P06 — Deferred validation items (outside local engineering)

Kept separate from the Customer Validation Queue (business decisions) and the P06 Technical Gap Register.

| ID | Item | Depends on | Owner | When |
|---|---|---|---|---|
| DV-P06-01 | Business approval of eligibility, actionable definition, reviewer functions, ordering, field scope and workload bounds (P06-A1 … A4, B1, B2, C1); `rules_unconfirmed` until then | Management, access owner | Sahir / access owner | Customer validation |
| DV-P06-02 | Dated-quotation full-path verification (EL-S12 quotation half end to end) — needs a source of quotation service dates (G-P06-01, P06-A5 option A) | ERP change or approved date basis | Product owner / Mubashira | After an approved source exists |
| DV-P06-03 | Reconcile the queue route, menu entry, permission map and catalog lines with Mubashira's latest authorized ERP source (G-P06-05) | Latest ERP source | Nabeela with Mubashira | Integrated application verification |
| DV-P06-04 | Assign `Intelligence.PortfolioQueue.View` to real roles (default deny; no role has it) | Access owner decision | Access owner | Before enablement |
| DV-P06-05 | Reproduce EL-T31 on a real portfolio and confirm workload budgets (40 candidates, 25 s) in a real environment (EL-K03) | Approved environment and data | Environment owner | Release validation |
| DV-P06-06 | Producing rule for reviewer `commercial_review` (G-P06-06), if the business wants it | Business decision (P06-A3) | Management | Customer validation |

No staging or production deployment is authorized.
