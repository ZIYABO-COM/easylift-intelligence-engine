-- =====================================================================================
-- EasyLift Intelligence — P02 test fixtures (PostgreSQL)  ·  EL-W02-02
-- SYNTHETIC TEST DATA ONLY. Run as the admin ONLY on the disposable database `easylift_intel_test`,
-- AFTER 01_test_fixtures.sql. Fixed IDs; run once (the script stops if already loaded).
--
-- A SEPARATE category (TST Mobile Crane 80T) keeps every P01 fixture and P01 regression result unchanged.
-- Scenario window for tests: 2027-01-10 -> 2027-01-20 (same as P01).
--
--   TST-CR-11  Own, Available, no bookings                         -> verified owned unit
--   TST-CR-12  Own, Rented, ACTIVE order 01-15 Jan 2027 (with end)  -> verified conflict until 15 Jan (EL-S01 style)
--   TST-CR-13  Investor (SourceType 2), Available, shares 50/50     -> investor plan candidate; identity hidden
--   TST-CR-14  C/O Sponsor (SourceType 4), Available               -> unsupported supply class (visible, not counted)
--   TST-SUP-11 Supplier equipment record (SourceType 1), plate TST-PLT-1111 -> evidence only, never extra capacity
--   TST Supplier - Intelligence (Suppliers)
--   TST-QT-0006 Approved rental: line 1 = 2 x 80T crane, CR-11 selected
--   TST-RO-0012 Draft order converted from TST-QT-0006 (no lines)
--   TST-SR-0001 CONFIRMED sub-rental, linked to the QUOTATION, plate TST-PLT-1111, qty 1, driver included
--   TST-SR-0002 DRAFT sub-rental, linked to the ORDER from the same quotation, SAME plate and dates -> same vehicle (EL-T08)
--   TST-SR-0003 CANCELLED sub-rental, linked to the quotation       -> ignored
-- =====================================================================================

BEGIN;

DO $$
BEGIN
  IF current_database() <> 'easylift_intel_test' THEN
    RAISE EXCEPTION 'STOP: this script may only run on easylift_intel_test (current: %)', current_database();
  END IF;
  IF NOT EXISTS (SELECT 1 FROM "Quotations" WHERE "Id" = '40000000-0000-4000-8000-000000000001') THEN
    RAISE EXCEPTION 'STOP: load 01_test_fixtures.sql first';
  END IF;
  IF EXISTS (SELECT 1 FROM "Quotations" WHERE "Id" = '40000000-0000-4000-8000-000000000006') THEN
    RAISE EXCEPTION 'STOP: P02 fixtures are already loaded';
  END IF;
END $$;

-- Category (separate from P01) -------------------------------------------------------
INSERT INTO "EquipmentCategories" ("Id","CreatedDate","IsActive","IsDeleted","Name")
VALUES ('20000000-0000-4000-8000-000000000002','2026-11-01 00:00:00+00',true,false,'TST Mobile Crane 80T');

-- Supplier ---------------------------------------------------------------------------
INSERT INTO "Suppliers" ("Id","CreatedDate","IsActive","IsDeleted","Name")
VALUES ('90000000-0000-4000-8000-000000000001','2026-11-01 00:00:00+00',true,false,'TST Supplier - Intelligence');

-- Equipment: SourceType Own=0, Supplier=1, Investor=2, COSponsor=4; Status Available=0, Rented=4
INSERT INTO "Equipment" ("Id","CreatedDate","EquipmentCode","IsActive","IsDeleted","Name","OwnershipType","SourceType","Status","CategoryId","SourceSupplierId","PlateNumber","SourceReferenceName") VALUES
('30000000-0000-4000-8000-000000000011','2026-11-01 00:00:00+00','TST-CR-11',true,false,'TST Crane 11 (free)',0,0,0,'20000000-0000-4000-8000-000000000002',NULL,NULL,NULL),
('30000000-0000-4000-8000-000000000012','2026-11-01 00:00:00+00','TST-CR-12',true,false,'TST Crane 12 (rented to 15 Jan)',0,0,4,'20000000-0000-4000-8000-000000000002',NULL,NULL,NULL),
('30000000-0000-4000-8000-000000000013','2026-11-01 00:00:00+00','TST-CR-13',true,false,'TST Crane 13 (investor)',0,2,0,'20000000-0000-4000-8000-000000000002',NULL,NULL,'TST Investor A'),
('30000000-0000-4000-8000-000000000014','2026-11-01 00:00:00+00','TST-CR-14',true,false,'TST Crane 14 (C/O sponsor)',0,4,0,'20000000-0000-4000-8000-000000000002',NULL,NULL,'TST Sponsor B'),
('30000000-0000-4000-8000-000000000015','2026-11-01 00:00:00+00','TST-SUP-11',true,false,'TST Supplier Crane 11',2,1,0,'20000000-0000-4000-8000-000000000002','90000000-0000-4000-8000-000000000001','TST-PLT-1111',NULL);

