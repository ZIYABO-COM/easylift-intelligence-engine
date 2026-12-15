-- =====================================================================================
-- EasyLift Intelligence - P06 Steps 3 - 5 (EL-W06-03 ... 05) portfolio-queue fixtures. SYNTHETIC TEST DATA ONLY.
-- Run ONLY on the disposable database easylift_intel_test, AFTER 30_reader_grants_p06_queue.sql, p06_host_lines.ps1
-- and an API restart (so Intelligence.PortfolioQueue.View exists in the catalog). Valid for a run until 31 Dec 2026
-- (Valid Until of the TP6 open quotations).
-- A. QUOTATIONS (the real ERP path: no service dates, contract §2.3), one line each, existing TST customer:
--      TP6-QT-01 rev 0 Sent,     Valid Until 31 Dec 2026 -> candidate (dates_unverified / Sales, basis valid_until)
--      TP6-QT-02 rev 0 Converted                        -> not a candidate (S01)
--      TP6-QT-03 rev 0 Revised + TP6-QT-03-R1 rev 1 Sent -> only rev 1 (S01, superseded revision)
--      TP6-QT-05 rev 0 Sent    + TP6-QT-05-R1 rev 1 Sent -> only rev 1 (latest revision of the chain)
--      (QuotationNumber is unique in the ERP, so a revision has its own number; the chain is OriginalQuotationId)
--      TP6-QT-07 Sales type, TP6-QT-08 deleted, TP6-QT-09 Valid Until 1 Dec 2026 -> not candidates (S02)
--      TP6-QT-10 rev 0 Draft, no Valid Until            -> candidate, decision date missing, sorted last (Q06)
--      TP6-QT-11 rev 0 Approved, Valid Until 31 Dec 2026 -> candidate
--      TP6-QB-01 ... 25 Draft, Valid Until 31 Mar 2027  -> make sure the quotation bound (20) is reached (Q10 / Q18)
-- B. RENTAL ORDERS (January 2025, earliest start, so they are inside the order bound), own customer and units:
--      TP6-RO-01 Active: S09 shape (confirmed order invoice) -> covered_alternate / none -> NOT actionable (O1)
--      TP6-RO-02 Active: same facts, no invoice             -> verified_gap / check_billing_record (Finance) (O2)
--      TP6-RO-03 Draft, TP6-RO-04 deleted                   -> not candidates (S03)
-- C. TEST ROLES + USERS (no existing role changed; password copied from tst.viewer, no secret in this file):
--      tst.queueonly   : Intelligence.PortfolioQueue.View only                                 -> no_sources_in_scope
--      tst.queuenarrow : queue + Intelligence.QuotationPreview.View + Sales.Quotations.View     -> quotation source only
--      tst.queuebroad  : narrow + Intelligence.OrderPerformance.View + Sales.RentalOrders.View  -> both sources
--      tst.queuebroad2 : same role as tst.queuebroad (S09: another caller with the same permissions)
--    The P04 user tst.orderperf (no queue permission) is reused for the 403 check.
-- Enums (as earlier fixtures): QuotationType Rental=1; QuotationStatus Draft=0, Sent=1, Revised=2, Approved=3,
-- Converted=6; RentalOrderStatus Draft=0, Active=4; RateBasis Monthly=2; MobilizationStatus Demobilized=1;
-- TimesheetStatus Approved=2; InvoiceSourceType RentalOrder=2; InvoiceStatus Confirmed=1; Equipment SourceType Own=0.
-- Rerunnable: deletes its own data rows first; roles and users are inserted only when missing.
-- =====================================================================================
DO $$
BEGIN
  IF current_database() <> 'easylift_intel_test' THEN
    RAISE EXCEPTION 'STOP: this script may only run on easylift_intel_test (current: %)', current_database();
  END IF;
  IF NOT EXISTS (SELECT 1 FROM "Users" WHERE "Email" = 'tst.viewer@easylift.local') THEN
    RAISE EXCEPTION 'STOP: test user tst.viewer@easylift.local not found';
  END IF;
  IF NOT EXISTS (SELECT 1 FROM "Customers" WHERE "Id" = '10000000-0000-4000-8000-000000000001') THEN
    RAISE EXCEPTION 'STOP: TST customer of fixture 01 not found';
  END IF;
END $$;

BEGIN;

