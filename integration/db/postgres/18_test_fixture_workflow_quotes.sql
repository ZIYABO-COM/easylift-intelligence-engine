-- P03 EL-W03-02 (EL-T24): three ISOLATED test quotations for the native workflow regression, on the DISPOSABLE
-- database easylift_intel_test ONLY. One quotation per mode (intelligence off / on / evaluator unavailable):
--   TST-QT-0101 (off)  TST-QT-0102 (on)  TST-QT-0103 (unavailable)
-- Each run of p03_k02_t24_workflow.ps1 moves its quotation Draft -> PendingSalesReview -> SalesApproved -> Approved
-- -> Converted and creates one Draft rental order. Running THIS script again resets the three quotations to Draft and
-- removes only the rental orders created from them, so the regression can be repeated.
-- Lines have no equipment selected, so no other TST fixture (P01 / P02 cases) is affected.
DO $$
BEGIN
  IF current_database() <> 'easylift_intel_test' THEN
    RAISE EXCEPTION 'STOP: this script may only run on easylift_intel_test (current: %)', current_database();
  END IF;
  IF NOT EXISTS (SELECT 1 FROM "Customers" WHERE "Id" = '10000000-0000-4000-8000-000000000001') THEN
    RAISE EXCEPTION 'STOP: TST customer from 01_test_fixtures.sql not found';
  END IF;
END $$;

BEGIN;

-- Reset (only rows created from these three quotations)
DELETE FROM "RentalOrderLines" WHERE "RentalOrderId" IN (
  SELECT "Id" FROM "RentalOrders" WHERE "QuotationId" IN
    ('40000000-0000-4000-8000-000000000101','40000000-0000-4000-8000-000000000102','40000000-0000-4000-8000-000000000103'));
DELETE FROM "RentalOrders" WHERE "QuotationId" IN
  ('40000000-0000-4000-8000-000000000101','40000000-0000-4000-8000-000000000102','40000000-0000-4000-8000-000000000103');
DELETE FROM "QuotationLines" WHERE "QuotationId" IN
  ('40000000-0000-4000-8000-000000000101','40000000-0000-4000-8000-000000000102','40000000-0000-4000-8000-000000000103');
DELETE FROM "Quotations" WHERE "Id" IN
  ('40000000-0000-4000-8000-000000000101','40000000-0000-4000-8000-000000000102','40000000-0000-4000-8000-000000000103');

-- Status Draft = 0, QuotationType 1 (same as TST-QT-0001)
INSERT INTO "Quotations" ("Id","CreatedDate","CustomerId","GrandTotal","HasMobDemobCharge","IsDeleted","MobDemobCharge","QuotationDate","QuotationNumber","QuotationType","RevisionNumber","Status","SubTotal","TaxAmount","TotalDiscount","ValidUntil","OriginalQuotationId") VALUES
('40000000-0000-4000-8000-000000000101',now(),'10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-12-07 00:00:00+00','TST-QT-0101',1,0,0,0,0,0,'2027-01-31 00:00:00+00',NULL),
('40000000-0000-4000-8000-000000000102',now(),'10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-12-07 00:00:00+00','TST-QT-0102',1,0,0,0,0,0,'2027-01-31 00:00:00+00',NULL),
('40000000-0000-4000-8000-000000000103',now(),'10000000-0000-4000-8000-000000000001',0,false,false,0,'2026-12-07 00:00:00+00','TST-QT-0103',1,0,0,0,0,0,'2027-01-31 00:00:00+00',NULL);

INSERT INTO "QuotationLines" ("Id","CreatedDate","Description","DiscountAmount","HasMobDemobCharge","IncludesAlDhafraCharge","IsDeleted","LineTotal","MobDemobCharge","PricingBasis","Quantity","QuotationId","SortOrder","TaxPercent","UnitRate","EquipmentId","ChargeType") VALUES
('50000000-0000-4000-8000-000000000101',now(),'TST workflow regression line',0,false,false,false,0,0,0,1,'40000000-0000-4000-8000-000000000101',1,5,0,NULL,NULL),
('50000000-0000-4000-8000-000000000102',now(),'TST workflow regression line',0,false,false,false,0,0,0,1,'40000000-0000-4000-8000-000000000102',1,5,0,NULL,NULL),
('50000000-0000-4000-8000-000000000103',now(),'TST workflow regression line',0,false,false,false,0,0,0,1,'40000000-0000-4000-8000-000000000103',1,5,0,NULL,NULL);

COMMIT;

-- Check: 3 quotations in Draft (0), 0 rental orders created from them
SELECT q."QuotationNumber", q."Status",
       (SELECT count(*) FROM "RentalOrders" r WHERE r."QuotationId" = q."Id") AS rental_orders
FROM "Quotations" q
WHERE q."Id" IN ('40000000-0000-4000-8000-000000000101','40000000-0000-4000-8000-000000000102','40000000-0000-4000-8000-000000000103')
ORDER BY 1;
