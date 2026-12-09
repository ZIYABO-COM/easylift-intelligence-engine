using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Orders;
using EasyLift.Domain.Enums;
using EasyLift.Infrastructure.Intelligence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P04 EL-W04-04: collections (amount scope) and attributable costs (cost scope), contract section 3 and 7.
/// Pure tests first, then the P04 fixtures (19_...) as the read-only reader, then the EL-T14 differential through the
/// private evaluator (narrow and broad callers get the same coverage states). Needs EASYLIFT_INTEL_READER_CS,
/// EASYLIFT_EVALUATOR_URL and EVALUATOR_SERVICE_TOKEN.
/// </summary>
public sealed class OrderEconomicsTests : IDisposable
{
    private static readonly DateOnly Feb15 = new(2027, 2, 15);
    private static readonly OrderFieldScope Broad = new(true, true, "AED");
    private static readonly Guid Inv01 = Guid.Parse("47000000-0000-4000-8000-000000000001");
    private static readonly Guid Sr1 = Guid.Parse("49000000-0000-4000-8000-000000000001");
    private static readonly Guid Sr2 = Guid.Parse("49000000-0000-4000-8000-000000000002");
    private static readonly Guid Vb1 = Guid.Parse("4a000000-0000-4000-8000-000000000001");

    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly IIntelligenceReadStore _p01;
    private readonly IIntelligenceOrderReadStore _orders;
    private readonly OrderEvaluatorHttpClient _evaluator;

