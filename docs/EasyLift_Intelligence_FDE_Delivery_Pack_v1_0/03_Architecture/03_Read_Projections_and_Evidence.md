# Read projections and evidence

**Authority:** [Domain and Data Guide](../02_Feeder_Documents/03_Domain_and_Data_Guide.md) EL-M01 through EL-M18, permission rules EL-P01 through EL-P06, and the rulebook. This feeder defines what .NET must assemble for the Python engine and where interpretation belongs.

## 1. First-release read projections

| Projection | Source grain and filters | Minimal facts sent for evaluation | Evidence boundary |
| --- | --- | --- | --- |
| Decision anchor and terms | Selected quotation ID and revision, authorized customer/site scope, non-deleted quotation and lines | Requirement keys, explicit product or equipment class evidence, quantity, service window, driver/site obligations, permitted quote terms | Quote validity has a separate meaning from service dates. A selected historical revision stays selected. |
| Fleet candidates and commitments | Unique equipment IDs, scoped date range, authorized equipment scope, dated order overlaps and relevant open mobilizations | Opaque plan and unit keys, known unit and class fit, commitments, readiness gates, applicable window and expected release evidence | A conflict can be represented as a permitted operational fact. Expose other customer/order detail only under approved access. One named unit covers at most one concurrent requirement unit. |
| Driver and site readiness | Role- and scope-permitted readiness evidence for the requested obligations | Gate outcome and opaque evidence ID. Include identifiers only when an approved operational rule requires them. | Exclude payroll, bank details, identity document and license numbers. Separate active status from proven readiness during the requested period. |
| Supplier options | Supplier sub-rental ID, approved relevance to the quote or order, checked dates, capacity and status | Permitted capacity, effective dates, availability confirmation, included obligations and attributable terms when approved | De-duplicate by source ID and verify overlap with any other representation of the same unit. Historical rates remain assumptions. |
| Commercial facts | Authorized quoted amounts, comparable cost components and approved current customer exposure | Decimal amount strings, currency, tax basis, coverage category, term or effective dates, evidence IDs | No supplier cost or customer exposure enters a caller-scoped evaluation without corresponding field authorization. |
| Source coverage | Per applicable projection, authorization, read success, supported grain, and observation time | Coverage state and named gaps, with scope and freshness | Separate complete, partial, stale and unavailable sources. Public output uses neutral unavailable language where detail itself would reveal restricted information. |

EL-C02 and EL-C03 add effective agreed terms, delivery and timesheet obligations, typed billing links, payments, credits and eligible costs under the decision rulebook. They require fresh source validation. They cannot infer historical contract terms from the latest mutable order.

## 2. Evidence model

| Field | Meaning |
| --- | --- |
| `evidenceId` | Opaque ID created per evaluation and resolved by .NET. The engine returns these IDs only. |
| Source locator retained by .NET | Source entity, stable record ID, field or calculation, period and observed source revision where available |
| `observedAt` | When the adapter observed the source fact. It differs from the service date or business effective date. |
| `kind` | Observed fact, derived value, scenario assumption, missing, stale, or source unavailable |
| `coverage` | Whether the projection covers the assessed obligation and window with adequate data |
| `effectiveWindow` | Optional authorized period to which the fact applies |
| `href` | Optional relative EasyLift route built by the API from an approved route table and authorized record. An aggregate or restricted source may have no link. |

Evidence text, links, amount visibility, counts and rank can all reveal scope. The API sends the engine a projection permitted for the caller and validates the returned reasons against that projection. A restricted field stays out of the payload. A dependent output is computed on an approved limited basis or omitted. Where narrower roles are allowed to see a derived fact, define that scope explicitly under EL-D09.

## 3. Read consistency and rule eligibility

- Filter on confirmed joins, record status, deletion and permitted business scope before projection. Use explicit provider-verified read queries and decimal-safe data.
- Bound the dataset by requirement scope, approved time windows and source limits. A limit reached or incomplete paginated read cannot establish complete coverage. Use an approved consistent read mode for related records where practical. When reads span different observation times, retain source observations and withhold any conclusion whose inputs conflict or are stale.
- Resolve normal time semantics in .NET only after EL-D01 and EL-D02 approval. Preserve both the requested dates and normalized boundaries. The engine evaluates normalized half-open intervals. Missing boundaries prevent verified date coverage.
- Treat draft, confirmed and cancelled obligations by source and decision. A source status or expected return by itself cannot establish fulfilment or billed coverage.
- Use runtime policy configuration only after owner approval. Missing policy is an explicit condition. The historical report formula and handler constants can inform parity checks for their supported use without becoming defaults for other contracts.
- No repository query is generated from a UI expression or from engine output. The evaluator consumes typed facts and emits an assessment. Re-evaluating a changed scenario requires a fresh scoped projection.
