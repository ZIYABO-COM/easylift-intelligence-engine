-- P04 Step 2b (EL-W04-02): order-term columns for the effective obligation (contract docs/P04/P04_Order_Performance_Contract_v1.md).
-- Run as the database owner/admin on the DISPOSABLE database easylift_intel_test ONLY.
-- Adds exactly these columns (the others of these tables were granted in 09_reader_grants_hardening_g_p02_09.sql):
--   RentalOrders:     CustomerId, RateBasis, CreatedDate, UpdatedDate
--   RentalOrderLines: SortOrder, Quantity, UnitRate, TaxPercent, Description
-- UnitRate / TaxPercent are read for the line-copy proof (contract section 3a); the application sends rates out of .NET
-- only for callers with the amounts approval switch + Finance.Invoices.View.
-- Still NOT granted: RentalOrders Notes, Terms, totals, site, delivery / installation fields; RentalOrderLines LineTotal,
-- DiscountAmount, ItemId.
DO $$
BEGIN
  IF current_database() <> 'easylift_intel_test' THEN
    RAISE EXCEPTION 'STOP: this script may only run on easylift_intel_test (current: %)', current_database();
  END IF;
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'easylift_intel_reader') THEN
    RAISE EXCEPTION 'STOP: role easylift_intel_reader does not exist';
  END IF;
END $$;

GRANT SELECT ("CustomerId", "RateBasis", "CreatedDate", "UpdatedDate") ON "RentalOrders" TO easylift_intel_reader;
GRANT SELECT ("SortOrder", "Quantity", "UnitRate", "TaxPercent", "Description") ON "RentalOrderLines" TO easylift_intel_reader;

SELECT table_name, count(*) AS columns, string_agg(column_name, ', ' ORDER BY column_name) AS readable_columns
FROM information_schema.column_privileges
WHERE grantee = 'easylift_intel_reader' AND privilege_type = 'SELECT' AND table_name IN ('RentalOrders', 'RentalOrderLines')
GROUP BY table_name ORDER BY table_name;

-- Rollback (only if needed, as admin):
--   REVOKE SELECT ("CustomerId", "RateBasis", "CreatedDate", "UpdatedDate") ON "RentalOrders" FROM easylift_intel_reader;
--   REVOKE SELECT ("SortOrder", "Quantity", "UnitRate", "TaxPercent", "Description") ON "RentalOrderLines" FROM easylift_intel_reader;
