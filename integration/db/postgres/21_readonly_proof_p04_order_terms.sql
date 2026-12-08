-- P04 Step 2b: proof as the READER (psql -U easylift_intel_reader -d easylift_intel_test -f 21_readonly_proof_p04_order_terms.sql).
-- Expected: section 1 works; section 2 = 7 "permission denied" (reads) + 2 "read-only transaction" (writes).
\pset pager off
\set ON_ERROR_STOP off
\echo '--- 1. Allowed: the order-term columns (must work)'
SELECT count(*) AS orders FROM (SELECT "Id", "CustomerId", "RateBasis", "CreatedDate", "UpdatedDate" FROM "RentalOrders") o;
SELECT count(*) AS lines FROM (SELECT "Id", "SortOrder", "Quantity", "UnitRate", "TaxPercent", "Description" FROM "RentalOrderLines") l;
\echo '--- 2. Must fail: notes, terms text, totals, site, line totals / discounts, whole rows, writes'
BEGIN;
SAVEPOINT a; SELECT "Notes" FROM "RentalOrders" LIMIT 1; ROLLBACK TO SAVEPOINT a;
SAVEPOINT b; SELECT "Terms" FROM "RentalOrders" LIMIT 1; ROLLBACK TO SAVEPOINT b;
SAVEPOINT c; SELECT "GrandTotal" FROM "RentalOrders" LIMIT 1; ROLLBACK TO SAVEPOINT c;
SAVEPOINT d; SELECT "CustomerSiteId" FROM "RentalOrders" LIMIT 1; ROLLBACK TO SAVEPOINT d;
SAVEPOINT e; SELECT "LineTotal" FROM "RentalOrderLines" LIMIT 1; ROLLBACK TO SAVEPOINT e;
SAVEPOINT f; SELECT "DiscountAmount" FROM "RentalOrderLines" LIMIT 1; ROLLBACK TO SAVEPOINT f;
SAVEPOINT g; SELECT * FROM "RentalOrders" LIMIT 1; ROLLBACK TO SAVEPOINT g;
SAVEPOINT h; UPDATE "RentalOrderLines" SET "UnitRate" = "UnitRate"; ROLLBACK TO SAVEPOINT h;
SAVEPOINT i; DELETE FROM "RentalOrders" WHERE false; ROLLBACK TO SAVEPOINT i;
ROLLBACK;
\echo '--- 3. Session is read-only by default'
SHOW default_transaction_read_only;