    public OrderEconomicsTests()
    {
        var cs = Environment.GetEnvironmentVariable("EASYLIFT_INTEL_READER_CS");
        var url = Environment.GetEnvironmentVariable("EASYLIFT_EVALUATOR_URL");
        var token = Environment.GetEnvironmentVariable("EVALUATOR_SERVICE_TOKEN");
        if (string.IsNullOrWhiteSpace(cs) || string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("Set EASYLIFT_INTEL_READER_CS, EASYLIFT_EVALUATOR_URL and EVALUATOR_SERVICE_TOKEN.");
        if (!cs.Contains("easylift_intel_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("STOP: these tests may only run on easylift_intel_test.");
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:IntelligenceReader"] = cs })
            .Build();
        var services = new ServiceCollection();
        services.AddIntelligenceReadAccess(config, "PostgreSQL");
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
        _p01 = _scope.ServiceProvider.GetRequiredService<IIntelligenceReadStore>();
        _orders = _scope.ServiceProvider.GetRequiredService<IIntelligenceOrderReadStore>();
        _evaluator = new OrderEvaluatorHttpClient(new HttpClient { BaseAddress = new Uri(url), Timeout = TimeSpan.FromSeconds(5) }, token);
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    private static Guid Order(int n) => Guid.Parse($"43000000-0000-4000-8000-{n:D12}");

    private async Task<(EffectiveObligation Ob, OrderInputBuild Build)> Build(int n, OrderFieldScope scope)
        => await _p01.InSnapshotAsync(async ct =>
        {
            var o = (await _orders.GetOrderTermsAsync(Order(n), ct))!;
            var ob = EffectiveObligationBuilder.Build(o, null, null, Feb15).Obligation!;
            var from = DateTime.SpecifyKind(ob.WindowStart.AddDays(-1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            var to = DateTime.SpecifyKind(ob.WindowEndExclusive.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            var src = await _orders.GetOrderSourcesAsync(o, from, to, ct);
            var econ = await _orders.GetOrderEconomicsAsync(o, src.Invoices.Select(i => i.Id).ToList(), scope.Amounts, scope.Costs, ct);
            return (ob, OrderInputBuilder.Build(ob, src, scope, Guid.Parse("7d3c6f0e-2b1a-4c8e-9f10-5a6b7c8d9e01"),
                new DateTime(2027, 2, 15, 6, 0, 0, DateTimeKind.Utc), Feb15, econ));
        }, CancellationToken.None);

    // ── database: collections ──

    [Fact]
    public async Task S09_invoice_collections_are_aggregated_per_invoice()
    {
        var (_, b) = await Build(1, Broad);
        var c = Assert.Single(b.Economics.Collections);
        Assert.Equal((Inv01, 31500m, 11500m, 500m), (c.InvoiceId, c.Invoiced, c.Paid, c.CreditsApplied));   // not 23,000 / 1,000
        var dto = Assert.Single(b.Input.Collections);
        Assert.Equal(("11500.00", "500.00"), (dto.Paid.Amount, dto.CreditsApplied.Amount));
    }

    [Fact]
    public async Task Collections_are_not_read_or_sent_without_amount_scope()
    {
        var (_, b) = await Build(1, OrderFieldScope.Narrow);
        Assert.Empty(b.Economics.Collections);
        Assert.Empty(b.Input.Collections);
        Assert.False(b.Economics.AmountsInScope);
    }

    // ── database: costs (contract section 9, Costs oracle) ──

    [Fact]
    public async Task Costs_oracle_known_attributable_once_and_missing_sub_rental_named()
    {
        var (_, b) = await Build(17, Broad);
        Assert.Equal(4000m, b.Economics.KnownAttributableCost);
        Assert.Equal(new[] { Vb1 }, b.Economics.AttributedVendorBills);
        var missing = b.Economics.MissingCostComponents.Single(m => m.Component == "sub_rental_without_bill");
        Assert.Equal(new[] { Sr2 }, missing.Refs);
        Assert.Contains(b.Economics.MissingCostComponents, m => m.Component == "owned_unit_cost_unattributed");
        Assert.Contains(b.Economics.MissingCostComponents, m => m.Component == "expense_not_allocated");
        Assert.Equal("complete", b.Input.Completeness.Costs);
        var cost = Assert.Single(b.Input.Costs);
        Assert.Equal(("vendor_bill", "confirmed", "4000.00"), (cost.Kind, cost.Status, cost.Amount!.Amount));
        Assert.Contains(b.Keys.Evidence.Values, e => e == ("sub_rental", Sr1));
    }

    [Fact]
    public async Task Costs_are_not_read_or_sent_without_cost_scope()
    {
        var (_, b) = await Build(17, new OrderFieldScope(true, false, "AED"));
        Assert.Null(b.Economics.KnownAttributableCost);
        Assert.Empty(b.Input.Costs);
        Assert.Empty(b.Input.MissingCostComponents);
        Assert.Equal("not_in_scope", b.Input.Completeness.Costs);
        Assert.DoesNotContain(b.Input.Evidence, e => e.Kind is "vendor_bill" or "sub_rental");
    }

    // ── EL-T14 differential: restricted values are removed BEFORE evaluation and do not change coverage ──

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    [InlineData(11)]
    [InlineData(17)]
    public async Task Narrow_and_broad_callers_get_the_same_coverage(int n)
    {
        var (obN, narrow) = await Build(n, OrderFieldScope.Narrow);
        var (obB, broad) = await Build(n, Broad);
        var a = await _evaluator.EvaluateAsync(narrow.Input, CancellationToken.None);
        var b = await _evaluator.EvaluateAsync(broad.Input, CancellationToken.None);
        Assert.Empty(OrderEvaluationValidator.Validate(narrow.Input, a, obN));
        Assert.Empty(OrderEvaluationValidator.Validate(broad.Input, b, obB));
        Assert.Equal(a.Segments.Select(s => (s.ObligationKey, s.State, string.Join(",", s.ReasonCodes), s.NextCheck)),
                     b.Segments.Select(s => (s.ObligationKey, s.State, string.Join(",", s.ReasonCodes), s.NextCheck)));

        var json = JsonSerializer.Serialize(narrow.Input, IntelligenceJson.Options);
        Assert.DoesNotContain("\"amount\"", json);
        Assert.DoesNotContain("AED", json);
    }

    // ── pure ──

    private static OrderTermsSnapshot PureOrder()
        => new(Order(1), "TP4-RO-01", Guid.Parse("41000000-0000-4000-8000-000000000001"), RentalOrderStatus.Active, RateBasis.Monthly,
               new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2027, 1, 31, 0, 0, 0, DateTimeKind.Utc),
               new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc), null,
               new[] { new OrderTermLineSnapshot(Guid.NewGuid(), 1, Guid.NewGuid(), 1m, 30000m, 5m, "line") });

    [Fact]
    public void Cancelled_bills_are_left_out_and_unknown_status_marks_costs_incomplete()
    {
        var order = PureOrder();
        var ob = EffectiveObligationBuilder.Build(order, null, null, Feb15).Obligation!;
        var src = new OrderSourcesSnapshot(Array.Empty<OrderDeploymentSnapshot>(), Array.Empty<OrderWorkSnapshot>(), Array.Empty<OrderInvoiceSnapshot>(), true);
        var econ = OrderEconomicsSnapshot.None with
        {
            SubRentals = new[] { new OrderSubRentalSnapshot(Sr1), new OrderSubRentalSnapshot(Sr2) },
            VendorBills = new[]
            {
                new OrderVendorBillSnapshot(Vb1, Sr1, 4000m, "Cancelled"),
                new OrderVendorBillSnapshot(Guid.NewGuid(), Sr2, 100m, "SomethingNew")
            }
        };
        var b = OrderInputBuilder.Build(ob, src, Broad, Guid.NewGuid(), DateTime.UtcNow, Feb15, econ);
        Assert.Equal(0m, b.Economics.KnownAttributableCost);
        Assert.Empty(b.Input.Costs);
        Assert.False(b.Economics.CostsComplete);
        Assert.Equal("failed", b.Input.Completeness.Costs);
        // SR1's only bill is cancelled -> SR1 has no bill; SR2's bill status is unknown -> not counted as billed either.
        Assert.Equal(new[] { Sr1, Sr2 }, b.Economics.MissingCostComponents.Single(m => m.Component == "sub_rental_without_bill").Refs);
    }

    [Fact]
    public void A_draft_bill_is_listed_but_is_not_a_known_cost()
    {
        var ob = EffectiveObligationBuilder.Build(PureOrder(), null, null, Feb15).Obligation!;
        var src = new OrderSourcesSnapshot(Array.Empty<OrderDeploymentSnapshot>(), Array.Empty<OrderWorkSnapshot>(), Array.Empty<OrderInvoiceSnapshot>(), true);
        var econ = OrderEconomicsSnapshot.None with
        {
            SubRentals = new[] { new OrderSubRentalSnapshot(Sr1) },
            VendorBills = new[] { new OrderVendorBillSnapshot(Vb1, Sr1, 4000m, "Draft") }
        };
        var b = OrderInputBuilder.Build(ob, src, Broad, Guid.NewGuid(), DateTime.UtcNow, Feb15, econ);
        Assert.Equal(0m, b.Economics.KnownAttributableCost);
        Assert.Empty(b.Economics.AttributedVendorBills);
        Assert.Equal("draft", Assert.Single(b.Input.Costs).Status);
        Assert.Equal(new[] { Sr1 }, b.Economics.MissingCostComponents.Single(m => m.Component == "sub_rental_without_bill").Refs);
    }

    [Fact]
    public void A_bill_listed_twice_is_counted_once()
    {
        var ob = EffectiveObligationBuilder.Build(PureOrder(), null, null, Feb15).Obligation!;
        var src = new OrderSourcesSnapshot(Array.Empty<OrderDeploymentSnapshot>(), Array.Empty<OrderWorkSnapshot>(), Array.Empty<OrderInvoiceSnapshot>(), true);
        var bill = new OrderVendorBillSnapshot(Vb1, Sr1, 4000m, "Paid");
        var econ = OrderEconomicsSnapshot.None with
        {
            SubRentals = new[] { new OrderSubRentalSnapshot(Sr1) },
            VendorBills = new[] { bill, bill }
        };
        var b = OrderInputBuilder.Build(ob, src, Broad, Guid.NewGuid(), DateTime.UtcNow, Feb15, econ);
        Assert.Equal(4000m, b.Economics.KnownAttributableCost);
        Assert.Equal("paid", Assert.Single(b.Input.Costs).Status);
        Assert.DoesNotContain(b.Economics.MissingCostComponents, m => m.Component == "sub_rental_without_bill");
    }

    [Fact]
    public void No_scope_means_no_currency_no_amounts_and_not_in_scope()
    {
        var ob = EffectiveObligationBuilder.Build(PureOrder(), null, null, Feb15).Obligation!;
        var src = new OrderSourcesSnapshot(Array.Empty<OrderDeploymentSnapshot>(), Array.Empty<OrderWorkSnapshot>(), Array.Empty<OrderInvoiceSnapshot>(), true);
        var b = OrderInputBuilder.Build(ob, src, new OrderFieldScope(true, true, null), Guid.NewGuid(), DateTime.UtcNow, Feb15, OrderEconomicsSnapshot.None);
        Assert.False(b.Economics.AmountsInScope);   // no company currency -> amounts are not shown (fail closed)
        Assert.False(b.Economics.CostsInScope);
        Assert.Equal("not_in_scope", b.Input.Completeness.Costs);
    }
}
