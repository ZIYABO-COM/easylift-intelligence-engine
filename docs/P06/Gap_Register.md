# P06 — Technical Gap Register

Implementation findings and accepted limitations. Business decisions stay in `docs/Customer_Validation_Queue/P06_Business_Questions.md`; external, customer, access-owner and release dependencies stay in `docs/Post_P06_Deferred_Validation/`.

| ID | Finding | Status | Handling |
|---|---|---|---|
| G-P06-01 | ERP quotations store no service dates (`Quotation`: `QuotationDate`, `ValidUntil` only; no dates on lines). Real quotation assessments can only give `dates_unverified` / `confirm_requirements`. Dated EL-S12 quotation findings are verified with service-level canned quotation results; **dated-quotation full-path verification is outstanding** and source-dependent | Accepted limitation (P06-A5 option A, EL-W06-02 review §4) | Limitation `quotation_dates_not_stored`; Valid Until used only as a labelled ordering fallback (`valid_until`), never as availability evidence; no ERP date derivation |
| G-P06-02 | Entry review assumed quotation requirement dates and included status Revised (superseded revision) | Fixed in entry review rev 1.1 / contract | Revised excluded; order candidates aligned with the P04 billable class |
| G-P06-03 | The queue's open-quotation filter and the labelled Valid Until fallback need `Quotations.ValidUntil`, which the reader could not read | Fixed in EL-W06-03 | One column granted (`30_reader_grants_p06_queue.sql`); no other new column |
| G-P06-04 | The queue is stateless: every page re-selects and re-assesses up to 40 candidates through the P01 / P02 / P04 services (a few seconds locally). A record that changes between pages may move (no frozen snapshot, contract §6) | Accepted (by design, P06-C1 fallback) | Candidate budget 25 s, later candidates `deadline_exceeded` (partial); real-environment budgets stay with EL-K03 |
| G-P06-05 | The client route and navigation host lines are copied from the existing rental-order lines, whose exact shape in the ERP client was not available to the public repository | Open until the host-line script output is reviewed | `p06_host_lines.ps1` prints MANUAL with the surrounding lines when a shape is not a single line; reconciled again with the latest ERP source (DV-03) |