DELETE FROM "InvoiceLines"        WHERE "Id"::text LIKE '69000000-%';
DELETE FROM "Invoices"            WHERE "Id"::text LIKE '68000000-%';
DELETE FROM "TimesheetLines"      WHERE "Id"::text LIKE '67a00000-%';
DELETE FROM "Timesheets"          WHERE "Id"::text LIKE '67000000-%';
DELETE FROM "Mobilizations"       WHERE "Id"::text LIKE '66000000-%';
DELETE FROM "RentalOrderLines"    WHERE "Id"::text LIKE '64000000-%';
DELETE FROM "RentalOrders"        WHERE "Id"::text LIKE '62000000-%';
DELETE FROM "Equipment"           WHERE "Id"::text LIKE '65000000-%';
DELETE FROM "EquipmentCategories" WHERE "Id" = '6ca00000-0000-4000-8000-000000000001';
DELETE FROM "Customers"           WHERE "Id" = '6c000000-0000-4000-8000-000000000001';
DELETE FROM "QuotationLines"      WHERE "Id"::text LIKE '63000000-%';
DELETE FROM "Quotations"          WHERE "Id"::text LIKE '61000000-%';

-- A. Quotations ------------------------------------------------------------------------
INSERT INTO "Quotations" ("Id","CreatedDate","CustomerId","GrandTotal","HasMobDemobCharge","IsDeleted","MobDemobCharge","QuotationDate","QuotationNumber","QuotationType","RevisionNumber","Status","SubTotal","TaxAmount","TotalDiscount","ValidUntil","OriginalQuotationId") VALUES
('61000000-0000-4000-8000-000000000001',now(),'10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-12-14 00:00:00+00','TP6-QT-01',1,0,1,0,0,0,'2026-12-31 00:00:00+00',NULL),
('61000000-0000-4000-8000-000000000002',now(),'10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-12-14 00:00:00+00','TP6-QT-02',1,0,6,0,0,0,'2026-12-31 00:00:00+00',NULL),
('61000000-0000-4000-8000-000000000003',now(),'10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-12-14 00:00:00+00','TP6-QT-03',1,0,2,0,0,0,'2026-12-31 00:00:00+00',NULL),
('61000000-0000-4000-8000-000000000004',now(),'10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-12-14 00:00:00+00','TP6-QT-03-R1',1,1,1,0,0,0,'2026-12-31 00:00:00+00','61000000-0000-4000-8000-000000000003'),
('61000000-0000-4000-8000-000000000005',now(),'10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-12-14 00:00:00+00','TP6-QT-05',1,0,1,0,0,0,'2026-12-31 00:00:00+00',NULL),
('61000000-0000-4000-8000-000000000006',now(),'10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-12-14 00:00:00+00','TP6-QT-05-R1',1,1,1,0,0,0,'2026-12-31 00:00:00+00','61000000-0000-4000-8000-000000000005'),
('61000000-0000-4000-8000-000000000007',now(),'10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-12-14 00:00:00+00','TP6-QT-07',0,0,1,0,0,0,'2026-12-31 00:00:00+00',NULL),
('61000000-0000-4000-8000-000000000008',now(),'10000000-0000-4000-8000-000000000001',0,false,true ,0,'2026-12-14 00:00:00+00','TP6-QT-08',1,0,1,0,0,0,'2026-12-31 00:00:00+00',NULL),
('61000000-0000-4000-8000-000000000009',now(),'10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-11-14 00:00:00+00','TP6-QT-09',1,0,1,0,0,0,'2026-12-01 00:00:00+00',NULL),
('61000000-0000-4000-8000-000000000010',now(),'10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-12-14 00:00:00+00','TP6-QT-10',1,0,0,0,0,0,NULL,NULL),
('61000000-0000-4000-8000-000000000011',now(),'10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-12-14 00:00:00+00','TP6-QT-11',1,0,3,0,0,0,'2026-12-31 00:00:00+00',NULL);

INSERT INTO "Quotations" ("Id","CreatedDate","CustomerId","GrandTotal","HasMobDemobCharge","IsDeleted","MobDemobCharge","QuotationDate","QuotationNumber","QuotationType","RevisionNumber","Status","SubTotal","TaxAmount","TotalDiscount","ValidUntil","OriginalQuotationId")
SELECT ('61000000-0000-4000-8000-' || lpad((100 + n)::text, 12, '0'))::uuid, now(), '10000000-0000-4000-8000-000000000001',
       0, false, false, 0, '2026-12-14 00:00:00+00', 'TP6-QB-' || lpad(n::text, 2, '0'), 1, 0, 0, 0, 0, 0,
       '2027-03-31 00:00:00+00', NULL
