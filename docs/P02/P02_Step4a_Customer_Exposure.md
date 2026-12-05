# P02 Step 4a (EL-W02-04, part 1) — Customer exposure

**Status:** implemented; evidence in `docs/P02/evidence/step4a_*`. Part 2 (cost components and known-cost comparison, EL-T10) follows as Step 4b.

## 1. Rule (CVQ P02-E1..E4 fallbacks — same as the ERP Customer Statement, `GetCustomerOutstandingQuery`)

| Item | Rule |
|---|---|
| Invoices | Confirmed, not deleted, of the quotation's customer (draft / cancelled never count) |
| Outstanding per invoice | `GrandTotal − linked receipts − linked credit notes that are Confirmed AND applied` |
| Current outstanding | Sum of **positive** outstanding (an overpaid invoice never reduces exposure) |
| Overdue | Outstanding with a due date **before** the assessment time (UTC, as the ERP); no due date = not overdue (counted and said in the evidence) |
| Not deducted, shown separately | Unallocated receipts of the customer; confirmed credit notes not yet applied |
| Money | Decimal (never floating point), contract string `6000.00`; tax basis `inclusive` (GrandTotal includes tax); currency = company setting, none → AED (ERP default, said in the evidence), invalid → no exposure |
| Advice | None — facts only (P02-E4) |

`ExposureCalculator` is a pure function (clock passed in). Exposure is computed by .NET only: it is **not** sent to the evaluator and does not change any plan (tested).

## 2. Authorization before the read (CVQ P02-F5 fallback: withheld until validated)

`PreviewAccess.CanViewExposure` is true only when **both**:
1. configuration switch `Intelligence:FieldScope:ExposureApproved` = `true` (default **false** = withheld for everyone), and
2. the caller has `Finance.CustomerStatement.View` (existing ERP key).

Otherwise the receivables are **not read**, and the answer has **no** `customerExposure` field (absent ≠ zero). A customer with no open invoices, read completely, is a verified `0.00`.

## 3. Reader access (G-P02-02, exposure part)

`integration/db/postgres/11_reader_grants_finance_p02_step4.sql` (test DB only, guarded): column-level `SELECT` on
`Invoices` (Id, CustomerId, Status, InvoiceDate, DueDate, GrandTotal, IsDeleted), `PaymentsReceived` (Id, CustomerId, InvoiceId, Amount, IsDeleted), `CreditNotes` (Id, CustomerId, InvoiceId, Amount, Status, IsApplied, IsDeleted), `CompanySettings` (Id, Currency, IsDeleted).
Not granted: document numbers, customer PO, notes, terms, reasons, payment mode, references, bank / company identity data, invoice lines, vendor bills, customers.
Proof as the reader: `12_readonly_proof_finance_p02_step4.sql` (12 must-fail reads/writes).

## 4. Contract and UI

- .NET: `CustomerExposureDto` / `MoneyDto` (contract v1 `exposure` / `money`), `AssessmentResultDto.CustomerExposure` omitted from JSON when null.
- React: `CustomerExposure` / `Money` types; a "CUSTOMER EXPOSURE (FACTS ONLY)" line shown only when the field is present; money shown from the string (no floating-point maths).

## 5. Oracle EL-T11 / EL-S06 (hand calculation)

Fixtures `13_test_fixtures_p02_finance.sql`: confirmed 10,000 overdue − receipts 3,000 − confirmed applied credit 1,000 = **6,000.00 current, 6,000.00 overdue**; paid-in-full invoice 4,000 → 0; draft 5,000 and cancelled 2,000 ignored; draft credit 300 not deducted; unallocated receipt 500 and unapplied confirmed credit 700 shown separately.

## 6. Tests

| File | Covers |
|---|---|
| `ExposureTests.cs` | EL-T11 oracle; draft / unapplied credits; cancelled / draft invoices; overpaid; no due date / due now; duplicate receipt; verified zero; not read → no field and no evidence; money format; separate unallocated; never sent to the evaluator; plans unchanged; currency fallback / invalid; JSON field absent |
| `MixedPlanPreviewTests.cs` | EL-T11 on fixtures (6000.00 / 6000.00); absent without permission and plans identical |
| `SupplyReadStoreTests.cs` | Receivables read (2 confirmed invoices, 3 receipts, 3 credit notes); every mapped column granted |

## 7. Limitations

- The approval switch stays off until the field scope (P02-F5) is validated; tests open it explicitly.
- Unallocated receipts / unapplied credits appear in the evidence text only (the v1 `exposure` object has no field for them).
- SQL Server: finance grants not prepared yet (G-P02-10).
