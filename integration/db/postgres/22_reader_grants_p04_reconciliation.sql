-- P04 Step 3 (EL-W04-03): reconciliation sources for the order-performance assessment.
-- Run as the database owner/admin on the DISPOSABLE database easylift_intel_test ONLY.
-- Adds exactly these columns:
--   Timesheets:   Id, MobilizationId, PeriodMonth, PeriodYear, Status, IsDeleted   (no hours, rates, notes)
--   Invoices:     SourceType, SourceId, RentalStartDate, RentalEndDate             (others granted in 11_...)
--   InvoiceLines: Id, InvoiceId, SortOrder, Quantity, UnitRate, TaxPercent, IsDeleted  (typed line copy, contract 3a)
-- Still NOT granted: InvoiceNumber, SubTotal, TaxAmount, notes and terms of Invoices; Description, LineTotal and
-- equipment / plate text of InvoiceLines; TimesheetLines (hours) entirely.
DO $$
BEGIN
  IF current_database() <> 'easylift_intel_test' THEN
    RAISE EXCEPTION 'STOP: this script may only run on easylift_intel_test (current: %)', current_database();
  END IF;
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'easylift_intel_reader') THEN
    RAISE EXCEPTION 'STOP: role easylift_intel_reader does not exist';
  END IF;
END $$;

GRANT SELECT ("Id", "MobilizationId", "PeriodMonth", "PeriodYear", "Status", "IsDeleted") ON "Timesheets" TO easylift_intel_reader;
GRANT SELECT ("SourceType", "SourceId", "RentalStartDate", "RentalEndDate") ON "Invoices" TO easylift_intel_reader;
GRANT SELECT ("Id", "InvoiceId", "SortOrder", "Quantity", "UnitRate", "TaxPercent", "IsDeleted") ON "InvoiceLines" TO easylift_intel_reader;

SELECT table_name, count(*) AS columns, string_agg(column_name, ', ' ORDER BY column_name) AS readable_columns
FROM information_schema.column_privileges
WHERE grantee = 'easylift_intel_reader' AND privilege_type = 'SELECT' AND table_name IN ('Timesheets', 'Invoices', 'InvoiceLines')
GROUP BY table_name ORDER BY table_name;

-- Rollback (only if needed, as admin):
--   REVOKE SELECT ("Id", "MobilizationId", "PeriodMonth", "PeriodYear", "Status", "IsDeleted") ON "Timesheets" FROM easylift_intel_reader;
--   REVOKE SELECT ("SourceType", "SourceId", "RentalStartDate", "RentalEndDate") ON "Invoices" FROM easylift_intel_reader;
--   REVOKE SELECT ("Id", "InvoiceId", "SortOrder", "Quantity", "UnitRate", "TaxPercent", "IsDeleted") ON "InvoiceLines" FROM easylift_intel_reader;
