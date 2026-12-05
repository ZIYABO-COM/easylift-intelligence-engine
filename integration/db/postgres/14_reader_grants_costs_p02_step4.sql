-- P02 Step 4b (EL-W02-04, G-P02-02 cost part): supplier rate columns for the known-cost comparison.
-- Run as the database owner/admin on the DISPOSABLE database easylift_intel_test ONLY.
-- Adds exactly three columns of SubRentalOrders. The application reads them ONLY for callers allowed to see costs
-- (approval switch Intelligence:FieldScope:CostsApproved + Finance.VendorBills.View).
-- Still NOT granted: GrandTotal, CustomerId, CustomerSiteId, EquipmentDescription, Notes, TermsAndConditions, OrderDate,
-- supplier / investor identities, vendor bills, owner payable (Equipment.PayableMonthlyRate).
-- Note: after this script, line "a" of 07_readonly_proof_p02_step2.sql (SELECT "UnitRate") is EXPECTED to succeed;
-- its other must-fail lines are unchanged. 15_readonly_proof_costs_p02_step4.sql is the current proof.
DO $$
BEGIN
  IF current_database() <> 'easylift_intel_test' THEN
    RAISE EXCEPTION 'STOP: this script may only run on easylift_intel_test (current: %)', current_database();
  END IF;
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'easylift_intel_reader') THEN
    RAISE EXCEPTION 'STOP: role easylift_intel_reader does not exist';
  END IF;
END $$;

GRANT SELECT ("RateBasis", "UnitRate", "TaxPercent") ON "SubRentalOrders" TO easylift_intel_reader;

SELECT table_name, count(*) AS columns, string_agg(column_name, ', ' ORDER BY column_name) AS readable_columns
FROM information_schema.column_privileges
WHERE grantee = 'easylift_intel_reader' AND privilege_type = 'SELECT' AND table_name = 'SubRentalOrders'
GROUP BY table_name;

-- Rollback (only if needed, as admin):
--   REVOKE SELECT ("RateBasis", "UnitRate", "TaxPercent") ON "SubRentalOrders" FROM easylift_intel_reader;
