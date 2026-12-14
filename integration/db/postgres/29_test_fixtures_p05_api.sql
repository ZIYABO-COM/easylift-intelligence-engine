-- =====================================================================================
-- EasyLift Intelligence - P05 Step 5 (EL-W05-05) API test roles and users. SYNTHETIC TEST DATA ONLY.
-- Run ONLY on the disposable database easylift_intel_test, AFTER p05_host_lines.ps1 and an API restart (so the
-- permission Intelligence.OrderExtension.View exists in the catalog). Data rows come from 28_test_fixtures_p05_extension.sql.
-- Three TEST ROLES + USERS for the endpoint authorization checks (no existing role is changed). Passwords are copied
-- from the existing test user tst.viewer (same test password; no secret in this file):
--   tst.extonly   : Intelligence.OrderExtension.View only                                   -> preview 404 (scope rule)
--   tst.extnarrow : Sales.RentalOrders.View + Intelligence.OrderExtension.View              -> preview 200, level A only
--   tst.extbroad  : the two above + Intelligence.OrderPerformance.View + Operations.Equipment.View
--                   + Purchase.SubRentalOrders.View                                          -> 200 with history, links, supplier cover
-- The P04 user tst.orderonly (Sales.RentalOrders.View only) is reused for the 403 check.
-- Rerunnable: roles, permissions and users are inserted only when missing. IDs f5a / f5b (no clash with 73 / 74 of P04).
-- =====================================================================================
DO $$
BEGIN
  IF current_database() <> 'easylift_intel_test' THEN
    RAISE EXCEPTION 'STOP: this script may only run on easylift_intel_test (current: %)', current_database();
  END IF;
  IF NOT EXISTS (SELECT 1 FROM "Users" WHERE "Email" = 'tst.viewer@easylift.local') THEN
    RAISE EXCEPTION 'STOP: test user tst.viewer@easylift.local not found';
  END IF;
END $$;

BEGIN;

INSERT INTO "Roles" ("Id", "CreatedDate", "IsDeleted", "IsSystemRole", "Name")
SELECT v.id::uuid, now(), false, false, v.name
FROM (VALUES ('f5a00000-0000-4000-8000-000000000001', 'TST Extension only (no order view)'),
             ('f5a00000-0000-4000-8000-000000000002', 'TST Extension (narrow)'),
             ('f5a00000-0000-4000-8000-000000000003', 'TST Extension (broad, no admin)')) AS v(id, name)
WHERE NOT EXISTS (SELECT 1 FROM "Roles" r WHERE r."Id" = v.id::uuid);

INSERT INTO "RolePermissions" ("Id", "CreatedDate", "IsDeleted", "Permission", "RoleId")
SELECT v.id::uuid, now(), false, v.perm, v.role::uuid
FROM (VALUES ('f5a00000-0000-4000-8000-000000000011', 'Intelligence.OrderExtension.View',   'f5a00000-0000-4000-8000-000000000001'),
             ('f5a00000-0000-4000-8000-000000000021', 'Sales.RentalOrders.View',            'f5a00000-0000-4000-8000-000000000002'),
             ('f5a00000-0000-4000-8000-000000000022', 'Intelligence.OrderExtension.View',   'f5a00000-0000-4000-8000-000000000002'),
             ('f5a00000-0000-4000-8000-000000000031', 'Sales.RentalOrders.View',            'f5a00000-0000-4000-8000-000000000003'),
             ('f5a00000-0000-4000-8000-000000000032', 'Intelligence.OrderExtension.View',   'f5a00000-0000-4000-8000-000000000003'),
             ('f5a00000-0000-4000-8000-000000000033', 'Intelligence.OrderPerformance.View', 'f5a00000-0000-4000-8000-000000000003'),
             ('f5a00000-0000-4000-8000-000000000034', 'Operations.Equipment.View',          'f5a00000-0000-4000-8000-000000000003'),
             ('f5a00000-0000-4000-8000-000000000035', 'Purchase.SubRentalOrders.View',      'f5a00000-0000-4000-8000-000000000003')) AS v(id, perm, role)
WHERE NOT EXISTS (SELECT 1 FROM "RolePermissions" p WHERE p."Id" = v.id::uuid);

INSERT INTO "Users" ("Id", "CreatedDate", "Email", "FullName", "IsActive", "IsDeleted", "PasswordHash", "RoleId")
SELECT v.id::uuid, now(), v.email, v.name, true, false,
       (SELECT "PasswordHash" FROM "Users" WHERE "Email" = 'tst.viewer@easylift.local'), v.role::uuid
FROM (VALUES ('f5b00000-0000-4000-8000-000000000001', 'tst.extonly@easylift.local',   'TST Extension Only',   'f5a00000-0000-4000-8000-000000000001'),
             ('f5b00000-0000-4000-8000-000000000002', 'tst.extnarrow@easylift.local', 'TST Extension Narrow', 'f5a00000-0000-4000-8000-000000000002'),
             ('f5b00000-0000-4000-8000-000000000003', 'tst.extbroad@easylift.local',  'TST Extension Broad',  'f5a00000-0000-4000-8000-000000000003')) AS v(id, email, name, role)
WHERE NOT EXISTS (SELECT 1 FROM "Users" u WHERE u."Id" = v.id::uuid);

COMMIT;

-- Check: three TST Extension roles with exactly the permissions listed above, and three users.
SELECT r."Name" AS role, string_agg(p."Permission", ', ' ORDER BY p."Permission") AS permissions
FROM "Roles" r JOIN "RolePermissions" p ON p."RoleId" = r."Id" AND NOT p."IsDeleted"
WHERE r."Id"::text LIKE 'f5a00000-%'
GROUP BY r."Name" ORDER BY r."Name";
SELECT "Email" FROM "Users" WHERE "Id"::text LIKE 'f5b00000-%' ORDER BY "Email";
