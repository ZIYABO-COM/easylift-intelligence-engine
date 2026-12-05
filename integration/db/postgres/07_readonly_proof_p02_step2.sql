-- P02 Step 2: proof as the READER (psql -U easylift_intel_reader -d easylift_intel_test -f 07_readonly_proof_p02_step2.sql).
-- Every "must fail" statement runs inside a savepoint and is rolled back; nothing is changed.
\pset pager off
\set ON_ERROR_STOP off
\echo '--- 1. Allowed: granted columns (must work)'
SELECT count(*) AS sub_rentals, min("Status") AS any_status FROM "SubRentalOrders";
SELECT count(*) AS shares FROM (SELECT "EquipmentId", "PartyType", "SharePercentage" FROM "EquipmentOwnershipShares") s;
\echo '--- 2. Must fail: money and identity columns, unrelated tables, writes'
BEGIN;
SAVEPOINT a; SELECT "UnitRate" FROM "SubRentalOrders" LIMIT 1; ROLLBACK TO SAVEPOINT a;
SAVEPOINT b; SELECT "GrandTotal" FROM "SubRentalOrders" LIMIT 1; ROLLBACK TO SAVEPOINT b;
SAVEPOINT c; SELECT "CustomerId" FROM "SubRentalOrders" LIMIT 1; ROLLBACK TO SAVEPOINT c;
SAVEPOINT d; SELECT * FROM "SubRentalOrders" LIMIT 1; ROLLBACK TO SAVEPOINT d;
SAVEPOINT e; SELECT "PartyName" FROM "EquipmentOwnershipShares" LIMIT 1; ROLLBACK TO SAVEPOINT e;
SAVEPOINT f; SELECT "Name" FROM "Suppliers" LIMIT 1; ROLLBACK TO SAVEPOINT f;
SAVEPOINT g; SELECT "Name" FROM "Investors" LIMIT 1; ROLLBACK TO SAVEPOINT g;
SAVEPOINT h; UPDATE "SubRentalOrders" SET "Status" = "Status"; ROLLBACK TO SAVEPOINT h;
SAVEPOINT i; DELETE FROM "EquipmentOwnershipShares" WHERE false; ROLLBACK TO SAVEPOINT i;
SAVEPOINT j; INSERT INTO "EquipmentOwnershipShares" ("Id") VALUES (gen_random_uuid()); ROLLBACK TO SAVEPOINT j;
ROLLBACK;
\echo '--- 3. Session is read-only by default'
SHOW default_transaction_read_only;
