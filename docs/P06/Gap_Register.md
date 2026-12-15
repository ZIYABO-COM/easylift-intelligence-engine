# P06 — Technical Gap Register

Implementation findings and accepted limitations. Business decisions stay in `docs/Customer_Validation_Queue/P06_Business_Questions.md`; external, customer, access-owner and release dependencies stay in `docs/Post_P06_Deferred_Validation/`.

| ID | Finding | Status | Handling |
|---|---|---|---|
| G-P06-01 | ERP quotations store no service dates (`Quotation`: `QuotationDate`, `ValidUntil` only; no dates on lines). Real quotation assessments can only give `dates_unverified` / `confirm_requirements`. Dated EL-S12 quotation findings are verified with service-level canned quotation results; **dated-quotation full-path verification is outstanding** and source-dependent | Accepted limitation (P06-A5 option A, EL-W06-02 review §4) | Limitation `quotation_dates_not_stored`; Valid Until used only as a labelled ordering fallback (`valid_until`), never as availability evidence; no ERP date derivation |
| G-P06-02 | Entry review assumed quotation requirement dates and included status Revised (superseded revision) | Fixed in entry review rev 1.1 / contract | Revised excluded; order candidates aligned with the P04 billable class |
