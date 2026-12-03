-- EasyLift Intelligence - P01 test fixtures (PostgreSQL). SYNTHETIC TEST DATA ONLY.
-- Run as the database owner, ONLY on the disposable database easylift_intel_test.
BEGIN;

-- Safety lock: stop immediately if this is not the test database.
DO $$
BEGIN
  IF current_database() <> 'easylift_intel_test' THEN
    RAISE EXCEPTION 'STOP: this script may only run on easylift_intel_test (current: %)', current_database();
  END IF;
END $$;

INSERT INTO "Customers" ("Id","CreatedDate","CustomerType","IsActive","IsDeleted","Name")
VALUES ('10000000-0000-4000-8000-000000000001','2026-11-01 00:00:00+00',0,true,false,'TST Customer - Intelligence');

INSERT INTO "EquipmentCategories" ("Id","CreatedDate","IsActive","IsDeleted","Name")
VALUES ('20000000-0000-4000-8000-000000000001','2026-11-01 00:00:00+00',true,false,'TST Mobile Crane 50T');

INSERT INTO "Equipment" ("Id","CreatedDate","EquipmentCode","IsActive","IsDeleted","Name","OwnershipType","SourceType","Status","CategoryId") VALUES
('30000000-0000-4000-8000-000000000001','2026-11-01 00:00:00+00','TST-CR-01',true,false,'TST Crane 01 (free)',0,0,0,'20000000-0000-4000-8000-000000000001'),
('30000000-0000-4000-8000-000000000002','2026-11-01 00:00:00+00','TST-CR-02',true,false,'TST Crane 02 (draft order)',0,0,0,'20000000-0000-4000-8000-000000000001'),
('30000000-0000-4000-8000-000000000003','2026-11-01 00:00:00+00','TST-CR-03',true,false,'TST Crane 03 (allocated, December)',0,0,2,'20000000-0000-4000-8000-000000000001'),
('30000000-0000-4000-8000-000000000004','2026-11-01 00:00:00+00','TST-CR-04',true,false,'TST Crane 04 (mobilized, no order)',0,0,0,'20000000-0000-4000-8000-000000000001'),
('30000000-0000-4000-8000-000000000005','2026-11-01 00:00:00+00','TST-CR-05',true,false,'TST Crane 05 (under maintenance)',0,0,7,'20000000-0000-4000-8000-000000000001'),
('30000000-0000-4000-8000-000000000006','2026-11-01 00:00:00+00','TST-CR-06',true,false,'TST Crane 06 (rented, no end date)',0,0,4,'20000000-0000-4000-8000-000000000001'),
('30000000-0000-4000-8000-000000000007','2026-11-01 00:00:00+00','TST-SUP-01',true,false,'TST Supplier Crane 01',2,1,0,'20000000-0000-4000-8000-000000000001');

INSERT INTO "Quotations" ("Id","CreatedDate","CustomerId","GrandTotal","HasMobDemobCharge","IsDeleted","MobDemobCharge","QuotationDate","QuotationNumber","QuotationType","RevisionNumber","Status","SubTotal","TaxAmount","TotalDiscount","ValidUntil","OriginalQuotationId") VALUES
('40000000-0000-4000-8000-000000000001','2026-11-25 00:00:00+00','10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-11-25 00:00:00+00','TST-QT-0001',1,0,3,0,0,0,'2026-12-25 00:00:00+00',NULL),
('40000000-0000-4000-8000-000000000002','2026-11-25 00:00:00+00','10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-11-25 00:00:00+00','TST-QT-0002',1,0,3,0,0,0,'2026-12-25 00:00:00+00',NULL),
('40000000-0000-4000-8000-000000000003','2026-11-20 00:00:00+00','10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-11-20 00:00:00+00','TST-QT-0003',1,0,2,0,0,0,'2026-12-20 00:00:00+00',NULL),
('40000000-0000-4000-8000-000000000004','2026-11-22 00:00:00+00','10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-11-22 00:00:00+00','TST-QT-0004',1,1,3,0,0,0,'2026-12-22 00:00:00+00','40000000-0000-4000-8000-000000000003'),
('40000000-0000-4000-8000-000000000005','2026-11-26 00:00:00+00','10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-11-26 00:00:00+00','TST-QT-0005',1,0,3,0,0,0,'2026-12-26 00:00:00+00',NULL);

