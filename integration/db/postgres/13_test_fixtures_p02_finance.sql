-- P02 Step 4 (EL-W02-04): synthetic receivables for the TST customer (EL-S06 oracle) on easylift_intel_test ONLY.
-- Run as postgres AFTER 01_test_fixtures.sql. Synthetic data only (IDs c0000000-…, d0000000-…, e0000000-…).
-- Hand calculation (independent oracle, assessment clock 3 Dec 2026):
--   TST-INV-01 confirmed 10,000, due 15 Nov 2026 (overdue): receipts 3,000 linked; credit 1,000 confirmed+applied
--                -> outstanding 6,000 (overdue). A draft credit note of 300 on it is NOT deducted.
--   TST-INV-02 confirmed 4,000, due 31 Jan 2027: fully paid 4,000 -> 0, not listed.
--   TST-INV-03 draft 5,000 and TST-INV-04 cancelled 2,000 -> ignored.
--   Unallocated receipt 500 and confirmed-but-unapplied credit note 700 -> shown separately, NOT deducted.
--   Expected: current outstanding 6,000.00 AED, overdue 6,000.00 AED; 1 invoice with a balance, 1 overdue.
DO $$
BEGIN
  IF current_database() <> 'easylift_intel_test' THEN
    RAISE EXCEPTION 'STOP: this script may only run on easylift_intel_test (current: %)', current_database();
  END IF;
  IF NOT EXISTS (SELECT 1 FROM "Customers" WHERE "Id" = '10000000-0000-4000-8000-000000000001') THEN
    RAISE EXCEPTION 'STOP: load 01_test_fixtures.sql first';
  END IF;
  IF EXISTS (SELECT 1 FROM "Invoices" WHERE "Id" = 'c0000000-0000-4000-8000-000000000001') THEN
    RAISE EXCEPTION 'STOP: P02 finance fixtures are already loaded';
  END IF;
END $$;

BEGIN;

-- Invoices: Status Draft=0, Confirmed=1, Cancelled=2; SourceType Direct=0
INSERT INTO "Invoices" ("Id","CreatedDate","CustomerId","GrandTotal","InvoiceDate","InvoiceNumber","IsDeleted","SourceType","Status","SubTotal","TaxAmount","DueDate") VALUES
('c0000000-0000-4000-8000-000000000001','2026-10-16 00:00:00+00','10000000-0000-4000-8000-000000000001',10000,'2026-10-16 00:00:00+00','TST-INV-01',false,0,1,9523.81,476.19,'2026-11-15 00:00:00+00'),
('c0000000-0000-4000-8000-000000000002','2026-11-20 00:00:00+00','10000000-0000-4000-8000-000000000001',4000,'2026-11-20 00:00:00+00','TST-INV-02',false,0,1,3809.52,190.48,'2027-01-31 00:00:00+00'),
('c0000000-0000-4000-8000-000000000003','2026-11-25 00:00:00+00','10000000-0000-4000-8000-000000000001',5000,'2026-11-25 00:00:00+00','TST-INV-03',false,0,0,4761.90,238.10,'2026-11-26 00:00:00+00'),
('c0000000-0000-4000-8000-000000000004','2026-10-01 00:00:00+00','10000000-0000-4000-8000-000000000001',2000,'2026-10-01 00:00:00+00','TST-INV-04',false,0,2,1904.76,95.24,'2026-10-15 00:00:00+00');

-- Receipts: PaymentMode BankTransfer=1
INSERT INTO "PaymentsReceived" ("Id","Amount","CreatedDate","CustomerId","IsDeleted","PaymentDate","PaymentMode","PaymentNumber","InvoiceId") VALUES
('d0000000-0000-4000-8000-000000000001',3000,'2026-11-01 00:00:00+00','10000000-0000-4000-8000-000000000001',false,'2026-11-01 00:00:00+00',1,'TST-PR-01','c0000000-0000-4000-8000-000000000001'),
('d0000000-0000-4000-8000-000000000002',4000,'2026-11-28 00:00:00+00','10000000-0000-4000-8000-000000000001',false,'2026-11-28 00:00:00+00',1,'TST-PR-02','c0000000-0000-4000-8000-000000000002'),
('d0000000-0000-4000-8000-000000000003',500,'2026-11-30 00:00:00+00','10000000-0000-4000-8000-000000000001',false,'2026-11-30 00:00:00+00',1,'TST-PR-03',NULL);

-- Credit notes: Status Draft=0, Confirmed=1
INSERT INTO "CreditNotes" ("Id","Amount","CreatedDate","CreditNoteDate","CreditNoteNumber","CustomerId","IsApplied","IsDeleted","Reason","Status","InvoiceId") VALUES
('e0000000-0000-4000-8000-000000000001',1000,'2026-11-05 00:00:00+00','2026-11-05 00:00:00+00','TST-CN-01','10000000-0000-4000-8000-000000000001',true,false,'TST applied credit',1,'c0000000-0000-4000-8000-000000000001'),
('e0000000-0000-4000-8000-000000000002',300,'2026-11-06 00:00:00+00','2026-11-06 00:00:00+00','TST-CN-02','10000000-0000-4000-8000-000000000001',false,false,'TST draft credit',0,'c0000000-0000-4000-8000-000000000001'),
('e0000000-0000-4000-8000-000000000003',700,'2026-11-07 00:00:00+00','2026-11-07 00:00:00+00','TST-CN-03','10000000-0000-4000-8000-000000000001',false,false,'TST confirmed not applied',1,NULL);

COMMIT;

-- Check: expected 4 / 3 / 3
SELECT 'Invoices' AS t, count(*) FROM "Invoices" WHERE "InvoiceNumber" LIKE 'TST-INV-%'
UNION ALL SELECT 'Receipts', count(*) FROM "PaymentsReceived" WHERE "PaymentNumber" LIKE 'TST-PR-%'
UNION ALL SELECT 'Credit notes', count(*) FROM "CreditNotes" WHERE "CreditNoteNumber" LIKE 'TST-CN-%';
SELECT count(*) AS company_settings_rows, max("Currency") AS currency FROM "CompanySettings" WHERE NOT "IsDeleted";
