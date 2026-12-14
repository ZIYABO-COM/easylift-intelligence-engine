-- P05 EL-T17 (EL-W05-06): read-only snapshot of the ERP business records the extension preview reads, taken before and
-- after a series of previews. Same method as 04_state_snapshot.sql (P01 - P04): run on the DISPOSABLE database
-- easylift_intel_test as postgres in a READ-ONLY session (PGOPTIONS=-c default_transaction_read_only=on) with
-- ON_ERROR_STOP, as p05_step6_regression.ps1 does. Not a fixture (no number): it changes nothing.
-- Output: one line per table: table | row count | md5 of every row (ordered by Id),
--         plus one line with the database-wide write counters (inserted | updated + deleted rows).
SELECT 'RentalOrders' AS t, count(*) AS n, md5(coalesce(string_agg(x::text, '|' ORDER BY x."Id"), '')) AS h FROM "RentalOrders" x
UNION ALL SELECT 'RentalOrderLines', count(*), md5(coalesce(string_agg(x::text, '|' ORDER BY x."Id"), '')) FROM "RentalOrderLines" x
UNION ALL SELECT 'Equipment', count(*), md5(coalesce(string_agg(x::text, '|' ORDER BY x."Id"), '')) FROM "Equipment" x
UNION ALL SELECT 'Mobilizations', count(*), md5(coalesce(string_agg(x::text, '|' ORDER BY x."Id"), '')) FROM "Mobilizations" x
UNION ALL SELECT 'SubRentalOrders', count(*), md5(coalesce(string_agg(x::text, '|' ORDER BY x."Id"), '')) FROM "SubRentalOrders" x
UNION ALL SELECT 'Invoices', count(*), md5(coalesce(string_agg(x::text, '|' ORDER BY x."Id"), '')) FROM "Invoices" x
UNION ALL SELECT 'InvoiceLines', count(*), md5(coalesce(string_agg(x::text, '|' ORDER BY x."Id"), '')) FROM "InvoiceLines" x
UNION ALL SELECT 'Customers', count(*), md5(coalesce(string_agg(x::text, '|' ORDER BY x."Id"), '')) FROM "Customers" x
UNION ALL SELECT 'Quotations', count(*), md5(coalesce(string_agg(x::text, '|' ORDER BY x."Id"), '')) FROM "Quotations" x
UNION ALL SELECT 'QuotationLines', count(*), md5(coalesce(string_agg(x::text, '|' ORDER BY x."Id"), '')) FROM "QuotationLines" x
UNION ALL SELECT 'db_write_counters', coalesce(sum(n_tup_ins), 0)::bigint, (coalesce(sum(n_tup_upd), 0) + coalesce(sum(n_tup_del), 0))::text
          FROM pg_stat_user_tables WHERE schemaname = 'public';
