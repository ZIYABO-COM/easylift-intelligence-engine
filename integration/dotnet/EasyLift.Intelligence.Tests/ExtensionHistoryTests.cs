using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Extensions;
using EasyLift.Application.Features.Intelligence.Orders;
using EasyLift.Application.Features.Intelligence.Quotations;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P05 EL-W05-04 (contract §3.10): history = the accepted P04 result of the same order and caller, summarised, never
/// recomputed or extrapolated; P04 scope unchanged; P04 failure does not hide the conflict result.
/// </summary>
public sealed class ExtensionHistoryTests
{
    private static MoneyDto M(string amount, string tax = "inclusive") => new() { Amount = amount, Currency = "AED", TaxBasis = tax };

    private static StateCountsDto Counts(int alternate = 1, int open = 2) => new()
    {
        NotAssessable = 0, PeriodOpen = open, ReconciliationRequired = 0, CoveredConfirmed = 0,
        CoveredAlternate = alternate, PendingDraft = 0, VerifiedGap = 0
    };

    private static OrderPerformanceResultDto P04(List<PublicCollectionDto>? collections = null, PublicCostsDto? costs = null,
        List<string>? limitations = null) => new()
    {
        CorrelationId = "00000000-0000-4000-8000-000000000001",
        Order = new OrderAnchorDto
        {
            OrderId = "f5400000-0000-4000-8000-000000000001", OrderNumber = "TP5-RO-01", Stamp = "2026-12-11T00:00:00Z",
            AssessedAt = "2026-12-20T06:00:00Z", RateBasis = "Monthly", WindowSource = "order_period",
            Window = new DateWindowDto { StartDate = "2026-11-01", EndDateExclusive = "2027-02-01" }
        },
        Obligations = new List<PublicObligationDto>(),
        BillingSummary = new BillingSummaryDto
        {
            Counts = Counts(), UnlinkedInvoiceIds = new List<string>(), OverlappingInvoiceIds = new List<string>()
        },
        Collections = collections,
        Costs = costs,
        Limitations = limitations ?? new List<string> { "historical_terms_unavailable", "billing_schedule_unconfirmed" },
        Evidence = new List<PublicOrderEvidenceDto>()
    };

    [Fact]
    public void El_s11_history_copies_the_p04_counts_and_window()
    {
        var h = ExtensionHistoryBuilder.FromP04(new PreviewOutcome(200, P04()), null);
        Assert.Equal("shown", h.Availability);
        Assert.Equal("current_term_only", h.Basis);
        Assert.Equal(("2026-11-01", "2027-02-01"), (h.Window!.StartDate, h.Window.EndDateExclusive));
        Assert.Equal((1, 2), (h.BillingCounts!.CoveredAlternate, h.BillingCounts.PeriodOpen));
        Assert.Null(h.CollectionsTotals);          // P04 amounts not in scope -> not shown here either
        Assert.Null(h.KnownCosts);
        Assert.Null(h.MissingCostComponents);
        Assert.Equal(new[] { "historical_terms_unavailable", "billing_schedule_unconfirmed" }, h.P04Limitations!);
    }

    [Fact]
    public void Collections_are_summed_from_p04_values_only()
    {
        var rows = new List<PublicCollectionDto>
        {
            new() { InvoiceId = "E5", Invoiced = M("43051.05"), Paid = M("10000.00"), CreditsApplied = M("0.00") },
            new() { InvoiceId = "E6", Invoiced = M("1000.00"), Paid = M("0.50"), CreditsApplied = M("100.00") }
        };
        var t = ExtensionHistoryBuilder.FromP04(new PreviewOutcome(200, P04(rows)), null).CollectionsTotals!;
        Assert.Equal(("44051.05", "10000.50", "100.00"), (t.Invoiced.Amount, t.Paid.Amount, t.CreditsApplied.Amount));
        Assert.Equal(("AED", "inclusive"), (t.Invoiced.Currency, t.Invoiced.TaxBasis));
    }

    [Fact]
    public void Mixed_currencies_are_not_summed()
    {
        var rows = new List<PublicCollectionDto>
        {
            new() { InvoiceId = "E5", Invoiced = M("1.00"), Paid = M("1.00"), CreditsApplied = M("0.00") },
            new() { InvoiceId = "E6", Invoiced = new MoneyDto { Amount = "1.00", Currency = "USD", TaxBasis = "inclusive" }, Paid = M("0.00"), CreditsApplied = M("0.00") }
        };
        Assert.Null(ExtensionHistoryBuilder.FromP04(new PreviewOutcome(200, P04(rows)), null).CollectionsTotals);
    }

