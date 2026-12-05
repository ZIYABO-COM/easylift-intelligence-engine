-- P02 Step 2 (EL-W02-02, G-P02-01): column-level read access for investor and supplier projections.
-- Run as the database owner/admin on the DISPOSABLE database easylift_intel_test ONLY.
-- Authorization: P02 Step 1 review (2026-12-05) accepted the reader extension in principle for the isolated
-- engineering test database; test-environment owner: Nabeela (local disposable database).
-- Only the columns needed now. Money columns (UnitRate, TaxPercent, GrandTotal, RateBasis), customer, notes,
-- terms and investor/supplier identities (PartyName, Suppliers, Investors) are NOT granted.
DO $$
BEGIN
  IF current_database() <> 'easylift_intel_test' THEN
    RAISE EXCEPTION 'STOP: this script may only run on easylift_intel_test (current: %)', current_database();
  END IF;
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'easylift_intel_reader') THEN
    RAISE EXCEPTION 'STOP: role easylift_intel_reader does not exist';
  END IF;
END $$;

GRANT SELECT ("Id", "SubRentalOrderNumber", "SupplierId", "Status",
              "RentalStartDate", "RentalEndDate", "ExpectedReturnDate", "ActualReturnDate",
              "LinkedQuotationId", "LinkedSalesOrderId", "LinkedRentalOrderId",
              "EquipmentCategoryId", "PlateNumber", "DriverIncluded", "Quantity", "IsDeleted")
  ON "SubRentalOrders" TO easylift_intel_reader;

GRANT SELECT ("Id", "EquipmentId", "PartyType", "SharePercentage", "IsDeleted")
  ON "EquipmentOwnershipShares" TO easylift_intel_reader;

-- Show the result (column privileges of the reader on the two tables).
SELECT table_name, string_agg(column_name, ', ' ORDER BY column_name) AS readable_columns
FROM information_schema.column_privileges
WHERE grantee = 'easylift_intel_reader' AND table_name IN ('SubRentalOrders', 'EquipmentOwnershipShares')
  AND privilege_type = 'SELECT'
GROUP BY table_name ORDER BY 1;
