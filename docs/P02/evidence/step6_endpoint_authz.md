# P02 Step 6 - Endpoint authorization (direct API)

Run: 2026-12-07 06:12:52 UTC, API http://localhost:5160/api, quotation TST-QT-0006, disposable database easylift_intel_test

| Id | Check | Expected | Actual | Result | Note |
|---|---|---|---|---|---|
| A | No sign-in -> preview | 401 | 401 | Pass |  |
| B | Quote-only user -> GET quotation | 200 | 200 | Pass | quotation view works for this user |
| C | Quote-only user (no Intelligence permission) -> preview | 403 | 403 | Pass | requiredPermission: Intelligence.QuotationPreview.View |
| C2 | 403 names the Intelligence permission | Intelligence.QuotationPreview.View | Intelligence.QuotationPreview.View | Pass | 403 body: {"succeeded":false,"error":"You do not have permission to do this.","requiredPermission":"Intelligence.QuotationPreview.View"} |
| C3 | 403 body contains no assessment | False | False | Pass |  |
| D | Intelligence-only user (no Sales.Quotations.View) -> preview | 404 | 404 | Pass |  |
| E | Admin -> preview | 200 | 200 | Pass |  |
| M | Private clone EndpointPermissionMap maps the preview to the Intelligence permission | True | True | Pass | ["IntelligenceQuotations.Preview"] = "Intelligence.QuotationPreview.View",   // P01 intelligence preview |
