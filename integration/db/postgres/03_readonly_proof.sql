-- EasyLift Intelligence - P01 EL-T16 read-only proof
-- Run while LOGGED IN AS easylift_intel_reader on easylift_intel_test.
-- Run 1: as is (both locks on).
-- Run 2: first run   SET default_transaction_read_only = off;   on its own,
--        then run this script again (proves the GRANT list alone refuses writes).
-- Expected: A = OK, B to F = REFUSED (good). Any "FAIL" line = defect.
DO $$
DECLARE n int;
BEGIN
  SELECT count(*) INTO n FROM "Equipment" WHERE "EquipmentCode" LIKE 'TST-%';
  RAISE NOTICE 'A. READ Equipment: OK (% rows)', n;

  BEGIN
    PERFORM count(*) FROM "Customers";
    RAISE NOTICE 'B. READ Customers: FAIL - it was allowed';
  EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'B. READ Customers: REFUSED (good) - %', SQLERRM;
  END;

  BEGIN
    INSERT INTO "EquipmentCategories" ("Id","CreatedDate","IsActive","IsDeleted","Name")
    VALUES ('29999999-0000-4000-8000-000000000001', now(), true, false, 'TST hack');
    RAISE NOTICE 'C. INSERT: FAIL - it was allowed';
  EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'C. INSERT: REFUSED (good) - %', SQLERRM;
  END;

  BEGIN
    UPDATE "Quotations" SET "Status" = 0 WHERE "QuotationNumber" = 'TST-QT-0001';
    RAISE NOTICE 'D. UPDATE: FAIL - it was allowed';
  EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'D. UPDATE: REFUSED (good) - %', SQLERRM;
  END;

  BEGIN
    DELETE FROM "Mobilizations" WHERE "Id" = '80000000-0000-4000-8000-000000000001';
    RAISE NOTICE 'E. DELETE: FAIL - it was allowed';
  EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'E. DELETE: REFUSED (good) - %', SQLERRM;
  END;

  BEGIN
    EXECUTE 'CREATE TABLE public.intel_hack (id int)';
    RAISE NOTICE 'F. CREATE TABLE: FAIL - it was allowed';
  EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'F. CREATE TABLE: REFUSED (good) - %', SQLERRM;
  END;
END $$;

SELECT current_user AS logged_in_as,
       current_database() AS database,
       current_setting('transaction_read_only') AS read_only;