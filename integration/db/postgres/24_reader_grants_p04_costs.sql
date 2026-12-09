-- P04 Step 4 (EL-W04-04): vendor bills for the order's attributable costs.
-- Run as the database owner/admin on the DISPOSABLE database easylift_intel_test ONLY.
-- Adds exactly these columns: VendorBills Id, SubRentalOrderId, Amount, Status, IsDeleted.
-- The application reads them ONLY for callers allowed to see costs (switch Intelligence:OrderPerformance:CostsApproved,
-- default off, + Finance.VendorBills.View). Collections use the P02 grants on PaymentsReceived / CreditNotes (11_...).
-- Still NOT granted: BillNumber, SupplierId, BillDate, notes, payments to suppliers.
DO $$
BEGIN
  IF current_database() <> 'easylift_intel_test' THEN
    RAISE EXCEPTION 'STOP: this script may only run on easylift_intel_test (current: %)', current_database();
  END IF;
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'easylift_intel_reader') THEN
    RAISE EXCEPTION 'STOP: role easylift_intel_reader does not exist';
  END IF;
END $$;

GRANT SELECT ("Id", "SubRentalOrderId", "Amount", "Status", "IsDeleted") ON "VendorBills" TO easylift_intel_reader;

SELECT table_name, count(*) AS columns, string_agg(column_name, ', ' ORDER BY column_name) AS readable_columns
FROM information_schema.column_privileges
WHERE grantee = 'easylift_intel_reader' AND privilege_type = 'SELECT' AND table_name = 'VendorBills'
GROUP BY table_name;

-- Rollback (only if needed, as admin):
--   REVOKE SELECT ("Id", "SubRentalOrderId", "Amount", "Status", "IsDeleted") ON "VendorBills" FROM easylift_intel_reader;
