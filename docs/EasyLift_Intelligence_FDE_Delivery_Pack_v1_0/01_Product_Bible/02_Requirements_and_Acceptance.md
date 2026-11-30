# Product requirements and acceptance register

Product authority is the [Product Bible](01_Product_Bible.md). The [rulebook](../02_Feeder_Documents/04_Decision_Rulebook.md) owns interpretation. The [validation matrix](../07_Validation_and_Evidence/02_Acceptance_and_Regression_Matrix.md) owns test expectations.

| Requirement | Product behavior | Owner phase | Rule and acceptance |
| --- | --- | --- | --- |
| EL-FN01 Quotation context | Open the exact authorized revision, identify lines and establish verified or explicitly assumed service dates. | P01 | EL-R01, EL-R08 · EL-A01, EL-A02 |
| EL-FN02 Fulfilment comparison | Compare supported supply paths by unit, time, readiness and commitment. Show verified and conditional coverage and the unmet remainder. | P01 owned slice, P02 complete | EL-R02, EL-R03 · EL-A02 |
| EL-FN03 Commercial comparison | Show comparable authorized amounts, known-cost coverage, missing material inputs and separate customer exposure. | P02 | EL-R04, EL-R05 · EL-A03 |
| EL-FN04 Evidence and advisory output | Show reasons, conditions, permitted evidence and next step. Keep review inside existing authority. | P01 foundation, P02 full, P03 acceptance | EL-R07, EL-R08, EL-R09 · EL-A01, EL-A07 |
| EL-FN05 Performance reconciliation | Compare effective order terms with deployment, approved work and verified billing coverage. Distinguish alternate paths. | P04 | EL-R01, EL-R04, EL-R06 · EL-A03, EL-A04 |
| EL-FN06 Renewal | Assess a separate additional window using verified commitments, readiness and performance. | P05 | EL-R01–EL-R04, EL-R07 · EL-A03, EL-A05 |
| EL-FN07 Queue | Group actionable decisions after authorization and link the reviewer to the existing decision. | P06 | EL-R07–EL-R09 · EL-A06, EL-A07 |

| Acceptance | Evidence required | Default proof phase |
| --- | --- | --- |
| EL-A01 | Independently reproduce an approved real quotation decision. The reviewer explains a supported next action or the material confirmation needed. Engineering cases establish readiness first. | P03, EL-T27 |
| EL-A02 | Multi-unit request, partial coverage and a dated conflict. Show the affected obligation and safe status. | P02, EL-T07–EL-T09 |
| EL-A03 | Reproduce values on a common basis, preserve missing cost and real zero, and withhold unsupported rankings. Repeat for affected later surfaces. | P02, P04 and P05 |
| EL-A04 | Demonstrate verified alternate billing coverage and distinguish a draft, a reconciliation gap and a verified shortfall. | P04, EL-T28–EL-T29 |
| EL-A05 | Show an independent confirmed commitment that overlaps the proposed extension. Include available history and a supported next step. | P05, EL-T30 |
| EL-A06 | Group actionable items and open the correct authorized decision. Exclude a non-actionable order. | P06, EL-T31 |
| EL-A07 | Prove read-only, scoped access, failure, stale-data and regression behavior end to end. Verify affected paths in every enabled release. | P01–P06, with cumulative staging proof in P03 |