INSERT INTO "QuotationLines" ("Id","CreatedDate","Description","DiscountAmount","HasMobDemobCharge","IncludesAlDhafraCharge","IsDeleted","LineTotal","MobDemobCharge","PricingBasis","Quantity","QuotationId","SortOrder","TaxPercent","UnitRate","EquipmentId","ChargeType") VALUES
('50000000-0000-4000-8000-000000000001','2026-11-25 00:00:00+00','TST 50T crane with operator',0,false,false,false,0,0,0,2,'40000000-0000-4000-8000-000000000001',1,5,0,'30000000-0000-4000-8000-000000000001',NULL),
('50000000-0000-4000-8000-000000000002','2026-11-25 00:00:00+00','TST mobilization and demobilization',0,false,false,false,0,0,0,1,'40000000-0000-4000-8000-000000000001',2,5,0,NULL,'Mobilization & Demobilization Charge'),
('50000000-0000-4000-8000-000000000003','2026-11-25 00:00:00+00','TST 50T crane x3',0,false,false,false,0,0,0,3,'40000000-0000-4000-8000-000000000002',1,5,0,'30000000-0000-4000-8000-000000000002',NULL),
('50000000-0000-4000-8000-000000000004','2026-11-20 00:00:00+00','TST 50T crane',0,false,false,false,0,0,0,1,'40000000-0000-4000-8000-000000000003',1,5,0,'30000000-0000-4000-8000-000000000001',NULL),
('50000000-0000-4000-8000-000000000005','2026-11-22 00:00:00+00','TST 50T crane',0,false,false,false,0,0,0,1,'40000000-0000-4000-8000-000000000004',1,5,0,NULL,NULL),
('50000000-0000-4000-8000-000000000006','2026-11-26 00:00:00+00','TST crane - type to be confirmed',0,false,false,false,0,0,0,1,'40000000-0000-4000-8000-000000000005',1,5,0,NULL,NULL);

INSERT INTO "RentalOrders" ("Id","CreatedDate","CustomerId","GrandTotal","InstallationRequired","IsDeleted","OrderNumber","RateBasis","Status","SubTotal","TaxAmount","TotalDiscount","RentalStartDate","RentalEndDate","PlannedReturnDate") VALUES
('60000000-0000-4000-8000-000000000001','2026-11-28 00:00:00+00','10000000-0000-4000-8000-000000000001',0,false,false,'TST-RO-0001',0,0,0,0,0,'2027-01-05 00:00:00+00','2027-01-15 00:00:00+00',NULL),
('60000000-0000-4000-8000-000000000002','2026-11-15 00:00:00+00','10000000-0000-4000-8000-000000000001',0,false,false,'TST-RO-0002',0,2,0,0,0,'2026-12-01 00:00:00+00','2027-01-01 00:00:00+00','2027-01-01 00:00:00+00'),
('60000000-0000-4000-8000-000000000003','2026-10-25 00:00:00+00','10000000-0000-4000-8000-000000000001',0,false,false,'TST-RO-0003',0,4,0,0,0,'2026-11-01 00:00:00+00',NULL,NULL);

INSERT INTO "RentalOrderLines" ("Id","CreatedDate","Description","DiscountAmount","IsDeleted","LineTotal","Quantity","RentalOrderId","SortOrder","TaxPercent","UnitRate","EquipmentId") VALUES
('70000000-0000-4000-8000-000000000001','2026-11-28 00:00:00+00','TST draft booking',0,false,0,1,'60000000-0000-4000-8000-000000000001',1,5,0,'30000000-0000-4000-8000-000000000002'),
('70000000-0000-4000-8000-000000000002','2026-11-15 00:00:00+00','TST December booking',0,false,0,1,'60000000-0000-4000-8000-000000000002',1,5,0,'30000000-0000-4000-8000-000000000003'),
('70000000-0000-4000-8000-000000000003','2026-10-25 00:00:00+00','TST open-ended rental',0,false,0,1,'60000000-0000-4000-8000-000000000003',1,5,0,'30000000-0000-4000-8000-000000000006');

INSERT INTO "Mobilizations" ("Id","CreatedDate","EquipmentId","IsDeleted","IsDriverRequired","MobilizationDate","Status","CustomerId","Remarks") VALUES
('80000000-0000-4000-8000-000000000001','2026-11-20 00:00:00+00','30000000-0000-4000-8000-000000000004',false,false,'2026-11-20 00:00:00+00',0,'10000000-0000-4000-8000-000000000001','TST open mobilization without rental order');

COMMIT;

SELECT 'Customers' AS t, count(*) FROM "Customers" WHERE "Name" LIKE 'TST %'
UNION ALL SELECT 'EquipmentCategories', count(*) FROM "EquipmentCategories" WHERE "Name" LIKE 'TST %'
UNION ALL SELECT 'Equipment', count(*) FROM "Equipment" WHERE "EquipmentCode" LIKE 'TST-%'
UNION ALL SELECT 'Quotations', count(*) FROM "Quotations" WHERE "QuotationNumber" LIKE 'TST-%'
UNION ALL SELECT 'QuotationLines', count(*) FROM "QuotationLines" WHERE "Id"::text LIKE '50000000-%'
UNION ALL SELECT 'RentalOrders', count(*) FROM "RentalOrders" WHERE "OrderNumber" LIKE 'TST-%'
UNION ALL SELECT 'RentalOrderLines', count(*) FROM "RentalOrderLines" WHERE "Id"::text LIKE '70000000-%'
UNION ALL SELECT 'Mobilizations', count(*) FROM "Mobilizations" WHERE "Id"::text LIKE '80000000-%';