FROM generate_series(1, 25) AS n;

INSERT INTO "QuotationLines" ("Id","CreatedDate","Description","DiscountAmount","HasMobDemobCharge","IncludesAlDhafraCharge","IsDeleted","LineTotal","MobDemobCharge","PricingBasis","Quantity","QuotationId","SortOrder","TaxPercent","UnitRate","EquipmentId","ChargeType")
SELECT ('63000000-0000-4000-8000-' || substr(q."Id"::text, 25, 12))::uuid, now(), 'TP6 queue line', 0, false, false, false, 0, 0, 0, 1,
       q."Id", 1, 5, 0, NULL, NULL
FROM "Quotations" q WHERE q."Id"::text LIKE '61000000-%';

-- B. Rental orders (copy of the TP4-RO-50 / 51 shapes, January 2025) --------------------
INSERT INTO "Customers" ("Id","CreatedDate","CustomerType","IsActive","IsDeleted","Name") VALUES
('6c000000-0000-4000-8000-000000000001','2024-12-01 00:00:00+00',0,true,false,'TSTP06 queue customer');

INSERT INTO "EquipmentCategories" ("Id","CreatedDate","IsActive","IsDeleted","Name") VALUES
('6ca00000-0000-4000-8000-000000000001','2024-12-01 00:00:00+00',true,false,'TSTP06 queue category (order performance only)');

INSERT INTO "Equipment" ("Id","CreatedDate","EquipmentCode","IsActive","IsDeleted","Name","OwnershipType","SourceType","Status","CategoryId") VALUES
('65000000-0000-4000-8000-000000000001','2024-12-01 00:00:00+00','TP6-U01',true,false,'TP6 unit 1',0,0,0,'6ca00000-0000-4000-8000-000000000001'),
('65000000-0000-4000-8000-000000000002','2024-12-01 00:00:00+00','TP6-U02',true,false,'TP6 unit 2',0,0,0,'6ca00000-0000-4000-8000-000000000001');

INSERT INTO "RentalOrders" ("Id","CreatedDate","CustomerId","GrandTotal","InstallationRequired","IsDeleted","OrderNumber","RateBasis","Status","SubTotal","TaxAmount","TotalDiscount","RentalStartDate","RentalEndDate","PlannedReturnDate") VALUES
('62000000-0000-4000-8000-000000000001','2024-12-20 00:00:00+00','6c000000-0000-4000-8000-000000000001',0,false,false,'TP6-RO-01',2,4,0,0,0,'2025-01-01 00:00:00+00','2025-01-31 00:00:00+00','2025-01-31 00:00:00+00'),
('62000000-0000-4000-8000-000000000002','2024-12-20 00:00:00+00','6c000000-0000-4000-8000-000000000001',0,false,false,'TP6-RO-02',2,4,0,0,0,'2025-01-01 00:00:00+00','2025-01-31 00:00:00+00','2025-01-31 00:00:00+00'),
('62000000-0000-4000-8000-000000000003','2024-12-20 00:00:00+00','6c000000-0000-4000-8000-000000000001',0,false,false,'TP6-RO-03',2,0,0,0,0,'2025-01-01 00:00:00+00','2025-01-31 00:00:00+00','2025-01-31 00:00:00+00'),
('62000000-0000-4000-8000-000000000004','2024-12-20 00:00:00+00','6c000000-0000-4000-8000-000000000001',0,false,true ,'TP6-RO-04',2,4,0,0,0,'2025-01-01 00:00:00+00','2025-01-31 00:00:00+00','2025-01-31 00:00:00+00');

INSERT INTO "RentalOrderLines" ("Id","CreatedDate","Description","DiscountAmount","IsDeleted","LineTotal","Quantity","RentalOrderId","SortOrder","TaxPercent","UnitRate","EquipmentId") VALUES
('64000000-0000-4000-8000-000000000001','2024-12-20 00:00:00+00','TP6 queue monthly unit line',0,false,35000,1,'62000000-0000-4000-8000-000000000001',1,5,35000,'65000000-0000-4000-8000-000000000001'),
('64000000-0000-4000-8000-000000000002','2024-12-20 00:00:00+00','TP6 queue monthly unit line',0,false,36000,1,'62000000-0000-4000-8000-000000000002',1,5,36000,'65000000-0000-4000-8000-000000000002');