-- Investor ownership shares: PartyType Own=0, Investor=1
INSERT INTO "EquipmentOwnershipShares" ("Id","CreatedDate","IsDeleted","EquipmentId","PartyType","PartyName","SharePercentage") VALUES
('a0000000-0000-4000-8000-000000000001','2026-11-01 00:00:00+00',false,'30000000-0000-4000-8000-000000000013',0,'EASY LIFT',0.5),
('a0000000-0000-4000-8000-000000000002','2026-11-01 00:00:00+00',false,'30000000-0000-4000-8000-000000000013',1,'TST Investor A',0.5);

-- Quotation TST-QT-0006 (Rental=1, Approved=3) and its line ---------------------------
INSERT INTO "Quotations" ("Id","CreatedDate","CustomerId","GrandTotal","HasMobDemobCharge","IsDeleted","MobDemobCharge","QuotationDate","QuotationNumber","QuotationType","RevisionNumber","Status","SubTotal","TaxAmount","TotalDiscount","ValidUntil","OriginalQuotationId") VALUES
('40000000-0000-4000-8000-000000000006','2026-11-27 00:00:00+00','10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-11-27 00:00:00+00','TST-QT-0006',1,0,3,0,0,0,'2026-12-27 00:00:00+00',NULL);

INSERT INTO "QuotationLines" ("Id","CreatedDate","Description","DiscountAmount","HasMobDemobCharge","IncludesAlDhafraCharge","IsDeleted","LineTotal","MobDemobCharge","PricingBasis","Quantity","QuotationId","SortOrder","TaxPercent","UnitRate","EquipmentId","ChargeType","WithDriver") VALUES
('50000000-0000-4000-8000-000000000011','2026-11-27 00:00:00+00','TST 80T crane x2 with operator',0,false,false,false,0,0,0,2,'40000000-0000-4000-8000-000000000006',1,5,0,'30000000-0000-4000-8000-000000000011',NULL,true);

-- Rental orders: Status Draft=0, Active=4; RateBasis Daily=0 ------------------------------
INSERT INTO "RentalOrders" ("Id","CreatedDate","CustomerId","GrandTotal","InstallationRequired","IsDeleted","OrderNumber","RateBasis","Status","SubTotal","TaxAmount","TotalDiscount","RentalStartDate","RentalEndDate","PlannedReturnDate","QuotationId") VALUES
('60000000-0000-4000-8000-000000000011','2026-12-01 00:00:00+00','10000000-0000-4000-8000-000000000001',0,false,false,'TST-RO-0011',0,4,0,0,0,'2027-01-01 00:00:00+00','2027-01-15 00:00:00+00','2027-01-15 00:00:00+00',NULL),
('60000000-0000-4000-8000-000000000012','2026-11-28 00:00:00+00','10000000-0000-4000-8000-000000000001',0,false,false,'TST-RO-0012',0,0,0,0,0,NULL,NULL,NULL,'40000000-0000-4000-8000-000000000006');

INSERT INTO "RentalOrderLines" ("Id","CreatedDate","Description","DiscountAmount","IsDeleted","LineTotal","Quantity","RentalOrderId","SortOrder","TaxPercent","UnitRate","EquipmentId") VALUES
('70000000-0000-4000-8000-000000000011','2026-12-01 00:00:00+00','TST CR-12 booking to 15 Jan',0,false,0,1,'60000000-0000-4000-8000-000000000011',1,5,0,'30000000-0000-4000-8000-000000000012');

