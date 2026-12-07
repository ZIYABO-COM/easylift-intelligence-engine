-- P01 EL-T17: read-only snapshot of the ERP state, taken before and after a series of previews.
-- Run on the DISPOSABLE database easylift_intel_test as postgres in a READ-ONLY session
-- (PGOPTIONS=-c default_transaction_read_only=on) with ON_ERROR_STOP, as p01_step6_regression.ps1 does.
-- P03 F-P03-06: it must NOT run as easylift_intel_reader. Since the G-P02-09 column grants the reader cannot read whole
-- rows, the query fails, and without ON_ERROR_STOP psql still exits 0 - the EL-T17 rows were silently omitted.
-- Historical note: the P02 Step 6 runtime reports ran it as the reader and therefore contain no EL-T17 rows.
-- Output: one line per table: table | row count | md5 of every row (ordered by Id),
--         plus one line with the database-wide write counters (inserted | updated + deleted rows).
SELECT 'Quotations' AS t, count(*) AS n, md5(coalesce(string_agg(x::text, '|' ORDER BY x."Id"), '')) AS h FROM "Quotations" x
UNION ALL SELECT 'QuotationLines', count(*), md5(coalesce(string_agg(x::text, '|' ORDER BY x."Id"), '')) FROM "QuotationLines" x
UNION ALL SELECT 'Equipment', count(*), md5(coalesce(string_agg(x::text, '|' ORDER BY x."Id"), '')) FROM "Equipment" x
UNION ALL SELECT 'RentalOrders', count(*), md5(coalesce(string_agg(x::text, '|' ORDER BY x."Id"), '')) FROM "RentalOrders" x
UNION ALL SELECT 'RentalOrderLines', count(*), md5(coalesce(string_agg(x::text, '|' ORDER BY x."Id"), '')) FROM "RentalOrderLines" x
UNION ALL SELECT 'Mobilizations', count(*), md5(coalesce(string_agg(x::text, '|' ORDER BY x."Id"), '')) FROM "Mobilizations" x
UNION ALL SELECT 'db_write_counters', coalesce(sum(n_tup_ins), 0)::bigint, (coalesce(sum(n_tup_upd), 0) + coalesce(sum(n_tup_del), 0))::text
          FROM pg_stat_user_tables WHERE schemaname = 'public';
