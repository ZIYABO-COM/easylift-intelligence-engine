-- P02 Step 5: test-data fix on the DISPOSABLE database easylift_intel_test ONLY. Run as postgres after 08_test_fixtures_p02.sql.
-- Finding F-P02-02: the P01 fixture TST-SUP-01 is a supplier unit (SourceType = Supplier) WITHOUT a supplier
-- (SourceSupplierId NULL). The ERP Equipment list (GetEquipmentQueryHandler) reads e.SourceSupplier!.Name for every
-- supplier unit and fails with "Object reference not set to an instance of an object" (HTTP 500).
-- Real ERP data always has the supplier set by the Equipment form, so the TEST DATA is corrected here; the ERP code is
-- not changed (reported as a finding for the ERP team).
DO $$
BEGIN
  IF current_database() <> 'easylift_intel_test' THEN
    RAISE EXCEPTION 'STOP: this script may only run on easylift_intel_test (current: %)', current_database();
  END IF;
  IF NOT EXISTS (SELECT 1 FROM "Suppliers" WHERE "Id" = '90000000-0000-4000-8000-000000000001') THEN
    RAISE EXCEPTION 'STOP: load 08_test_fixtures_p02.sql first (TST supplier missing)';
  END IF;
END $$;

UPDATE "Equipment"
SET "SourceSupplierId" = '90000000-0000-4000-8000-000000000001'
WHERE "Id" = '30000000-0000-4000-8000-000000000007' AND "SourceSupplierId" IS NULL;

-- Check: no supplier unit without a supplier is left (expected 0).
SELECT count(*) AS supplier_units_without_supplier
FROM "Equipment" WHERE "SourceType" = 1 AND "SourceSupplierId" IS NULL AND NOT "IsDeleted";
