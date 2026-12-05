-- P02 Step 3 (G-P02-09): least-privilege hardening of the P01 reader grants.
-- Replaces the TABLE-level SELECT on the six P01 tables with COLUMN-level SELECT on exactly the columns the
-- Intelligence read model maps (IntelligenceReadDbContext, P01 + P02). Nothing else changes.
-- Run as the database owner/admin on the DISPOSABLE database easylift_intel_test ONLY.
-- Authorization: P02 Step 2 review (2026-12-05), G-P02-09 "approved in principle" for the isolated test database.
-- Not for shared or production databases without environment-owner authorization.
DO $$
BEGIN
  IF current_database() <> 'easylift_intel_test' THEN
    RAISE EXCEPTION 'STOP: this script may only run on easylift_intel_test (current: %)', current_database();
  END IF;
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'easylift_intel_reader') THEN
    RAISE EXCEPTION 'STOP: role easylift_intel_reader does not exist';
  END IF;
END $$;

BEGIN;

REVOKE SELECT ON "Quotations", "QuotationLines", "Equipment", "RentalOrders", "RentalOrderLines", "Mobilizations"
  FROM easylift_intel_reader;

GRANT SELECT ("Id", "QuotationNumber", "RevisionNumber", "Status", "QuotationType", "OriginalQuotationId",
              "CustomerId", "IsDeleted")
  ON "Quotations" TO easylift_intel_reader;

GRANT SELECT ("Id", "QuotationId", "SortOrder", "EquipmentId", "Quantity", "ChargeType", "Description",
              "IsDeleted", "WithDriver", "WithCICPA")
  ON "QuotationLines" TO easylift_intel_reader;

GRANT SELECT ("Id", "EquipmentCode", "Name", "CategoryId", "SourceType", "Status", "IsActive", "IsDeleted",
              "SourceSupplierId", "PlateNumber")
  ON "Equipment" TO easylift_intel_reader;

GRANT SELECT ("Id", "OrderNumber", "Status", "RentalStartDate", "RentalEndDate", "PlannedReturnDate",
              "IsDeleted", "QuotationId")
  ON "RentalOrders" TO easylift_intel_reader;

GRANT SELECT ("Id", "RentalOrderId", "EquipmentId", "IsDeleted")
  ON "RentalOrderLines" TO easylift_intel_reader;

GRANT SELECT ("Id", "EquipmentId", "RentalOrderId", "MobilizationDate", "DemobilizationDate", "Status", "IsDeleted")
  ON "Mobilizations" TO easylift_intel_reader;

COMMIT;

-- Result: table-level privileges left (must be none for these tables) and readable columns per table.
SELECT table_name, privilege_type AS table_level_privilege
FROM information_schema.table_privileges
WHERE grantee = 'easylift_intel_reader'
  AND table_name IN ('Quotations','QuotationLines','Equipment','RentalOrders','RentalOrderLines','Mobilizations')
ORDER BY 1, 2;

SELECT table_name, count(*) AS columns, string_agg(column_name, ', ' ORDER BY column_name) AS readable_columns
FROM information_schema.column_privileges
WHERE grantee = 'easylift_intel_reader' AND privilege_type = 'SELECT'
GROUP BY table_name ORDER BY 1;

-- Rollback (only if needed, as admin): restore the P01 table-level grants.
--   GRANT SELECT ON "Quotations", "QuotationLines", "Equipment", "RentalOrders", "RentalOrderLines", "Mobilizations"
--     TO easylift_intel_reader;
