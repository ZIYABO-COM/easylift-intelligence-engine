-- P04 Step 3: proof as the READER (psql -U easylift_intel_reader -d easylift_intel_test -f 23_readonly_proof_p04_reconciliation.sql).
-- Expected: section 1 works; section 2 = 7 "permission denied" (reads) + 2 "read-only transaction" (writes).
\pset pager off
\set ON_ERROR_STOP off
\echo '--- 1. Allowed: the reconciliation columns (must work)'
SELECT count(*) AS timesheets FROM (SELECT "Id", "MobilizationId", "PeriodMonth", "PeriodYear", "Status" FROM "Timesheets") t;
SELECT count(*) AS invoices FROM (SELECT "Id", "SourceType", "SourceId", "RentalStartDate", "RentalEndDate" FROM "Invoices") i;
SELECT count(*) AS invoice_lines FROM (SELECT "Id", "InvoiceId", "SortOrder", "Quantity", "UnitRate", "TaxPercent" FROM "InvoiceLines") l;
\echo '--- 2. Must fail: invoice number / subtotal, line text / totals, hours, whole rows, writes'
BEGIN;
SAVEPOINT a; SELECT "InvoiceNumber" FROM "Invoices" LIMIT 1; ROLLBACK TO SAVEPOINT a;
SAVEPOINT b; SELECT "SubTotal" FROM "Invoices" LIMIT 1; ROLLBACK TO SAVEPOINT b;
SAVEPOINT c; SELECT "Description" FROM "InvoiceLines" LIMIT 1; ROLLBACK TO SAVEPOINT c;
SAVEPOINT d; SELECT "LineTotal" FROM "InvoiceLines" LIMIT 1; ROLLBACK TO SAVEPOINT d;
SAVEPOINT e; SELECT "HoursWorked" FROM "TimesheetLines" LIMIT 1; ROLLBACK TO SAVEPOINT e;
SAVEPOINT f; SELECT * FROM "Timesheets" LIMIT 1; ROLLBACK TO SAVEPOINT f;
SAVEPOINT g; SELECT * FROM "InvoiceLines" LIMIT 1; ROLLBACK TO SAVEPOINT g;
SAVEPOINT h; UPDATE "InvoiceLines" SET "UnitRate" = "UnitRate"; ROLLBACK TO SAVEPOINT h;
SAVEPOINT i; DELETE FROM "Timesheets" WHERE false; ROLLBACK TO SAVEPOINT i;
ROLLBACK;
\echo '--- 3. Session is read-only by default'
SHOW default_transaction_read_only;
