# Discovery and Decision Register

These are open decisions identified while reconciling the Product Bible with the supplied EasyLift source. Named functions are proposed review owners. They do not indicate individual assignment or completed approval.

| ID | Proposed reviewing function | Decision or live evidence required | Interim behavior | Affects |
| --- | --- | --- | --- | --- |
| EL-D01 | Commercial and Operations | Confirm authoritative requested rental dates, equipment requirement mapping, site semantics and how the agreed quotation revision is identified | Permit a labeled scenario with explicit inputs. Mark unresolved required facts before any definitive decision. | EL-C01, EL-C02 |
| EL-D02 | Operations | Confirm timezone, inclusive date semantics, same-day turnaround, buffers, provisional holds, open-ended bookings, and what counts as evidenced release | Show verified commitments and missing boundaries. Withhold a positive readiness result where the policy could change coverage. | EL-C01, EL-C03 |
| EL-D03 | Operations and site owner | Confirm rules for certification, maintenance windows, class fit, shifts, driver readiness and site access, including applicable CICPA requirements | Show applicable facts and unresolved prerequisites. Restrict workforce details to approved views. | EL-C01, EL-C02, EL-C03 |
| EL-D04 | Procurement and Finance | Confirm acceptable evidence of current supplier commitment, capacity and rate expiry, and classification for Supplier fleet records, Sponsor, COSponsor and Muroor | Keep draft, historic and unmapped supply visible as candidates for verification. Prevent double counting. | EL-C01, EL-C03 |
| EL-D05 | Finance | Confirm currency, tax treatment, conversion rules, cost attribution, payable or ownership terms, and what estimated contribution can include | Show source amounts or known-cost subtotal when supported. Withhold rankings or profit measures if material facts or policy are missing. | EL-C01, EL-C02, EL-C03 |
| EL-D06 | Finance | Approve outstanding and overdue scope, due-date clock, credits and unapplied payments, and escalation policy | Use permitted reconciled facts where available. Credit advice depends on an approved policy. | EL-C01, EL-C03 |
| EL-D07 | Finance and Commercial | Confirm billing paths, evidence of alternate coverage, service-period allocation, applicable rates and deductions, and what constitutes a billing gap | Show billing stage and reconciliation required where expected coverage is unresolved. Quantify verified gaps only. | EL-C02, EL-C03 |
| EL-D08 | Commercial and Operations | Establish how historical terms and extensions are evidenced and who confirms a revised plan | Separate current known terms from proposed extension assumptions. Mark unsupported historical comparisons. | EL-C02, EL-C03 |
| EL-D09 | Product owner and EasyLift access owner | Approve role-to-record and field scope, restricted derived outputs, and authorized source link behavior | Deny or omit affected access when authorization cannot be demonstrated. | All, EL-A07 |
| EL-D10 | Product owner and EasyLift repository owner | Confirm paired branch and commit identifiers, runtime source access, deleted and status filters, data quality and scope, and approved business acceptance samples | Treat the supplied Phase 6 exports as repository evidence. Keep runtime and acceptance status pending. | All |

## Record each decision

Capture the decision ID, accountable reviewer, outcome, effective date, evidence or source references, affected rules, and any necessary change to the acceptance scenarios. Distinguish owner policy approval, source verification, and live-environment verification. Update the relevant feeder when a decision changes business behavior.

## Discovery inputs and design handoff

- Design the native quotation entry point first, with rental order and review queue surfaces aligned to the same domain semantics.
- Keep source read access, server-side authorization, deterministic evaluation, and ERP transactional authority separate in the design.
- Specify how required joins, decision states, data freshness and source failures are represented in contracts. Preserve the same rule and evidence identities.
- Carry the unresolved decisions into design with the interim behaviors above. Resolve the applicable production gates before enabling policy-dependent outcomes. Prepare real quotation validation after the first capability is implemented.

## Non-code evidence to confirm

| Input | Current evidence | Owner and use |
| --- | --- | --- |
| Current business workflow and friction | Supplied EasyLift context and source paths | Commercial and Operations confirm actual steps, delays and exception ownership. |
| Manual Excel sheets, paper forms, reports and print formats | Existing code and reports provide source context. Representative business artifacts remain pending. | Business owner supplies sanitized examples if they determine a rule or acceptance case. |
| Actual UI screens and branding guidance | Native route and component anchors in Client Repomix | P00 identifies approved capture route. P01 and later collect implementation UI evidence. Native branding remains the design baseline. |
| Roles and access | Source role names and proposed visibility in feeder | Access owner verifies effective scope in the approved environment. |
| Deployment and live acceptance | Supplied source and proposed integration only | Environment owner confirms provider, reader and private identity. Product owner approves real quotation in P03. |

Use the [source and method register](../08_Reference_Baseline/00_Source_and_Method_Register.md) for the input provenance and the [workbook](EasyLift_Detailed_Execution_Workbook.xlsx) for actual decision status.
