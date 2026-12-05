-- P02 Step 4: proof as the READER (psql -U easylift_intel_reader -d easylift_intel_test -f 12_readonly_proof_finance_p02_step4.sql).
-- Every "must fail" statement runs inside a savepoint and is rolled back; nothing is changed.
\pset pager off
\set ON_ERROR_STOP off
\echo '--- 1. Allowed: granted columns (must work)'
SELECT count(*) AS invoices FROM (SELECT "Id", "CustomerId", "Status", "DueDate", "GrandTotal" FROM "Invoices") i;
SELECT count(*) AS receipts FROM (SELECT "Id", "InvoiceId", "Amount" FROM "PaymentsReceived") p;
SELECT count(*) AS credit_notes FROM (SELECT "Id", "InvoiceId", "Amount", "Status", "IsApplied" FROM "CreditNotes") c;
SELECT count(*) AS settings FROM (SELECT "Id", "Currency" FROM "CompanySettings") s;
\echo '--- 2. Must fail: numbers, notes, identity, bank data, lines, vendor bills, whole rows, writes'
BEGIN;
SAVEPOINT a; SELECT "InvoiceNumber" FROM "Invoices" LIMIT 1; ROLLBACK TO SAVEPOINT a;
SAVEPOINT b; SELECT "Notes" FROM "Invoices" LIMIT 1; ROLLBACK TO SAVEPOINT b;
SAVEPOINT c; SELECT * FROM "Invoices" LIMIT 1; ROLLBACK TO SAVEPOINT c;
SAVEPOINT d; SELECT "ReferenceNumber" FROM "PaymentsReceived" LIMIT 1; ROLLBACK TO SAVEPOINT d;
SAVEPOINT e; SELECT "Reason" FROM "CreditNotes" LIMIT 1; ROLLBACK TO SAVEPOINT e;
SAVEPOINT f; SELECT "BankAccountNumber" FROM "CompanySettings" LIMIT 1; ROLLBACK TO SAVEPOINT f;
SAVEPOINT g; SELECT "Name" FROM "Customers" LIMIT 1; ROLLBACK TO SAVEPOINT g;
SAVEPOINT h; SELECT count(*) FROM "InvoiceLines"; ROLLBACK TO SAVEPOINT h;
SAVEPOINT i; SELECT count(*) FROM "VendorBills"; ROLLBACK TO SAVEPOINT i;
SAVEPOINT j; UPDATE "Invoices" SET "Status" = "Status"; ROLLBACK TO SAVEPOINT j;
SAVEPOINT k; DELETE FROM "PaymentsReceived" WHERE false; ROLLBACK TO SAVEPOINT k;
SAVEPOINT l; INSERT INTO "CreditNotes" ("Id") VALUES (gen_random_uuid()); ROLLBACK TO SAVEPOINT l;
ROLLBACK;
\echo '--- 3. Session is read-only by default'
SHOW default_transaction_read_only;
