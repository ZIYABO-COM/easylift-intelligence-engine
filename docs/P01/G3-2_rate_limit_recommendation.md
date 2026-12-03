# G3-2 — Rate limiting for the quotation preview: recommendation and P01 disposition

## Disposition for P01: deferred (not required for the P01 acceptance scope)
P01 is an internal, advisory, read-only preview tested on a disposable database. Rate limiting is not added in
P01, as directed ("do not add unapproved host changes solely for this improvement"). Existing protections that
bound the cost of one request:

| Protection | Where |
|---|---|
| Sign-in required + `Intelligence.QuotationPreview.View` + `Sales.Quotations.View` | endpoint filter + service |
| Feature off by default (`Intelligence:Enabled`) | host registration |
| Request body limit 4 KB; scenario ≤ 366 days; years 2000–2100 | controller / service |
| At most 100 same-category candidates per line (R4-A) | projection builder |
| One read-only snapshot transaction, 6 narrow queries | read store |
| Evaluator: private address, service token, 5 s timeout, 512 KB answer limit | evaluator client |
| UI: one request at a time per panel; 429 already handled ("Too many checks…") | React panel |

## Recommendation before a staging or production rollout (needs approval)
- **Policy:** fixed window per signed-in user (partition key = user ID claim, fall back to IP), **20 previews per minute**, queue 0, rejection **429** with the v1 `problem` body (`throttled`). Optionally a global concurrency limit of 10 previews per API instance.
- **How, with no change to `Program.cs`:** EasyLift already calls `AddRateLimiter(...)` and `app.UseRateLimiter()`. The policy can be registered inside `AddIntelligence(...)` with `services.Configure<RateLimiterOptions>(o => o.AddPolicy("intelligence-preview", ...))` and attached to the intelligence endpoint only. Because the attribute would name a policy that does not exist when the feature is off, the endpoint must keep returning 404 when off; this needs a small design check and its own tests (on: 429 after the limit; off: still 404).
- **Evidence to add then:** a test that the 21st request in a minute gets 429 and the UI message; a test that the ERP login/password policies are unchanged.
