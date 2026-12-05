-- P01 R2-D: what can the intelligence reader REALLY do in this database? Read-only checks.
-- Run as easylift_intel_reader (psql -U easylift_intel_reader -d <database> -f 05_effective_privileges.sql).
-- Expected for P01: not superuser, no role/db creation, no replication or RLS bypass, no role memberships,
-- default_transaction_read_only = on, SELECT on exactly the 6 intelligence tables, no write privilege anywhere.
\echo '--- 1. Role attributes'
SELECT rolname, rolsuper, rolcreaterole, rolcreatedb, rolreplication, rolbypassrls, rolinherit, rolcanlogin
FROM pg_roles WHERE rolname = current_user;
\echo '--- 2. Role memberships (expected: none)'
SELECT r.rolname AS member_of FROM pg_auth_members m JOIN pg_roles r ON r.oid = m.roleid
JOIN pg_roles u ON u.oid = m.member WHERE u.rolname = current_user;
\echo '--- 3. Session settings'
SELECT current_database() AS database, current_user AS login, current_setting('default_transaction_read_only') AS read_only_default;
\echo '--- 4. Tables the reader can read (expected: exactly the 6 intelligence tables)'
SELECT c.relname AS table_name FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p', 'v', 'm') AND has_table_privilege(current_user, c.oid, 'SELECT')
ORDER BY 1;
\echo '--- 4b. Column-level read access (P02: only the granted columns of SubRentalOrders and EquipmentOwnershipShares)'
SELECT table_name, string_agg(column_name, ', ' ORDER BY column_name) AS readable_columns
FROM information_schema.column_privileges
WHERE grantee = current_user AND privilege_type = 'SELECT'
  AND table_name NOT IN (SELECT c.relname FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                         WHERE n.nspname = 'public' AND has_table_privilege(current_user, c.oid, 'SELECT'))
GROUP BY table_name ORDER BY 1;
\echo '--- 5. Tables with ANY write privilege (expected: none)'
SELECT c.relname AS table_name,
       has_table_privilege(current_user, c.oid, 'INSERT') AS can_insert,
       has_table_privilege(current_user, c.oid, 'UPDATE') AS can_update,
       has_table_privilege(current_user, c.oid, 'DELETE') AS can_delete,
       has_table_privilege(current_user, c.oid, 'TRUNCATE') AS can_truncate
FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p')
  AND (has_table_privilege(current_user, c.oid, 'INSERT') OR has_table_privilege(current_user, c.oid, 'UPDATE')
    OR has_table_privilege(current_user, c.oid, 'DELETE') OR has_table_privilege(current_user, c.oid, 'TRUNCATE'))
ORDER BY 1;
\echo '--- 6. Schema and database level'
SELECT has_schema_privilege(current_user, 'public', 'CREATE') AS can_create_in_public,
       has_database_privilege(current_user, current_database(), 'CREATE') AS can_create_schema,
       has_database_privilege(current_user, current_database(), 'TEMP') AS can_create_temp_tables;
\echo '--- 7. Databases the reader can connect to (expected: only the intelligence database; others need REVOKE CONNECT ... FROM PUBLIC by the environment owner, see R2-A)'
SELECT datname FROM pg_database WHERE datallowconn AND has_database_privilege(current_user, datname, 'CONNECT') ORDER BY 1;
