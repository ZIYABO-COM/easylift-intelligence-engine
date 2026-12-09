-- =====================================================================================
-- EasyLift Intelligence - P04 Step 5 (EL-W04-05) API test fixtures. SYNTHETIC TEST DATA ONLY.
-- Run ONLY on the disposable database easylift_intel_test, AFTER p04_host_lines.ps1 and an API restart (so the
-- permission Intelligence.OrderPerformance.View exists in the catalog).
-- A. Two ORDERS IN THE PAST (October 2026), so the live API (today's date) can show finished months:
--      TP4-RO-50: S09 shape -> covered_alternate (linked mobilization, approved timesheet, confirmed order invoice
--                 with an unaltered copy of the line)
--      TP4-RO-51: S10b shape -> verified_gap (same facts, no invoice)
--    Own customer, category, units and ID prefixes (5x...), so fixtures 19 and the P01 / P02 data are not affected.
-- B. Three TEST ROLES + USERS for the endpoint authorization checks (no existing role is changed). Passwords are
--    copied from the existing test user tst.viewer (same test password; no secret in this file):
--      tst.orderonly : Sales.RentalOrders.View only                      -> preview 403
--      tst.orderperf : Sales.RentalOrders.View + Intelligence.OrderPerformance.View -> preview 200 (narrow)
--      tst.perfonly  : Intelligence.OrderPerformance.View only           -> preview 404 (P01 scope rule)
-- Rerunnable: deletes its own data rows first; roles and users are inserted only when missing.
-- Enums: RentalOrderStatus Active=4; RateBasis Monthly=2; MobilizationStatus Demobilized=1; TimesheetStatus Approved=2;
--        InvoiceSourceType RentalOrder=2; InvoiceStatus Confirmed=1; Equipment SourceType Own=0.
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

DELETE FROM "InvoiceLines"     WHERE "Id"::text LIKE '58000000-%';
DELETE FROM "Invoices"         WHERE "Id"::text LIKE '57000000-%';
DELETE FROM "TimesheetLines"   WHERE "Id"::text LIKE '56a00000-%';
DELETE FROM "Timesheets"       WHERE "Id"::text LIKE '56000000-%';
DELETE FROM "Mobilizations"    WHERE "Id"::text LIKE '55000000-%';
DELETE FROM "RentalOrderLines" WHERE "Id"::text LIKE '54000000-%';
DELETE FROM "RentalOrders"     WHERE "Id"::text LIKE '53000000-%';
DELETE FROM "Equipment"        WHERE "Id"::text LIKE '52000000-%';
DELETE FROM "EquipmentCategories" WHERE "Id" = '52ca0000-0000-4000-8000-000000000001';
DELETE FROM "Customers"        WHERE "Id"::text LIKE '51000000-%';

INSERT INTO "Customers" ("Id","CreatedDate","CustomerType","IsActive","IsDeleted","Name") VALUES
('51000000-0000-4000-8000-000000000001','2026-09-01 00:00:00+00',0,true,false,'TSTP04 API customer');

INSERT INTO "EquipmentCategories" ("Id","CreatedDate","IsActive","IsDeleted","Name") VALUES
('52ca0000-0000-4000-8000-000000000001','2026-09-01 00:00:00+00',true,false,'TSTP04 API category (order performance only)');

INSERT INTO "Equipment" ("Id","CreatedDate","EquipmentCode","IsActive","IsDeleted","Name","OwnershipType","SourceType","Status","CategoryId") VALUES
('52000000-0000-4000-8000-000000000050','2026-09-01 00:00:00+00','TP4-U50',true,false,'TP4 unit 50',0,0,0,'52ca0000-0000-4000-8000-000000000001'),
('52000000-0000-4000-8000-000000000051','2026-09-01 00:00:00+00','TP4-U51',true,false,'TP4 unit 51',0,0,0,'52ca0000-0000-4000-8000-000000000001');

INSERT INTO "RentalOrders" ("Id","CreatedDate","CustomerId","GrandTotal","InstallationRequired","IsDeleted","OrderNumber","RateBasis","Status","SubTotal","TaxAmount","TotalDiscount","RentalStartDate","RentalEndDate","PlannedReturnDate") VALUES
('53000000-0000-4000-8000-000000000050','2026-09-20 00:00:00+00','51000000-0000-4000-8000-000000000001',0,false,false,'TP4-RO-50',2,4,0,0,0,'2026-10-01 00:00:00+00','2026-10-31 00:00:00+00','2026-10-31 00:00:00+00'),
('53000000-0000-4000-8000-000000000051','2026-09-20 00:00:00+00','51000000-0000-4000-8000-000000000001',0,false,false,'TP4-RO-51',2,4,0,0,0,'2026-10-01 00:00:00+00','2026-10-31 00:00:00+00','2026-10-31 00:00:00+00');

INSERT INTO "RentalOrderLines" ("Id","CreatedDate","Description","DiscountAmount","IsDeleted","LineTotal","Quantity","RentalOrderId","SortOrder","TaxPercent","UnitRate","EquipmentId") VALUES
('54000000-0000-4000-8000-000000000050','2026-09-20 00:00:00+00','TP4 API monthly unit line',0,false,35000,1,'53000000-0000-4000-8000-000000000050',1,5,35000,'52000000-0000-4000-8000-000000000050'),
('54000000-0000-4000-8000-000000000051','2026-09-20 00:00:00+00','TP4 API monthly unit line',0,false,36000,1,'53000000-0000-4000-8000-000000000051',1,5,36000,'52000000-0000-4000-8000-000000000051');

INSERT INTO "Mobilizations" ("Id","CreatedDate","EquipmentId","IsDeleted","IsDriverRequired","MobilizationDate","DemobilizationDate","Status","CustomerId","RentalOrderId","Remarks") VALUES
('55000000-0000-4000-8000-000000000050','2026-09-20 00:00:00+00','52000000-0000-4000-8000-000000000050',false,false,'2026-10-01 00:00:00+00','2026-11-01 00:00:00+00',1,'51000000-0000-4000-8000-000000000001','53000000-0000-4000-8000-000000000050','TP4 API covered'),
('55000000-0000-4000-8000-000000000051','2026-09-20 00:00:00+00','52000000-0000-4000-8000-000000000051',false,false,'2026-10-01 00:00:00+00','2026-11-01 00:00:00+00',1,'51000000-0000-4000-8000-000000000001','53000000-0000-4000-8000-000000000051','TP4 API verified gap');

INSERT INTO "Timesheets" ("Id","CreatedDate","IsDeleted","MobilizationId","PeriodMonth","PeriodYear","Status") VALUES
('56000000-0000-4000-8000-000000000050','2026-11-02 00:00:00+00',false,'55000000-0000-4000-8000-000000000050',10,2026,2),
('56000000-0000-4000-8000-000000000051','2026-11-02 00:00:00+00',false,'55000000-0000-4000-8000-000000000051',10,2026,2);

INSERT INTO "TimesheetLines" ("Id","CreatedDate","IsDeleted","TimesheetId","WorkDate","HoursWorked","DeductionHours") VALUES
('56a00000-0000-4000-8000-000000000050','2026-11-02 00:00:00+00',false,'56000000-0000-4000-8000-000000000050','2026-10-05 00:00:00+00',10,0),
('56a00000-0000-4000-8000-000000000051','2026-11-02 00:00:00+00',false,'56000000-0000-4000-8000-000000000051','2026-10-05 00:00:00+00',10,0);

INSERT INTO "Invoices" ("Id","CreatedDate","CustomerId","GrandTotal","InvoiceDate","InvoiceNumber","IsDeleted","SourceType","Status","SubTotal","TaxAmount","DueDate","SourceId","RentalStartDate","RentalEndDate") VALUES
('57000000-0000-4000-8000-000000000050','2026-11-01 00:00:00+00','51000000-0000-4000-8000-000000000001',36750,'2026-11-01 00:00:00+00','TP4-INV-50',false,2,1,35000,1750,'2026-12-01 00:00:00+00','53000000-0000-4000-8000-000000000050','2026-10-01 00:00:00+00','2026-10-31 00:00:00+00');

INSERT INTO "InvoiceLines" ("Id","CreatedDate","IsDeleted","InvoiceId","SortOrder","Description","Quantity","UnitRate","TaxPercent","LineTotal") VALUES
('58000000-0000-4000-8000-000000000050','2026-11-01 00:00:00+00',false,'57000000-0000-4000-8000-000000000050',1,'TP4 API monthly unit line',1,35000,5,35000);

-- Roles and users (only when missing)
INSERT INTO "Roles" ("Id", "CreatedDate", "IsDeleted", "IsSystemRole", "Name")
SELECT v.id::uuid, now(), false, false, v.name
FROM (VALUES ('73000000-0000-4000-8000-000000000001', 'TST Order Only (no Intelligence)'),
             ('73000000-0000-4000-8000-000000000002', 'TST Order Performance (narrow)'),
             ('73000000-0000-4000-8000-000000000003', 'TST Order Performance only (no order view)')) AS v(id, name)
WHERE NOT EXISTS (SELECT 1 FROM "Roles" r WHERE r."Id" = v.id::uuid);

INSERT INTO "RolePermissions" ("Id", "CreatedDate", "IsDeleted", "Permission", "RoleId")
SELECT v.id::uuid, now(), false, v.perm, v.role::uuid
FROM (VALUES ('73000000-0000-4000-8000-000000000011', 'Sales.RentalOrders.View',            '73000000-0000-4000-8000-000000000001'),
             ('73000000-0000-4000-8000-000000000021', 'Sales.RentalOrders.View',            '73000000-0000-4000-8000-000000000002'),
             ('73000000-0000-4000-8000-000000000022', 'Intelligence.OrderPerformance.View', '73000000-0000-4000-8000-000000000002'),
             ('73000000-0000-4000-8000-000000000031', 'Intelligence.OrderPerformance.View', '73000000-0000-4000-8000-000000000003')) AS v(id, perm, role)
WHERE NOT EXISTS (SELECT 1 FROM "RolePermissions" p WHERE p."Id" = v.id::uuid);

INSERT INTO "Users" ("Id", "CreatedDate", "Email", "FullName", "IsActive", "IsDeleted", "PasswordHash", "RoleId")
SELECT v.id::uuid, now(), v.email, v.name, true, false,
       (SELECT "PasswordHash" FROM "Users" WHERE "Email" = 'tst.viewer@easylift.local'), v.role::uuid
FROM (VALUES ('74000000-0000-4000-8000-000000000001', 'tst.orderonly@easylift.local', 'TST Order Only',        '73000000-0000-4000-8000-000000000001'),
             ('74000000-0000-4000-8000-000000000002', 'tst.orderperf@easylift.local', 'TST Order Performance', '73000000-0000-4000-8000-000000000002'),
             ('74000000-0000-4000-8000-000000000003', 'tst.perfonly@easylift.local',  'TST Performance Only',  '73000000-0000-4000-8000-000000000003')) AS v(id, email, name, role)
WHERE NOT EXISTS (SELECT 1 FROM "Users" u WHERE u."Id" = v.id::uuid);

COMMIT;

-- Check: expected orders 2, lines 2, mobilizations 2, timesheets 2, invoices 1, invoice lines 1; three TST roles with
-- exactly the permissions listed above.
SELECT 'RentalOrders' AS t, count(*) FROM "RentalOrders" WHERE "Id"::text LIKE '53000000-%'
UNION ALL SELECT 'RentalOrderLines', count(*) FROM "RentalOrderLines" WHERE "Id"::text LIKE '54000000-%'
UNION ALL SELECT 'Mobilizations', count(*) FROM "Mobilizations" WHERE "Id"::text LIKE '55000000-%'
UNION ALL SELECT 'Timesheets', count(*) FROM "Timesheets" WHERE "Id"::text LIKE '56000000-%'
UNION ALL SELECT 'Invoices', count(*) FROM "Invoices" WHERE "Id"::text LIKE '57000000-%'
UNION ALL SELECT 'InvoiceLines', count(*) FROM "InvoiceLines" WHERE "Id"::text LIKE '58000000-%';

SELECT r."Name" AS role, string_agg(p."Permission", ', ' ORDER BY p."Permission") AS permissions
FROM "Roles" r JOIN "RolePermissions" p ON p."RoleId" = r."Id" AND NOT p."IsDeleted"
WHERE r."Id"::text LIKE '73000000-%'
GROUP BY r."Name" ORDER BY r."Name";
