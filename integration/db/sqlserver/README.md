# SQL Server scripts for the Intelligence reader (P01 R2-C) — prepared, NOT validated

**Status:** prepared for review by the authorized SQL Server environment owner. They have **not** been executed
by the developer, and **SQL Server compatibility of the P01 preview is not claimed** until they are run and the
preview is tested on a non-production SQL Server copy. Do not run them on a shared or production server without
explicit authorization.

| Script | Purpose | Changes the server? |
|---|---|---|
| `01_reader_user.sql` | Login + user `easylift_intel_reader`; `SELECT` on exactly `Quotations`, `QuotationLines`, `Equipment`, `RentalOrders`, `RentalOrderLines`, `Mobilizations`; explicit `DENY` of writes and DDL; no database roles | Yes (security objects only) |
| `02_readonly_proof.sql` | Denied-write proof as the reader (update, delete, insert, create table, unrelated table) inside always-rolled-back transactions; positive control on the 6 reads | No (all rolled back) |
| `03_effective_permissions.sql` | Effective permissions (`fn_my_permissions`) and role memberships of the reader (R2-D) | No |
| `04_snapshot_isolation.sql` | Shows, and (after authorization) enables, `ALLOW_SNAPSHOT_ISOLATION` needed by the one-snapshot read (R2-F) | Yes, only the commented step |
| `05_reader_grants_p02_step2.sql` | P02 EL-W02-02: column-level `SELECT` on `SubRentalOrders` and `EquipmentOwnershipShares` (no money, customer, notes or party names); same columns as the PostgreSQL script 06 | Yes (grants only) |

**Connection string (example, secrets via configuration only):**
`ConnectionStrings:IntelligenceReader = Server=<server>;Database=<db>;User Id=easylift_intel_reader;Password=<from secret store>;Encrypt=True;TrustServerCertificate=False;ApplicationIntent=ReadOnly`
The read store refuses the main ERP connection string and runs with `DatabaseSettings:Provider = SqlServer`.

**Date mapping:** EasyLift stores UTC timestamps in `datetime2` columns (no offset). The read store marks every
date it reads as UTC (`DateTime.SpecifyKind(..., Utc)`), the same as on PostgreSQL; the evaluator receives
`yyyy-MM-ddTHH:mm:ssZ`. Scenario dates are UAE calendar days converted to UTC boundaries (20:00Z the day before).
To be checked on SQL Server: that no column is `datetimeoffset` or stored in local time.

**Still to do with the environment owner:** run 01–03 on a non-production copy, attach the outputs, decide on 04,
then run the .NET intelligence tests against that copy (they currently use PostgreSQL).
