-- P02 Step 4b: proof as the READER (psql -U easylift_intel_reader -d easylift_intel_test -f 15_readonly_proof_costs_p02_step4.sql).
\pset pager off
\set ON_ERROR_STOP off
\echo '--- 1. Allowed: the three rate columns (must work)'
SELECT count(*) AS rates FROM (SELECT "Id", "RateBasis", "UnitRate", "TaxPercent" FROM "SubRentalOrders") r;
\echo '--- 2. Must fail: other money / identity columns, owner payable, vendor bills, whole rows, writes'
BEGIN;
SAVEPOINT a; SELECT "GrandTotal" FROM "SubRentalOrders" LIMIT 1; ROLLBACK TO SAVEPOINT a;
SAVEPOINT b; SELECT "CustomerId" FROM "SubRentalOrders" LIMIT 1; ROLLBACK TO SAVEPOINT b;
SAVEPOINT c; SELECT "EquipmentDescription" FROM "SubRentalOrders" LIMIT 1; ROLLBACK TO SAVEPOINT c;
SAVEPOINT d; SELECT "Notes" FROM "SubRentalOrders" LIMIT 1; ROLLBACK TO SAVEPOINT d;
SAVEPOINT e; SELECT * FROM "SubRentalOrders" LIMIT 1; ROLLBACK TO SAVEPOINT e;
SAVEPOINT f; SELECT "PayableMonthlyRate" FROM "Equipment" LIMIT 1; ROLLBACK TO SAVEPOINT f;
SAVEPOINT g; SELECT count(*) FROM "VendorBills"; ROLLBACK TO SAVEPOINT g;
SAVEPOINT h; SELECT "Name" FROM "Suppliers" LIMIT 1; ROLLBACK TO SAVEPOINT h;
SAVEPOINT i; UPDATE "SubRentalOrders" SET "UnitRate" = "UnitRate"; ROLLBACK TO SAVEPOINT i;
SAVEPOINT j; DELETE FROM "SubRentalOrders" WHERE false; ROLLBACK TO SAVEPOINT j;
ROLLBACK;
\echo '--- 3. Session is read-only by default'
SHOW default_transaction_read_only;
