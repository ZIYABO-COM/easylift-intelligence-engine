using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Domain.Enums;

namespace EasyLift.Application.Features.Intelligence.Quotations;

/// <summary>Customer exposure facts (decimal, never rounded). Facts only — no credit advice (CVQ P02-E4).</summary>
public sealed record ExposureFacts(
    decimal CurrentOutstanding,
    decimal OverdueOutstanding,
    int InvoicesWithBalance,
    int OverdueInvoices,
    int InvoicesWithoutDueDate,
    decimal UnallocatedReceipts,
    decimal UnappliedConfirmedCredits);

/// <summary>
/// P02 EL-W02-04: .NET equivalent of the ERP Customer Statement (GetCustomerOutstandingQuery), CVQ P02-E1..E3 fallbacks.
/// Pure function: the clock is passed in (the assessment time), so the same facts always give the same result.
///   per confirmed invoice: outstanding = GrandTotal − linked receipts − linked Confirmed AND applied credit notes;
///   current = sum of POSITIVE outstanding; overdue = those with a due date before "now" (UTC); no due date = not overdue.
///   Unallocated receipts and unapplied confirmed credit notes are NOT deducted; they are reported separately.
/// Cancelled / draft invoices and draft credit notes never count (the read already keeps confirmed invoices only;
/// checked again here).
/// </summary>
public static class ExposureCalculator
{
    public static ExposureFacts Compute(CustomerReceivables r, DateTime nowUtc)
    {
        var invoices = r.Invoices.Where(i => i.Status == InvoiceStatus.Confirmed)
            .GroupBy(i => i.Id).Select(g => g.First()).ToList();
        var ids = invoices.Select(i => i.Id).ToHashSet();

        var payments = r.Payments.GroupBy(p => p.Id).Select(g => g.First()).ToList();
        var credits = r.CreditNotes.GroupBy(c => c.Id).Select(g => g.First()).ToList();

        var paid = payments.Where(p => p.InvoiceId is Guid id && ids.Contains(id))
            .GroupBy(p => p.InvoiceId!.Value).ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));
        var credited = credits.Where(c => c.InvoiceId is Guid id && ids.Contains(id)
                                          && c.Status == CreditNoteStatus.Confirmed && c.IsApplied)
            .GroupBy(c => c.InvoiceId!.Value).ToDictionary(g => g.Key, g => g.Sum(c => c.Amount));

        decimal current = 0m, overdue = 0m;
        int withBalance = 0, overdueCount = 0, noDueDate = 0;
        foreach (var i in invoices)
        {
            var outstanding = i.GrandTotal - paid.GetValueOrDefault(i.Id) - credited.GetValueOrDefault(i.Id);
            if (outstanding <= 0) continue;
            withBalance++;
            current += outstanding;
            if (i.DueDateUtc is null) { noDueDate++; continue; }
            if (i.DueDateUtc.Value < nowUtc) { overdue += outstanding; overdueCount++; }
        }

        var unallocated = payments.Where(p => p.InvoiceId is null && p.CustomerId == r.CustomerId).Sum(p => p.Amount);
        var unapplied = credits.Where(c => c.Status == CreditNoteStatus.Confirmed && !c.IsApplied).Sum(c => c.Amount);

        return new ExposureFacts(current, overdue, withBalance, overdueCount, noDueDate, unallocated, unapplied);
    }
}
