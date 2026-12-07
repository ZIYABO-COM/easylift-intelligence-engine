-- P02 Step 6 (Step 5 review §5A): test role + user on the DISPOSABLE database easylift_intel_test ONLY.
-- Purpose: a direct-API negative test for the preview endpoint with a caller who HAS Sales.Quotations.View but NOT
-- Intelligence.QuotationPreview.View. A separate TST role is created so no existing role is changed.
-- The user's password hash is copied from the existing test user tst.viewer (same test password; no secret in this file).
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
SELECT '71000000-0000-4000-8000-000000000001', now(), false, false, 'TST Quote Only (no Intelligence)'
WHERE NOT EXISTS (SELECT 1 FROM "Roles" WHERE "Id" = '71000000-0000-4000-8000-000000000001');

INSERT INTO "RolePermissions" ("Id", "CreatedDate", "IsDeleted", "Permission", "RoleId")
SELECT '71000000-0000-4000-8000-000000000002', now(), false, 'Sales.Quotations.View', '71000000-0000-4000-8000-000000000001'
WHERE NOT EXISTS (SELECT 1 FROM "RolePermissions" WHERE "Id" = '71000000-0000-4000-8000-000000000002');

INSERT INTO "Users" ("Id", "CreatedDate", "Email", "FullName", "IsActive", "IsDeleted", "PasswordHash", "RoleId")
SELECT '72000000-0000-4000-8000-000000000001', now(), 'tst.quoteonly@easylift.local', 'TST Quote Only', true, false,
       (SELECT "PasswordHash" FROM "Users" WHERE "Email" = 'tst.viewer@easylift.local'),
       '71000000-0000-4000-8000-000000000001'
WHERE NOT EXISTS (SELECT 1 FROM "Users" WHERE "Id" = '72000000-0000-4000-8000-000000000001');

COMMIT;

-- Check: the role has exactly one permission, and it is NOT the Intelligence permission.
SELECT r."Name" AS role, string_agg(p."Permission", ', ') AS permissions, count(*) AS permission_count
FROM "Roles" r JOIN "RolePermissions" p ON p."RoleId" = r."Id" AND NOT p."IsDeleted"
WHERE r."Id" IN ('71000000-0000-4000-8000-000000000001')
   OR r."Id" = (SELECT "RoleId" FROM "Users" WHERE "Email" = 'tst.viewer@easylift.local')
GROUP BY r."Name" ORDER BY r."Name";
