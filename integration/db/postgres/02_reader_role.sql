-- EasyLift Intelligence - P01 read-only reader role (PostgreSQL)
-- Run as the database owner on easylift_intel_test.
-- Replace PUT_YOUR_OWN_PASSWORD_HERE locally. NEVER commit a real password.
BEGIN;

DO $$
BEGIN
  IF current_database() <> 'easylift_intel_test' THEN
    RAISE EXCEPTION 'STOP: this script may only run on easylift_intel_test (current: %)', current_database();
  END IF;
END $$;

CREATE ROLE easylift_intel_reader LOGIN PASSWORD 'PUT_YOUR_OWN_PASSWORD_HERE'
  NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT;

GRANT CONNECT ON DATABASE easylift_intel_test TO easylift_intel_reader;
GRANT USAGE ON SCHEMA public TO easylift_intel_reader;

GRANT SELECT ON "Quotations", "QuotationLines", "Equipment", "EquipmentCategories",
                "RentalOrders", "RentalOrderLines", "Mobilizations"
  TO easylift_intel_reader;

ALTER ROLE easylift_intel_reader SET default_transaction_read_only = on;

COMMIT;

SELECT table_name, privilege_type
FROM information_schema.role_table_grants
WHERE grantee = 'easylift_intel_reader'
ORDER BY table_name;