INSERT INTO "Mobilizations" ("Id","CreatedDate","EquipmentId","IsDeleted","IsDriverRequired","MobilizationDate","DemobilizationDate","Status","CustomerId","RentalOrderId","Remarks") VALUES
('66000000-0000-4000-8000-000000000001','2024-12-20 00:00:00+00','65000000-0000-4000-8000-000000000001',false,false,'2025-01-01 00:00:00+00','2025-02-01 00:00:00+00',1,'6c000000-0000-4000-8000-000000000001','62000000-0000-4000-8000-000000000001','TP6 covered'),
('66000000-0000-4000-8000-000000000002','2024-12-20 00:00:00+00','65000000-0000-4000-8000-000000000002',false,false,'2025-01-01 00:00:00+00','2025-02-01 00:00:00+00',1,'6c000000-0000-4000-8000-000000000001','62000000-0000-4000-8000-000000000002','TP6 verified gap');

INSERT INTO "Timesheets" ("Id","CreatedDate","IsDeleted","MobilizationId","PeriodMonth","PeriodYear","Status") VALUES
('67000000-0000-4000-8000-000000000001','2025-02-02 00:00:00+00',false,'66000000-0000-4000-8000-000000000001',1,2025,2),
('67000000-0000-4000-8000-000000000002','2025-02-02 00:00:00+00',false,'66000000-0000-4000-8000-000000000002',1,2025,2);

INSERT INTO "TimesheetLines" ("Id","CreatedDate","IsDeleted","TimesheetId","WorkDate","HoursWorked","DeductionHours") VALUES
('67a00000-0000-4000-8000-000000000001','2025-02-02 00:00:00+00',false,'67000000-0000-4000-8000-000000000001','2025-01-05 00:00:00+00',10,0),
('67a00000-0000-4000-8000-000000000002','2025-02-02 00:00:00+00',false,'67000000-0000-4000-8000-000000000002','2025-01-05 00:00:00+00',10,0);

INSERT INTO "Invoices" ("Id","CreatedDate","CustomerId","GrandTotal","InvoiceDate","InvoiceNumber","IsDeleted","SourceType","Status","SubTotal","TaxAmount","DueDate","SourceId","RentalStartDate","RentalEndDate") VALUES
('68000000-0000-4000-8000-000000000001','2025-02-01 00:00:00+00','6c000000-0000-4000-8000-000000000001',36750,'2025-02-01 00:00:00+00','TP6-INV-01',false,2,1,35000,1750,'2025-03-01 00:00:00+00','62000000-0000-4000-8000-000000000001','2025-01-01 00:00:00+00','2025-01-31 00:00:00+00');

INSERT INTO "InvoiceLines" ("Id","CreatedDate","IsDeleted","InvoiceId","SortOrder","Description","Quantity","UnitRate","TaxPercent","LineTotal") VALUES
('69000000-0000-4000-8000-000000000001','2025-02-01 00:00:00+00',false,'68000000-0000-4000-8000-000000000001',1,'TP6 queue monthly unit line',1,35000,5,35000);

-- C. Roles and users (only when missing) -------------------------------------------------
INSERT INTO "Roles" ("Id", "CreatedDate", "IsDeleted", "IsSystemRole", "Name")
SELECT v.id::uuid, now(), false, false, v.name
FROM (VALUES ('f6a00000-0000-4000-8000-000000000001', 'TST Review queue only (no source)'),
             ('f6a00000-0000-4000-8000-000000000002', 'TST Review queue (narrow, quotations)'),
             ('f6a00000-0000-4000-8000-000000000003', 'TST Review queue (broad, no admin)')) AS v(id, name)
WHERE NOT EXISTS (SELECT 1 FROM "Roles" r WHERE r."Id" = v.id::uuid);

