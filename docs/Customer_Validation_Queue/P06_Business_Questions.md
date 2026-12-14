# P06 — Portfolio Review Queue: Business questions (Customer Validation Queue)

Engineering continues with the stated fallback until an owner answers. A fallback is **not** an approved customer policy.

| ID | Owner | Question | Engineering fallback until answered | Decision |
|---|---|---|---|---|
| P06-A1 | Management / Operations | Which quotations and orders should the queue look at? (quotation statuses, how far ahead the requirement start may be, which order statuses) | Quotations: Draft, Sent, Revised, PendingSalesReview, SalesApproved, Approved; requirement start today − 7 … today + 60 days. Orders: billable (Active, ReturnDue) | EL-D09 |
| P06-A2 | Management | Which findings count as "actionable"? Should a feasible quotation that only needs a normal review appear? | Quotation: any reason except plain "review the supported plan". Order: any next check except "none" / "await period end". Extension scenarios never | EL-R09 |
| P06-A3 | Management | Which team should review each type of finding? (Sales, Operations, Procurement, Finance, Commercial review) | Fixed mapping from the next check (Step 2 table) | EL-R09 |
| P06-A4 | Management | In what order should items appear? Is a severity or priority needed? | Earliest decision date first; stable tie-breaker (type, document number, ID); no severity score | EL-R09 |
| P06-B1 | Product owner / access owner | What may the queue show about each item? (customer name, amounts, supplier or investor identity) | Document number, status, finding codes and next checks only; details only on the detail page under its own rules | EL-D09 |
| P06-B2 | Product owner / access owner | Who may see the queue? Should it show only the user's own records (for example by operations owner), or every record the user can already view in the ERP? | New permission `Intelligence.PortfolioQueue.View` (default deny); same record scope as the ERP today (no owner filter); each source needs its own existing intelligence permission | EL-D09 |
| P06-C1 | Product owner / environment owner | How many records may one queue request assess, and how fast must it answer? | 40 candidates per request, 20 groups per page; over the bound → "partial", never "empty" | EL-K03 |
