# P01 — Business Questions (Customer Validation Queue)

**Phase:** P01 — Native Owned-Fleet Quotation Preview (CLOSED, accepted with recorded limitations) · **Status:** open items carried for the consolidated customer discussion. P01 is not reopened; answers are handled through change control.

## P01-Q1 (EL-D09)

| Field | Value |
|---|---|
| Question ID / phase | P01-Q1 / P01 |
| Business question | Which EasyLift roles should get the "Rental Decision (quotation preview) → View" tick-box? |
| ERP observation | P00 rule 11 proposed Admin, Management, SalesUser, OperationsUser; The tick-box exists in Admin → Roles; Admin has all permissions; other roles have it only if an administrator ticks it. |
| Responsible function | Product owner, access owner |
| Current approved fallback | Only Admin by default; other roles get it only when an administrator ticks it. |
| Impact | Who can use the feature after release. |
| Affects | Business acceptance, Production release |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P01-Q2 (EL-D01, EL-D02)

| Field | Value |
|---|---|
| Question ID / phase | P01-Q2 / P01 |
| Business question | Confirm the P00 business-rule decisions 1–12 and S1–S6 used in P01 (temporary scenario dates, opened revision only, charge lines excluded, owned = SourceType Own, Draft orders block, open-ended blocks until verified return, same-day handover, UAE time, earlier-revision hint only). |
| ERP observation | Recorded as "approved to proceed (Mubashira) · open to Sahir's review" in the P00 readiness record; implemented and accepted in P01. |
| Responsible function | Product owner (Sahir) |
| Current approved fallback | Rules as implemented in P01. |
| Impact | Any change becomes a versioned rule change. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P01-Q3 (Release scope)

| Field | Value |
|---|---|
| Question ID / phase | P01-Q3 / P01 |
| Business question | Rate limiting for the preview in staging/production: approve the recommendation (20 previews per user per minute, 429 "too many checks")? |
| ERP observation | G3-2 deferred for the P01 engineering slice; recommendation in `docs/P01/G3-2_rate_limit_recommendation.md`. |
| Responsible function | Product owner, Operations |
| Current approved fallback | No rate limit in the engineering slice. |
| Impact | Needed before controlled deployment. |
| Affects | Production release |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P01-Q4 (ERP backlog (CR-IE-01))

| Field | Value |
|---|---|
| Question ID / phase | P01-Q4 / P01 |
| Business question | Allow allocation for a future window when no order overlaps (today the Available-status gate blocks all dates)? |
| ERP observation | P00 §4.2: allocation requires `Equipment.Status = Available`. |
| Responsible function | ERP owner |
| Current approved fallback | Intelligence reports the ERP gate as a condition; ERP unchanged. |
| Impact | Explains why some "conditional" results cannot be acted on directly. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P01-Q5 (ERP backlog (CR-IE-02))

| Field | Value |
|---|---|
| Question ID / phase | P01-Q5 / P01 |
| Business question | Encourage or require a Planned Return date on rental orders (open-ended orders block all future dates)? |
| ERP observation | P00: open-ended orders are common in test data. |
| Responsible function | ERP owner, Operations |
| Current approved fallback | Open-ended commitments block until a verified return. |
| Impact | More conditional / insufficient results. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P01-Q6 (ERP backlog (CR-IE-03))

| Field | Value |
|---|---|
| Question ID / phase | P01-Q6 / P01 |
| Business question | Make sure staff complete the "set to Available" step after a return? |
| ERP observation | Units can remain `Returned` and look unavailable. |
| Responsible function | ERP owner, Operations |
| Current approved fallback | `Returned` status → return readiness unknown. |
| Impact | More conditional results. |
| Affects | Business acceptance |
| Customer response | — |
| Final disposition | — (pending customer discussion) |

## P01-Q7 (ERP backlog (CR-IE-04))

| Field | Value |
|---|---|
| Question ID / phase | P01-Q7 / P01 |
| Business question | Give price, cost and profit their own permissions on existing screens (quotation read API is `"*"`; HRUser starter role has Quotations View)? |
| ERP observation | P00 S4 and P01 findings. |
| Responsible function | ERP owner, Finance |
| Current approved fallback | Intelligence applies its own field scope; ERP unchanged. |
| Impact | ERP data exposure outside the intelligence feature. |
| Affects | Production release |
| Customer response | — |
| Final disposition | — (pending customer discussion) |
