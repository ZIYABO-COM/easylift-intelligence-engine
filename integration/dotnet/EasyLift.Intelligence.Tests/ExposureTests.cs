using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Domain.Enums;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P02 EL-W02-04: customer exposure (EL-T11 / EL-S06). Pure tests: no database, no evaluator.
/// Expected values are worked out by hand from the scenario (independent oracle).
/// </summary>
public sealed class ExposureTests
{
    private static readonly Guid Customer = Guid.Parse("10000000-0000-4000-8000-0000000000aa");
    private static readonly DateTime Now = new(2026, 12, 3, 6, 0, 0, DateTimeKind.Utc);
    private static int _n;

    private static Guid Id() => Guid.Parse($"f0000000-0000-4000-8000-{Interlocked.Increment(ref _n):D12}");

    private static InvoiceSnapshot Inv(decimal total, DateTime? due, InvoiceStatus status = InvoiceStatus.Confirmed)
        => new(Id(), status, Now.AddDays(-40), due, total);

    private static PaymentSnapshot Pay(decimal amount, Guid? invoice) => new(Id(), Customer, invoice, amount);

    private static CreditNoteSnapshot Cn(decimal amount, Guid? invoice, CreditNoteStatus status = CreditNoteStatus.Confirmed, bool applied = true)
        => new(Id(), invoice, amount, status, applied);

    private static CustomerReceivables R(IEnumerable<InvoiceSnapshot> inv, IEnumerable<PaymentSnapshot>? pay = null,
        IEnumerable<CreditNoteSnapshot>? cn = null, string? currency = "AED")
        => new(Customer, inv.ToList(), (pay ?? []).ToList(), (cn ?? []).ToList(), currency);

    [Fact]
    public void EL_T11_S06_outstanding_6000_overdue_6000_unallocated_500_kept_separate()
    {
        // Confirmed invoice 10,000 (overdue) - linked receipts 3,000 - confirmed applied credit 1,000 = 6,000.
        var inv = Inv(10000m, Now.AddDays(-18));
        var f = ExposureCalculator.Compute(R(new[] { inv },
            new[] { Pay(3000m, inv.Id), Pay(500m, null) },
            new[] { Cn(1000m, inv.Id) }), Now);

        Assert.Equal(6000m, f.CurrentOutstanding);
        Assert.Equal(6000m, f.OverdueOutstanding);
        Assert.Equal(500m, f.UnallocatedReceipts);     // not deducted
        Assert.Equal((1, 1), (f.InvoicesWithBalance, f.OverdueInvoices));
    }

    [Fact]
    public void Draft_or_unapplied_credit_notes_are_not_deducted()
    {
        var inv = Inv(1000m, Now.AddDays(5));
        var f = ExposureCalculator.Compute(R(new[] { inv }, null, new[]
        {
            Cn(300m, inv.Id, CreditNoteStatus.Draft, applied: false),
            Cn(200m, inv.Id, CreditNoteStatus.Confirmed, applied: false),
            Cn(700m, null, CreditNoteStatus.Confirmed, applied: false)
        }), Now);

        Assert.Equal(1000m, f.CurrentOutstanding);
        Assert.Equal(0m, f.OverdueOutstanding);                 // due in 5 days
        Assert.Equal(900m, f.UnappliedConfirmedCredits);        // 200 + 700, shown separately
    }

    [Fact]
    public void Cancelled_and_draft_invoices_never_count()
    {
        var f = ExposureCalculator.Compute(R(new[]
        {
            Inv(5000m, Now.AddDays(-1), InvoiceStatus.Draft),
            Inv(2000m, Now.AddDays(-1), InvoiceStatus.Cancelled)
        }), Now);
        Assert.Equal((0m, 0m, 0), (f.CurrentOutstanding, f.OverdueOutstanding, f.InvoicesWithBalance));
    }

    [Fact]
    public void Fully_paid_or_overpaid_invoices_are_not_negative_exposure()
    {
        var a = Inv(4000m, Now.AddDays(-1));
        var b = Inv(1000m, Now.AddDays(-1));
        var f = ExposureCalculator.Compute(R(new[] { a, b }, new[] { Pay(4000m, a.Id), Pay(1500m, b.Id) }), Now);
        Assert.Equal(0m, f.CurrentOutstanding);                 // the 500 overpayment does not reduce exposure
        Assert.Equal(0, f.InvoicesWithBalance);
    }

    [Fact]
    public void No_due_date_is_not_overdue_and_due_exactly_now_is_not_overdue()
    {
        var f = ExposureCalculator.Compute(R(new[] { Inv(100m, null), Inv(50m, Now) }), Now);
        Assert.Equal(150m, f.CurrentOutstanding);
        Assert.Equal(0m, f.OverdueOutstanding);
        Assert.Equal(1, f.InvoicesWithoutDueDate);
    }

    [Fact]
    public void A_receipt_counted_twice_by_the_read_is_used_once()
    {
        var inv = Inv(1000m, null);
        var p = Pay(400m, inv.Id);
        Assert.Equal(600m, ExposureCalculator.Compute(R(new[] { inv }, new[] { p, p }), Now).CurrentOutstanding);
    }

    [Fact]
    public void Customer_without_invoices_has_a_verified_zero()
    {
        // A complete read with no confirmed invoices IS zero (EL-S08: verified zero is a distinct state from "not read").
        var f = ExposureCalculator.Compute(R(Array.Empty<InvoiceSnapshot>()), Now);
        Assert.Equal(0m, f.CurrentOutstanding);
    }

    // ── Builder / public answer ──

