-- P06 Step 3 (EL-W06-03): one column for the portfolio-queue candidate selection (contract §3.2, §4.5 fallback).
-- Run as the database owner/admin on the DISPOSABLE database easylift_intel_test ONLY.
-- Adds exactly this column (the other queue columns were granted in 09_reader_grants_hardening_g_p02_09.sql):
--   Quotations: ValidUntil   (open-quotation filter and the labelled ordering fallback decisionDateBasis = valid_until;
--                             never used as rental-availability evidence, G-P06-01)
-- Still NOT granted: Quotations totals, discounts, notes, terms, QuotationDate, customer contact fields.
DO $$
BEGIN
  IF current_database() <> 'easylift_intel_test' THEN
    RAISE EXCEPTION 'STOP: this script may only run on easylift_intel_test (current: %)', current_database();
  END IF;
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'easylift_intel_reader') THEN
    RAISE EXCEPTION 'STOP: role easylift_intel_reader does not exist';
  END IF;
END $$;

GRANT SELECT ("ValidUntil") ON "Quotations" TO easylift_intel_reader;

-- Check: Quotations now has 9 readable columns incl. ValidUntil; still no table-level privilege.
SELECT table_name, count(*) AS columns, string_agg(column_name, ', ' ORDER BY column_name) AS readable_columns
FROM information_schema.column_privileges
WHERE grantee = 'easylift_intel_reader' AND privilege_type = 'SELECT' AND table_name = 'Quotations'
GROUP BY table_name;
SELECT count(*) AS table_level_privileges_on_quotations
FROM information_schema.table_privileges WHERE grantee = 'easylift_intel_reader' AND table_name = 'Quotations';

-- Rollback (only if needed, as admin):
--   REVOKE SELECT ("ValidUntil") ON "Quotations" FROM easylift_intel_reader;
