-- P04 Step 4: proof as the READER (psql -U easylift_intel_reader -d easylift_intel_test -f 25_readonly_proof_p04_costs.sql).
-- Expected: section 1 works; section 2 = 5 "permission denied" (reads) + 2 "read-only transaction" (writes).
\pset pager off
\set ON_ERROR_STOP off
\echo '--- 1. Allowed: the vendor-bill cost columns and the P02 collection columns (must work)'
SELECT count(*) AS vendor_bills FROM (SELECT "Id", "SubRentalOrderId", "Amount", "Status" FROM "VendorBills") v;
SELECT count(*) AS receipts FROM (SELECT "Id", "InvoiceId", "Amount" FROM "PaymentsReceived") p;
\echo '--- 2. Must fail: bill number, supplier, receipt number, credit reason, whole rows, writes'
BEGIN;
SAVEPOINT a; SELECT "BillNumber" FROM "VendorBills" LIMIT 1; ROLLBACK TO SAVEPOINT a;
SAVEPOINT b; SELECT "SupplierId" FROM "VendorBills" LIMIT 1; ROLLBACK TO SAVEPOINT b;
SAVEPOINT c; SELECT "PaymentNumber" FROM "PaymentsReceived" LIMIT 1; ROLLBACK TO SAVEPOINT c;
SAVEPOINT d; SELECT "Reason" FROM "CreditNotes" LIMIT 1; ROLLBACK TO SAVEPOINT d;
SAVEPOINT e; SELECT * FROM "VendorBills" LIMIT 1; ROLLBACK TO SAVEPOINT e;
SAVEPOINT f; UPDATE "VendorBills" SET "Amount" = "Amount"; ROLLBACK TO SAVEPOINT f;
SAVEPOINT g; DELETE FROM "PaymentsReceived" WHERE false; ROLLBACK TO SAVEPOINT g;
ROLLBACK;
\echo '--- 3. Session is read-only by default'
SHOW default_transaction_read_only;