-- Sub-rental orders: Status Draft=0, Confirmed=1, Cancelled=6; RateBasis Daily=0 ------------
INSERT INTO "SubRentalOrders" ("Id","CreatedDate","IsDeleted","SubRentalOrderNumber","SupplierId","Status","OrderDate","RentalStartDate","RentalEndDate","ExpectedReturnDate","ActualReturnDate","LinkedQuotationId","LinkedSalesOrderId","LinkedRentalOrderId","CustomerId","EquipmentCategoryId","EquipmentDescription","PlateNumber","DriverIncluded","RateBasis","Quantity","UnitRate","TaxPercent","GrandTotal") VALUES
('b0000000-0000-4000-8000-000000000001','2026-11-29 00:00:00+00',false,'TST-SR-0001','90000000-0000-4000-8000-000000000001',1,'2026-11-29 00:00:00+00','2027-01-08 00:00:00+00','2027-01-25 00:00:00+00',NULL,NULL,'40000000-0000-4000-8000-000000000006',NULL,NULL,'10000000-0000-4000-8000-000000000001','20000000-0000-4000-8000-000000000002','TST supplier 80T crane','TST-PLT-1111',true,0,1,1500,5,0),
('b0000000-0000-4000-8000-000000000002','2026-11-30 00:00:00+00',false,'TST-SR-0002','90000000-0000-4000-8000-000000000001',0,'2026-11-30 00:00:00+00','2027-01-08 00:00:00+00','2027-01-25 00:00:00+00',NULL,NULL,NULL,NULL,'60000000-0000-4000-8000-000000000012','10000000-0000-4000-8000-000000000001','20000000-0000-4000-8000-000000000002','TST supplier 80T crane (same vehicle, order link)','TST-PLT-1111',true,0,1,1500,5,0),
('b0000000-0000-4000-8000-000000000003','2026-11-29 00:00:00+00',false,'TST-SR-0003','90000000-0000-4000-8000-000000000001',6,'2026-11-29 00:00:00+00','2027-01-08 00:00:00+00','2027-01-25 00:00:00+00',NULL,NULL,'40000000-0000-4000-8000-000000000006',NULL,NULL,'10000000-0000-4000-8000-000000000001','20000000-0000-4000-8000-000000000002','TST cancelled supplier crane','TST-PLT-2222',false,0,1,1400,5,0);

COMMIT;

-- Check: expected 1 / 1 / 5 / 2 / 1 / 1 / 2 / 1 / 3
SELECT 'Category 80T' AS t, count(*) FROM "EquipmentCategories" WHERE "Id" = '20000000-0000-4000-8000-000000000002'
UNION ALL SELECT 'Supplier', count(*) FROM "Suppliers" WHERE "Name" LIKE 'TST %'
UNION ALL SELECT 'Equipment 80T', count(*) FROM "Equipment" WHERE "CategoryId" = '20000000-0000-4000-8000-000000000002'
UNION ALL SELECT 'Ownership shares', count(*) FROM "EquipmentOwnershipShares" WHERE "Id"::text LIKE 'a0000000-%'
UNION ALL SELECT 'Quotation QT-0006', count(*) FROM "Quotations" WHERE "QuotationNumber" = 'TST-QT-0006'
UNION ALL SELECT 'Quotation line', count(*) FROM "QuotationLines" WHERE "Id" = '50000000-0000-4000-8000-000000000011'
UNION ALL SELECT 'Rental orders P02', count(*) FROM "RentalOrders" WHERE "OrderNumber" IN ('TST-RO-0011','TST-RO-0012')
UNION ALL SELECT 'Rental order lines P02', count(*) FROM "RentalOrderLines" WHERE "Id" = '70000000-0000-4000-8000-000000000011'
UNION ALL SELECT 'Sub-rental orders', count(*) FROM "SubRentalOrders" WHERE "SubRentalOrderNumber" LIKE 'TST-SR-%';