INSERT INTO "RolePermissions" ("Id", "CreatedDate", "IsDeleted", "Permission", "RoleId")
SELECT v.id::uuid, now(), false, v.perm, v.role::uuid
FROM (VALUES ('f6a00000-0000-4000-8000-000000000011', 'Intelligence.PortfolioQueue.View',   'f6a00000-0000-4000-8000-000000000001'),
             ('f6a00000-0000-4000-8000-000000000021', 'Intelligence.PortfolioQueue.View',   'f6a00000-0000-4000-8000-000000000002'),
             ('f6a00000-0000-4000-8000-000000000022', 'Intelligence.QuotationPreview.View', 'f6a00000-0000-4000-8000-000000000002'),
             ('f6a00000-0000-4000-8000-000000000023', 'Sales.Quotations.View',              'f6a00000-0000-4000-8000-000000000002'),
             ('f6a00000-0000-4000-8000-000000000031', 'Intelligence.PortfolioQueue.View',   'f6a00000-0000-4000-8000-000000000003'),
             ('f6a00000-0000-4000-8000-000000000032', 'Intelligence.QuotationPreview.View', 'f6a00000-0000-4000-8000-000000000003'),
             ('f6a00000-0000-4000-8000-000000000033', 'Sales.Quotations.View',              'f6a00000-0000-4000-8000-000000000003'),
             ('f6a00000-0000-4000-8000-000000000034', 'Intelligence.OrderPerformance.View', 'f6a00000-0000-4000-8000-000000000003'),
             ('f6a00000-0000-4000-8000-000000000035', 'Sales.RentalOrders.View',            'f6a00000-0000-4000-8000-000000000003')) AS v(id, perm, role)
WHERE NOT EXISTS (SELECT 1 FROM "RolePermissions" p WHERE p."Id" = v.id::uuid);

INSERT INTO "Users" ("Id", "CreatedDate", "Email", "FullName", "IsActive", "IsDeleted", "PasswordHash", "RoleId")
SELECT v.id::uuid, now(), v.email, v.name, true, false,
       (SELECT "PasswordHash" FROM "Users" WHERE "Email" = 'tst.viewer@easylift.local'), v.role::uuid
FROM (VALUES ('f6b00000-0000-4000-8000-000000000001', 'tst.queueonly@easylift.local',   'TST Queue Only',    'f6a00000-0000-4000-8000-000000000001'),
             ('f6b00000-0000-4000-8000-000000000002', 'tst.queuenarrow@easylift.local', 'TST Queue Narrow',  'f6a00000-0000-4000-8000-000000000002'),
             ('f6b00000-0000-4000-8000-000000000003', 'tst.queuebroad@easylift.local',  'TST Queue Broad',   'f6a00000-0000-4000-8000-000000000003'),
             ('f6b00000-0000-4000-8000-000000000004', 'tst.queuebroad2@easylift.local', 'TST Queue Broad 2', 'f6a00000-0000-4000-8000-000000000003')) AS v(id, email, name, role)
WHERE NOT EXISTS (SELECT 1 FROM "Users" u WHERE u."Id" = v.id::uuid);

COMMIT;

-- Check: quotations 36 (11 + 25), quotation lines 36, orders 4, order lines 2, mobilizations 2, timesheets 2,
-- invoices 1, invoice lines 1; three TST Review queue roles; four users.
SELECT 'Quotations' AS t, count(*) FROM "Quotations" WHERE "Id"::text LIKE '61000000-%'
UNION ALL SELECT 'QuotationLines', count(*) FROM "QuotationLines" WHERE "Id"::text LIKE '63000000-%'
UNION ALL SELECT 'RentalOrders', count(*) FROM "RentalOrders" WHERE "Id"::text LIKE '62000000-%'
UNION ALL SELECT 'RentalOrderLines', count(*) FROM "RentalOrderLines" WHERE "Id"::text LIKE '64000000-%'
UNION ALL SELECT 'Mobilizations', count(*) FROM "Mobilizations" WHERE "Id"::text LIKE '66000000-%'
UNION ALL SELECT 'Timesheets', count(*) FROM "Timesheets" WHERE "Id"::text LIKE '67000000-%'
UNION ALL SELECT 'Invoices', count(*) FROM "Invoices" WHERE "Id"::text LIKE '68000000-%'
UNION ALL SELECT 'InvoiceLines', count(*) FROM "InvoiceLines" WHERE "Id"::text LIKE '69000000-%';

SELECT r."Name" AS role, string_agg(p."Permission", ', ' ORDER BY p."Permission") AS permissions
FROM "Roles" r JOIN "RolePermissions" p ON p."RoleId" = r."Id" AND NOT p."IsDeleted"
WHERE r."Id"::text LIKE 'f6a00000-%'
GROUP BY r."Name" ORDER BY r."Name";
SELECT "Email" FROM "Users" WHERE "Id"::text LIKE 'f6b00000-%' ORDER BY "Email";
