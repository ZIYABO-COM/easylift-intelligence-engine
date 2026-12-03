# P01 — Step 2 review follow-ups R2-A and R2-B (2026-12-03)

Environment: local PostgreSQL 18 (developer laptop). Tools: pgAdmin and `psql` (text output used as evidence).

## R2-B — Unused grant removed

`EquipmentCategories` was granted to `easylift_intel_reader` but is not read (the category comes from `Equipment.CategoryId`).

```sql
REVOKE SELECT ON "EquipmentCategories" FROM easylift_intel_reader;   -- on easylift_intel_test only
```

Effective grants afterwards (`information_schema.role_table_grants`): **SELECT on 6 tables**: Equipment, Mobilizations, QuotationLines, Quotations, RentalOrderLines, RentalOrders.

All 51 .NET tests still pass after the revoke (read store, builder, preview service with the real evaluator). `integration/db/postgres/02_reader_role.sql` no longer grants `EquipmentCategories`.

## R2-A — Cross-database behaviour of the reader

### 1. Server-wide rights report (read-only query, no database changed)

```sql
SELECT datname,
       has_database_privilege('easylift_intel_reader', datname, 'CONNECT')   AS can_connect,
       has_database_privilege('easylift_intel_reader', datname, 'CREATE')    AS can_create_schema,
       has_database_privilege('easylift_intel_reader', datname, 'TEMPORARY') AS can_create_temp_tables
FROM pg_database WHERE NOT datistemplate ORDER BY datname;
```

Result: on all 12 databases of this local server, `can_connect = true`, `can_create_schema = false`, `can_create_temp_tables = true` (PostgreSQL defaults for PUBLIC).

### 2. Connect does not mean read (separate throwaway database)

A throwaway database `easylift_intel_scratch` was created for this test only, with one table `scratch_secret` owned by `postgres` (no grants). As `easylift_intel_reader` (psql):

```
     current_user      |     session_user
-----------------------+-----------------------
 easylift_intel_reader | easylift_intel_reader

ERROR:  permission denied for table scratch_secret

 can_select | is_superuser | table_rights | default_priv_rules
------------+--------------+--------------+--------------------
 f          | f            |              |                  0
```

### 3. Least-privilege option for an environment owner

```
--- owner: REVOKE CONNECT ON DATABASE easylift_intel_scratch FROM PUBLIC;
REVOKE
--- reader tries to connect:
psql: error: connection to server at "localhost" (::1), port 5432 failed: FATAL:  permission denied for database "easylift_intel_scratch"
DETAIL:  User does not have CONNECT privilege.
--- DROP DATABASE easylift_intel_scratch WITH (FORCE);
DROP DATABASE
```

## Conclusion

- The reader can open a connection to other databases on the same server (PUBLIC default), but it cannot read any table that was not granted to it, and it cannot create schemas. It can create temporary tables (session-only, PUBLIC default).
- For shared or production servers, the environment owner should decide on `REVOKE CONNECT, TEMPORARY ON DATABASE <db> FROM PUBLIC` for databases the reader must not reach (with explicit `GRANT CONNECT` to legitimate users), or on a dedicated server or instance. This was **not** applied to any existing database here; only the throwaway database was changed, and then deleted.
- Note: pgAdmin result grids can show a previous result after a failed or empty query; `psql` text output is used for this evidence.