    private static BuiltAssessment Build(CustomerReceivables? receivables)
    {
        var unit = new EquipmentSnapshot(Guid.NewGuid(), "A", "A", Guid.NewGuid(), VehicleSourceType.Own, EquipmentStatus.Available, true);
        var q = new QuotationSnapshot(Guid.NewGuid(), "QT-T", 0, QuotationStatus.Approved, QuotationType.Rental, null, Customer,
            new[] { new QuotationLineSnapshot(Guid.NewGuid(), 1, unit.Id, 1, null, "crane") });
        var facts = new PreviewFacts(q, null, new[] { unit }, new List<OrderCommitmentSnapshot>(), new List<MobilizationSnapshot>())
        {
            Receivables = receivables
        };
        return OwnedFleetProjectionBuilder.Build(facts, new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 20), Now, Guid.NewGuid(),
            new PreviewAccess(true, true, true));
    }

    private static CustomerReceivables S06()
    {
        var inv = Inv(10000m, Now.AddDays(-18));
        return R(new[] { inv }, new[] { Pay(3000m, inv.Id), Pay(500m, null) }, new[] { Cn(1000m, inv.Id) });
    }

    [Fact]
    public void Not_read_means_no_exposure_field_and_no_exposure_evidence()
    {
        var b = Build(null);
        Assert.Null(b.Exposure);
        Assert.DoesNotContain(b.Evidence, e => e.EvidenceId == OwnedFleetProjectionBuilder.ExposureEvidenceId);
    }

    [Fact]
    public void Exposure_is_money_in_contract_format_with_inclusive_tax()
    {
        var x = Build(S06()).Exposure!;
        Assert.Equal(("6000.00", "AED", "inclusive"), (x.CurrentOutstanding.Amount, x.CurrentOutstanding.Currency, x.CurrentOutstanding.TaxBasis));
        Assert.Equal("6000.00", x.OverdueOutstanding.Amount);
        Assert.Equal("2026-12-03T06:00:00Z", x.AsOfUtc);
        Assert.Equal(new[] { OwnedFleetProjectionBuilder.ExposureEvidenceId }, x.EvidenceIds);
    }

    [Fact]
    public void Evidence_shows_the_unallocated_receipt_separately_and_gives_no_credit_advice()
    {
        var b = Build(S06());
        var label = b.Evidence.Single(e => e.EvidenceId == OwnedFleetProjectionBuilder.ExposureEvidenceId).Label;
        Assert.Contains("unallocated receipts AED 500.00", label);
        Assert.Contains("no credit advice", label);
    }

    [Fact]
    public void Exposure_never_reaches_the_evaluator()
    {
        var b = Build(S06());
        Assert.DoesNotContain(b.Input.Evidence, e => e.EvidenceId == OwnedFleetProjectionBuilder.ExposureEvidenceId);
        var input = JsonSerializer.Serialize(b.Input, IntelligenceJson.Options);
        Assert.DoesNotContain("6000.00", input);
        Assert.DoesNotContain("exposure", input, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Exposure_does_not_change_the_plans()
    {
        // Correlation IDs differ per build; everything else in the evaluator input must be identical.
        static string Strip(string json) => System.Text.RegularExpressions.Regex.Replace(
            json, "\"(correlationId|assessmentKey)\":\"[^\"]*\"", "");

        Assert.Equal(Strip(JsonSerializer.Serialize(Build(null).Input, IntelligenceJson.Options)),
                     Strip(JsonSerializer.Serialize(Build(S06()).Input, IntelligenceJson.Options)));
    }

    [Fact]
    public void Missing_company_currency_uses_AED_and_says_so_invalid_currency_withholds_exposure()
    {
        var r = S06();
        var none = Build(r with { CompanyCurrency = null });
        Assert.Equal("AED", none.Exposure!.CurrentOutstanding.Currency);
        Assert.Contains("ERP default", none.Evidence.Single(e => e.EvidenceId == "e-exposure").Label);

        var bad = Build(r with { CompanyCurrency = "dirham" });
        Assert.Null(bad.Exposure);
        Assert.Equal("missing", bad.Evidence.Single(e => e.EvidenceId == "e-exposure").Kind);
    }

    [Fact]
    public void Json_has_no_customerExposure_field_when_not_shown()
    {
        var withOut = new AssessmentResultDto
        {
            CorrelationId = Guid.Empty, AssessedAt = "2026-12-03T06:00:00Z", RuleVersion = "EL-QUOTE-1.0",
            QuotationId = Guid.Empty, QuotationRevision = 0, AssessmentState = "insufficient_evidence", ServiceWindow = null,
            Requirements = new(), Plans = new(), Economics = new PublicEconomicsDto { State = "unavailable", KnownCosts = new(), Limitations = new() },
            Limitations = new(), NextAction = null, Evidence = new()
        };
        Assert.DoesNotContain("customerExposure", JsonSerializer.Serialize(withOut, IntelligenceJson.Options));

        var with = new AssessmentResultDto
        {
            CorrelationId = withOut.CorrelationId, AssessedAt = withOut.AssessedAt, RuleVersion = withOut.RuleVersion,
            QuotationId = withOut.QuotationId, QuotationRevision = 0, AssessmentState = withOut.AssessmentState, ServiceWindow = null,
            Requirements = new(), Plans = new(), Economics = withOut.Economics, Limitations = new(), NextAction = null, Evidence = new(),
            CustomerExposure = Build(S06()).Exposure
        };
        var json = JsonSerializer.Serialize(with, IntelligenceJson.Options);
        Assert.Contains("\"customerExposure\":{\"asOfUtc\":\"2026-12-03T06:00:00Z\",\"currentOutstanding\":{\"amount\":\"6000.00\",\"currency\":\"AED\",\"taxBasis\":\"inclusive\"}", json);
    }
}
