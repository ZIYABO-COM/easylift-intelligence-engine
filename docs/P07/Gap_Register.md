# P07 — Technical Gap Register

| ID | Finding | Status | Handling |
|---|---|---|---|
| G-P07-01 | Published P07 post lacks §5 – §9 and the §4 table does not render | Accepted (lead clarification, 17 Dec 2026) | Approved sequence EL-W07-01 … 06; §4 reconciled in the entry review §3 |
| G-P07-02 | Quotation insights need temporary dates (no stored service dates, G-P06-01) | Accepted limitation (carried from P06) | Date input kept in the quotation panel; undated state worded as incomplete, never as a risk |
| G-P07-03 | P06 "Review queue" menu entry stayed visible with the intelligence feature off (found in browser check, P07-VA-01) | Fixed in EL-W07-05 | Menu entry follows `VITE_INTELLIGENCE_ENABLED`; verified L5 |
| G-P07-04 | P06 API check "host lines (import + navigation)" now counts 5 instead of 3 references to the queue component | Expected — intended W05 change | The two list pages import `PortfolioQueueView`; all 42 functional checks pass. The P06 check expectation is not edited (accepted P06 evidence left unchanged) |
| G-P07-05 | "Before" state captured by running the same pages with the feature off (identical to the pre-P07 ERP pages, VA-01) where separate earlier screenshots were not kept | Accepted | Screenshots with feature off / on |
| G-P07-06 | Drawer filter row wraps "Commercial review" at drawer width; reviewer `commercial_review` still has no producing rule (G-P06-06) | Cosmetic / carried | Recorded as a UI enhancement idea; no change in P07 |