    [Fact]
    public void Costs_are_shown_only_where_p04_shows_them_with_missing_components()
    {
        var costs = new PublicCostsDto
        {
            KnownAttributable = new List<KnownCostDto>(),
            MissingComponents = new List<MissingComponentDto>
            {
                new() { Component = "owned_unit_cost_unattributed", EvidenceIds = new List<string> { "E3" } },
                new() { Component = "expense_not_allocated", EvidenceIds = new List<string>() }
            }
        };
        var h = ExtensionHistoryBuilder.FromP04(new PreviewOutcome(200, P04(costs: costs)), "AED");
        Assert.Equal(("0.00", "AED"), (h.KnownCosts!.Amount, h.KnownCosts.Currency));
        Assert.Equal(new[] { "owned_unit_cost_unattributed", "expense_not_allocated" }, h.MissingCostComponents!);

        var known = new PublicCostsDto
        {
            KnownAttributable = new List<KnownCostDto>
            {
                new() { EvidenceId = "E7", Amount = M("18000.00", "exclusive"), Status = "confirmed" },
                new() { EvidenceId = "E8", Amount = M("500.25", "exclusive"), Status = "paid" }
            },
            MissingComponents = new List<MissingComponentDto>()
        };
        Assert.Equal("18500.25", ExtensionHistoryBuilder.FromP04(new PreviewOutcome(200, P04(costs: known)), "AED").KnownCosts!.Amount);
    }

    [Theory]
    [InlineData(409)]
    [InlineData(503)]
    [InlineData(404)]
    public void P04_failure_makes_history_unavailable_without_values(int status)
    {
        var h = ExtensionHistoryBuilder.FromP04(new PreviewOutcome(status, new ProblemDto
        {
            CorrelationId = Guid.Empty, Code = "temporarily_unavailable", Message = "x"
        }), "AED");
        Assert.Equal("unavailable", h.Availability);
        Assert.Null(h.BillingCounts);
        Assert.Null(h.Window);
    }

    [Fact]
    public void Unknown_p04_limitations_are_not_passed_on()
    {
        var h = ExtensionHistoryBuilder.FromP04(new PreviewOutcome(200, P04(limitations: new List<string> { "historical_terms_unavailable", "something_new" })), null);
        Assert.Equal(new[] { "historical_terms_unavailable" }, h.P04Limitations!);
    }

    // ── ReadAsync: who is asked, with what ──

    private sealed class FakeP04 : IOrderPerformancePreviewService
    {
        public int Calls;
        public string? Body;
        public Func<PreviewOutcome> Answer = () => new PreviewOutcome(200, P04());
        public Task<PreviewOutcome> PreviewAsync(Guid orderId, string requestBody, OrderPerformanceAccess access, CancellationToken ct)
        {
            Calls++;
            Body = requestBody;
            return Task.FromResult(Answer());
        }
    }

    private sealed class FakeFinance : IIntelligenceFinanceReadStore
    {
        public int CurrencyReads;
        public Task<string?> GetCompanyCurrencyAsync(CancellationToken ct) { CurrencyReads++; return Task.FromResult<string?>("AED"); }
        public Task<CustomerReceivables> GetCustomerReceivablesAsync(Guid customerId, CancellationToken ct)
            => throw new NotSupportedException();
    }

    private static readonly OrderPerformanceAccess Broad = new(true, true, true, true, false, false);

    [Fact]
    public async Task Caller_without_the_p04_permission_gets_not_in_scope_and_p04_is_not_called()
    {
        var p04 = new FakeP04();
        var h = await ExtensionHistoryBuilder.ReadAsync(p04, new FakeFinance(), Guid.NewGuid(), "2026-12-11T00:00:00Z", null, CancellationToken.None);
        Assert.Equal("not_in_scope", h.Availability);
        Assert.Equal(0, p04.Calls);
    }

    [Fact]
    public async Task P04_is_asked_for_the_same_order_version_and_the_default_window()
    {
        var p04 = new FakeP04();
        var finance = new FakeFinance();
        var h = await ExtensionHistoryBuilder.ReadAsync(p04, finance, Guid.NewGuid(), "2026-12-11T00:00:00Z", Broad, CancellationToken.None);
        Assert.Equal("shown", h.Availability);
        Assert.Equal("""{"kind":"order_performance_request","schemaVersion":"1.0","expectedStamp":"2026-12-11T00:00:00Z","window":null}""", p04.Body);
        Assert.Equal(0, finance.CurrencyReads);   // no cost section from P04 -> no currency read
    }

    [Fact]
    public async Task P04_exception_is_unavailable_history_not_a_failed_preview()
    {
        var p04 = new FakeP04 { Answer = () => throw new EvaluatorUnavailableException("down") };
        var h = await ExtensionHistoryBuilder.ReadAsync(p04, new FakeFinance(), Guid.NewGuid(), "2026-12-11T00:00:00Z", Broad, CancellationToken.None);
        Assert.Equal("unavailable", h.Availability);
    }
}
