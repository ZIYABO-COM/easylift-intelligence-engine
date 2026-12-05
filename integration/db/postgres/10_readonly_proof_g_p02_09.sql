-- P02 Step 3 (G-P02-09): proof as the READER after the hardening
-- (psql -U easylift_intel_reader -d easylift_intel_test -f 10_readonly_proof_g_p02_09.sql).
-- Every "must fail" statement runs inside a savepoint and is rolled back; nothing is changed.
\pset pager off
\set ON_ERROR_STOP off
\echo '--- 1. Allowed: the mapped columns (must work)'
SELECT count(*) AS quotations FROM (SELECT "Id", "QuotationNumber", "RevisionNumber", "Status", "CustomerId" FROM "Quotations") q;
SELECT count(*) AS lines FROM (SELECT "Id", "Quantity", "WithDriver", "WithCICPA" FROM "QuotationLines") l;
SELECT count(*) AS units FROM (SELECT "Id", "EquipmentCode", "SourceType", "PlateNumber", "SourceSupplierId" FROM "Equipment") e;
SELECT count(*) AS orders FROM (SELECT "Id", "OrderNumber", "QuotationId", "RentalEndDate" FROM "RentalOrders") o;
SELECT count(*) AS order_lines FROM (SELECT "Id", "EquipmentId" FROM "RentalOrderLines") ol;
SELECT count(*) AS mobilizations FROM (SELECT "Id", "MobilizationDate" FROM "Mobilizations") m;
\echo '--- 2. Must fail: names, rates, totals, whole rows, writes'
BEGIN;
SAVEPOINT a; SELECT "SourceReferenceName" FROM "Equipment" LIMIT 1; ROLLBACK TO SAVEPOINT a;
SAVEPOINT b; SELECT "PayableMonthlyRate" FROM "Equipment" LIMIT 1; ROLLBACK TO SAVEPOINT b;
SAVEPOINT c; SELECT "MonthlyRentalRate" FROM "Equipment" LIMIT 1; ROLLBACK TO SAVEPOINT c;
SAVEPOINT d; SELECT * FROM "Equipment" LIMIT 1; ROLLBACK TO SAVEPOINT d;
SAVEPOINT e; SELECT "GrandTotal" FROM "Quotations" LIMIT 1; ROLLBACK TO SAVEPOINT e;
SAVEPOINT f; SELECT "UnitRate" FROM "QuotationLines" LIMIT 1; ROLLBACK TO SAVEPOINT f;
SAVEPOINT g; SELECT "GrandTotal" FROM "RentalOrders" LIMIT 1; ROLLBACK TO SAVEPOINT g;
SAVEPOINT h; SELECT "CustomerId" FROM "RentalOrders" LIMIT 1; ROLLBACK TO SAVEPOINT h;
SAVEPOINT i; SELECT "UnitRate" FROM "RentalOrderLines" LIMIT 1; ROLLBACK TO SAVEPOINT i;
SAVEPOINT j; UPDATE "Equipment" SET "Status" = "Status"; ROLLBACK TO SAVEPOINT j;
SAVEPOINT k; DELETE FROM "Quotations" WHERE false; ROLLBACK TO SAVEPOINT k;
SAVEPOINT l; INSERT INTO "Mobilizations" ("Id") VALUES (gen_random_uuid()); ROLLBACK TO SAVEPOINT l;
ROLLBACK;
\echo '--- 3. Session is read-only by default'
SHOW default_transaction_read_only;
