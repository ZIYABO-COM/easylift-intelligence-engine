# P02 — Technical Gap Register

Technical defects, implementation gaps and access authorizations for P02. Business clarifications and pending customer policy decisions are **not** kept here; they are in `docs/Customer_Validation_Queue/`.

| ID | Gap | Planned resolution | Work item | Status |
|---|---|---|---|---|
| G-P02-01 | Reader access for investor and supplier projections | Exact tables and columns verified from the read queries; column-level `SELECT` for `SubRentalOrders` and `EquipmentOwnershipShares` (plus `Equipment` columns already granted); dedicated `easylift_intel_reader` kept; test-environment owner authorization recorded; read-only proof and effective-privilege check repeated; disposable database only | EL-W02-02 | **Open** (authorized in principle by the Step 1 review) |
| G-P02-02 | Reader access for finance records (invoices, receipts, credits, supplier bills) | Introduced at EL-W02-04 after access authorization; column-level; same proofs | EL-W02-04 | Open |
| G-P02-03 | Driver and certificate readiness access | Only approved readiness columns (no licence numbers, payroll, identity data) | EL-W02-03 | Open |
| G-P02-04 | `customerExposure` exists in the v1 schema but is not implemented in the P01 .NET and React DTOs | Typed mapping, validation, serialization and UI handling, keeping contract compatibility; never a verified zero for missing or unauthorized data | EL-W02-04 / EL-W02-05 | Open |
| G-P02-05 | Supplier capacity could be double-counted across supplier equipment records, sub-rental orders, and quotation / order links | Count each sub-rental once (by ID) across all links; a `SourceType = Supplier` equipment record is never extra capacity unless its identity is verified as a different physical unit; test EL-T08 | EL-W02-02 / EL-W02-03 | Open |
| G-P02-06 | Field scope must be applied before evaluator input and derived results (counts, ranking, order, reasons, links) | Caller-scoped projection; restricted facts removed before evaluation; differential narrow/broad role tests (EL-T14) | EL-W02-02 → EL-W02-05 | Open |
| G-P02-07 | Missing or unauthorized financial information must never appear as a verified zero | `missing` / `unavailable` states end to end; validator and UI tests | EL-W02-04 | Open |
| G-P02-08 | Step 1 post had a `PUT_HASH_HERE` placeholder for the Repomix SHA-256 | Post edited with the actual hash | — | Open → close when edited |
| F-P02-01 | ERP finding (reported, not changed): ERP read endpoints for invoices, sub-rentals, customer outstanding, investors and credit notes are mapped to `"*"` | Intelligence applies its own field scope; ERP owner concern | — | Reported |
