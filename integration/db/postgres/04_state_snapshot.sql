-- P01 EL-T17: read-only snapshot of the ERP state, taken before and after a series of previews.
-- Run as the read-only reader (easylift_intel_reader) on the DISPOSABLE database easylift_intel_test.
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
