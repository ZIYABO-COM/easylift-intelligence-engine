/* P01 R2-C / R2-D (SQL Server) - effective permissions of the reader. Read-only. FOR THE ENVIRONMENT OWNER.
   Expected: SELECT on the 6 tables only; no INSERT/UPDATE/DELETE/ALTER/EXECUTE anywhere; no role memberships. */
USE [EasyLiftDb];
GO
EXECUTE AS USER = N'easylift_intel_reader';
SELECT 'database' AS scope, permission_name FROM fn_my_permissions(NULL, 'DATABASE') ORDER BY permission_name;
SELECT t.name AS table_name, p.permission_name
FROM sys.tables t CROSS APPLY fn_my_permissions(QUOTENAME(SCHEMA_NAME(t.schema_id)) + '.' + QUOTENAME(t.name), 'OBJECT') p
WHERE p.subentity_name = '' ORDER BY t.name, p.permission_name;
REVERT;
SELECT r.name AS role_member_of FROM sys.database_role_members m
JOIN sys.database_principals r ON r.principal_id = m.role_principal_id
JOIN sys.database_principals u ON u.principal_id = m.member_principal_id
WHERE u.name = N'easylift_intel_reader';
GO
