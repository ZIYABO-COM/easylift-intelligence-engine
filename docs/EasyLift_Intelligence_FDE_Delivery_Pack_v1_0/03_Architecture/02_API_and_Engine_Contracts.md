# API and engine contracts

**Authority:** This design and [assessment-v1.schema.json](contracts/assessment-v1.schema.json) define the proposed EL-C01 message contract. The example messages are synthetic and executable against the schema. The [Decision Rulebook](../02_Feeder_Documents/04_Decision_Rulebook.md) remains authoritative for rule semantics.

## 1. Public and private endpoints

| Boundary | Proposed endpoint | Request and response | Owner |
| --- | --- | --- | --- |
| Browser to EasyLift API | `POST /api/intelligence/v1/quotations/{quotationId}/assessments:preview` | `quotation_assessment_request` → `assessment_result` or `problem` | EasyLift .NET API |
| EasyLift API to private evaluator | `POST /internal/v1/quotation-assessments:evaluate` | `evaluation_input` → `evaluation_result` or sanitized `problem` | Python engine on private ingress |

Both operations are bounded, synchronous, and side-effect-free for EasyLift business state. The request bodies carry read-only scenario and structured evaluation inputs. HTTP 200 returns a transient result and creates no assessment or scenario record. Fresh evaluation can produce different facts over time. Use the existing API client, whose base URL already includes the API prefix by default.

## 2. Public request

- The URL carries the quotation GUID. The body carries the expected revision and an optional scenario. The API checks that the requested record and revision match before assessing it and never silently switches revisions.
- A scenario contains a requested start date and exclusive end date. The UI translates the date entry using the approved local calendar and displays the period to the reviewer. The server checks range and applies the approved date and timezone policy. No supplier rate, custom price or field override is accepted in v1.
- With no scenario, use verified quote requirements and service dates when available. If the dates are missing, return an insufficient-evidence result that names the missing requirement. Quotation issuance and expiry are displayed separately.
- Initial release accepts one quotation per request. Retain the selected quote revision and provenance throughout the assessment.

## 3. Public result

| Element | Contract behavior |
| --- | --- |
| Anchor and timing | Exact quotation identity and revision, assessment time, applicable effective window and its source, and public evaluation state |
| Plans and coverage | Feasible, conditional, insufficient evidence, or infeasible. Authorized requirement labels connect each coverage row to the quote. Each plan identifies candidate segments with required, verified and conditional units. Missing requirement facts can leave plans empty. |
| Conditions | Structured codes, permitted display text, and authorized evidence links. A recommended verification step does not signal commercial approval. |
| Economics | Comparison state, permitted verified cost totals and missing components. Ranking is withheld when material evidence is missing. Currency and tax basis are part of each amount. |
| Customer exposure | Separate, permission-gated view of current and overdue exposure where the approved data scope supports it. Its availability has no bearing on operational feasibility. |
| Evidence | Scoped record facts and assumptions with opaque IDs and observation times. The API may include an effective period and an authorized EasyLift relative route. |
| Limitations and next action | Permitted gaps or conditions and the next existing-workflow action or verification, scoped to the facts the reviewer can see. |

Operational coverage is expressed by requirement and time segment. Verified and conditional quantities are separate and must total at most the requirement. In the UI, verified shortfall equals required minus verified. Conditional coverage remains separate within that shortfall. Unassigned remainder, if shown, equals required minus verified minus conditional. The source projection must not treat the same supply across concurrent requirements as multiple units.

## 4. Internal input and output

- .NET supplies a supported contract and rule version, a correlation ID, normalized service window where known, opaque requirement and supply keys, authorized coverage claims and gate facts, and a bounded evidence index. Send an assessment-time snapshot. Exclude user tokens, direct source URLs, arbitrary instructions and unscoped personal data.
- Each candidate plan lists the supply capacity, mapped requirement, applicability, known availability window, blocked windows, and applicable gate facts. The engine evaluates dates, eligibility, known versus conditional coverage, and simultaneous capacity. The same opaque supply key represents the same capacity within a plan, even when considered against multiple requirements.
- Projected cost components identify verified, assumed or missing terms. An approved policy and comparable authorized facts are needed to compare them. Customer exposure from a confirmed .NET projection is independent of the engine’s feasibility result.
- Python returns outcome, coverage segments, reason codes, evidence IDs, comparison state and amounts it can derive under approved policy, and an allowed next-action code. It cannot return browser URLs, raw identifiers, or unrestricted narrative. .NET resolves evidence and templates user-facing text. If facts or approval are insufficient, return the supported subset and a limitation.
- Version contracts with an explicit `schemaVersion`. .NET controls the approved `ruleVersion` and verifies the evaluator echoes it. Evaluator versions must resolve to an approved installed rule and policy bundle. A null economic policy version disables definitive economic ranking. Reject unexpected versions, keys, reason codes, unknown evidence IDs, wrong anchors, out-of-window intervals, or inconsistent totals. Version changes must update both boundaries, examples and contract tests.

JSON Schema validates message shape. Cross-record conditions also require code checks. These include unique keys, evidence membership, legal state transitions, start before end, time window containment, source freshness and totals. Use decimal arithmetic and preserve the source amount basis. Use UTC for observation timestamps and retain approved business-calendar boundaries. Reject responses outside the authorized source scope.

## 5. Status and failure semantics

| Outcome | HTTP | API behavior |
| --- | --- | --- |
| Successfully evaluated, including conditional, infeasible or insufficient evidence | 200 | Return the authorized result. Source limitations remain explicit. |
| Malformed request, incompatible schema version or date input outside limits | 400 | Return a typed problem and safe validation guidance. |
| Unauthenticated | 401 | Use the EasyLift authentication flow. |
| Intelligence permission absent, or anchor unavailable within scope | 403 or 404 | Use 403 for denied feature access and 404 for missing or out-of-scope anchor under an approved non-disclosing policy. |
| Expected revision mismatch on an authorized anchor | 409 | Ask the reviewer to reload the exact quote and review changes. |
| Request throttled | 429 | Give retry guidance. |
| Private evaluator, required source read or contract validation fails with no useful partial result | 503 | Show temporarily unavailable and preserve existing EasyLift use. Suppress raw downstream errors. |

A missing business fact after successful reads is a 200 assessment state. A dependency failure may support a 200 partial evaluation only if approved isolation rules allow unaffected conclusions and the UI can identify their limits. Return 503 when there is no defensible assessment. Apply private/no-store response handling.

## 6. Future capability contracts

Order performance, extension and portfolio views will use the same evidence and outcome conventions. They need their own typed anchors, projections and messages when scheduled. This contract specifies v1 quotation messages. Order and queue work cannot use an untyped catch-all payload.

The [worked business case](../02_Feeder_Documents/06_Business_Scenarios_and_Oracles.md) and [validation matrix](../07_Validation_and_Evidence/02_Acceptance_and_Regression_Matrix.md) define the positive and negative behaviors. Schema validity is one part of the gate.
