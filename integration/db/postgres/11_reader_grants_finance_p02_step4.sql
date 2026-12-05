-- P02 Step 4 (EL-W02-04, G-P02-02): column-level read access for customer exposure.
-- Run as the database owner/admin on the DISPOSABLE database easylift_intel_test ONLY.
-- Authorization: P02 Step 1 / Step 2 reviews — finance reader grants introduced at EL-W02-04, column-level, with proofs.
-- Only what the Customer Statement rule needs: amounts, dates, statuses and links. NOT granted: invoice / receipt /
-- credit-note numbers, customer PO, notes, terms, reasons, payment mode, references, bank or company identity data,
-- invoice lines, vendor bills.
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

GRANT SELECT ("Id", "CustomerId", "Status", "InvoiceDate", "DueDate", "GrandTotal", "IsDeleted")
  ON "Invoices" TO easylift_intel_reader;

GRANT SELECT ("Id", "CustomerId", "InvoiceId", "Amount", "IsDeleted")
  ON "PaymentsReceived" TO easylift_intel_reader;

GRANT SELECT ("Id", "CustomerId", "InvoiceId", "Amount", "Status", "IsApplied", "IsDeleted")
  ON "CreditNotes" TO easylift_intel_reader;

GRANT SELECT ("Id", "Currency", "IsDeleted")
  ON "CompanySettings" TO easylift_intel_reader;

COMMIT;

SELECT table_name, count(*) AS columns, string_agg(column_name, ', ' ORDER BY column_name) AS readable_columns
FROM information_schema.column_privileges
WHERE grantee = 'easylift_intel_reader' AND privilege_type = 'SELECT'
  AND table_name IN ('Invoices', 'PaymentsReceived', 'CreditNotes', 'CompanySettings')
GROUP BY table_name ORDER BY 1;

SELECT count(*) AS table_level_privileges_on_finance_tables
FROM information_schema.table_privileges
WHERE grantee = 'easylift_intel_reader'
  AND table_name IN ('Invoices', 'PaymentsReceived', 'CreditNotes', 'CompanySettings');

-- Rollback (only if needed, as admin):
--   REVOKE SELECT ON "Invoices", "PaymentsReceived", "CreditNotes", "CompanySettings" FROM easylift_intel_reader;
