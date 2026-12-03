# P01 Step 2 - Read-only database access evidence (EL-T16)

- **Date:** 2026-12-02 (IST)
- **Server:** local PostgreSQL 18 (developer laptop)
- **Database:** `easylift_intel_test`, a disposable test database. Schema created by the private test clone's EF Core migrations (ERP reference `273a07b`). Data is synthetic only (`TST` prefix). The original EasyLift databases were not used or changed.
- **Reader role:** `easylift_intel_reader` (password not recorded)
- **Scripts:** `integration/db/postgres/01_test_fixtures.sql`, `02_reader_role.sql`, `03_readonly_proof.sql`

## 1. Test data loaded (01_test_fixtures.sql)

| Table | Rows |
|---|---|
| Customers | 1 |
| EquipmentCategories | 1 |
| Equipment | 7 |
| Quotations | 5 |
| QuotationLines | 6 |
| RentalOrders | 3 |
| RentalOrderLines | 3 |
| Mobilizations | 1 |

## 2. Grants for the reader (02_reader_role.sql)

SELECT only, on exactly 7 tables: Equipment, EquipmentCategories, Mobilizations, QuotationLines, Quotations, RentalOrderLines, RentalOrders. No other table privileges.

## 3. Proof run 1 - both locks on (03_readonly_proof.sql)

Session: `easylift_intel_reader | easylift_intel_test | read_only = on`

```
A. READ Equipment: OK (7 rows)
B. READ Customers: REFUSED (good) - permission denied for table Customers
C. INSERT: REFUSED (good) - cannot execute INSERT in a read-only transaction
D. UPDATE: REFUSED (good) - cannot execute UPDATE in a read-only transaction
E. DELETE: REFUSED (good) - cannot execute DELETE in a read-only transaction
F. CREATE TABLE: REFUSED (good) - cannot execute CREATE TABLE in a read-only transaction
```

## 4. Proof run 2 - read-only mode switched off for the session only

Session: `easylift_intel_reader | easylift_intel_test | read_only = off`

```
A. READ Equipment: OK (7 rows)
B. READ Customers: REFUSED (good) - permission denied for table Customers
C. INSERT: REFUSED (good) - permission denied for table EquipmentCategories
D. UPDATE: REFUSED (good) - permission denied for table Quotations
E. DELETE: REFUSED (good) - permission denied for table Mobilizations
F. CREATE TABLE: REFUSED (good) - permission denied for schema public
```

## Result

**EL-T16 PASSED (PostgreSQL).** The reader can read the 7 intelligence tables and nothing else. Writes and DDL are refused by two independent layers: (1) the GRANT list, which is the real control, and (2) the role's read-only default, which is a safety net only, because a session can switch it off itself.

## Limitations

- Run manually in pgAdmin; not automated yet.
- PostgreSQL roles are server-wide. On this local server PUBLIC keeps the default CONNECT right on other databases, so the reader could open a connection to them, but it has no table grants there (not tested in this step). For shared or real servers, the owner should decide on `REVOKE CONNECT ... FROM PUBLIC` or a dedicated server.
- SQL Server equivalent not done yet (the lead uses SQL Server). Pending.