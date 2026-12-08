using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Orders;
using EasyLift.Domain.Enums;
using EasyLift.Infrastructure.Intelligence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P04 EL-W04-02: order terms read as the read-only reader from easylift_intel_test, using the P04 fixtures
/// (integration/db/postgres/19_test_fixtures_p04_order_performance.sql) and the P04 grants (20_...).
/// Needs EASYLIFT_INTEL_READER_CS.
/// </summary>
public sealed class OrderTermsReadTests : IDisposable
{
    private static readonly Guid Ro01 = Guid.Parse("43000000-0000-4000-8000-000000000001");
    private static readonly Guid Ro08 = Guid.Parse("43000000-0000-4000-8000-000000000008");
    private static readonly Guid Ro16 = Guid.Parse("43000000-0000-4000-8000-000000000016");
    private static readonly Guid Customer = Guid.Parse("41000000-0000-4000-8000-000000000001");
    private static readonly Guid Unit01 = Guid.Parse("42000000-0000-4000-8000-000000000001");
    private static readonly Guid Unit08 = Guid.Parse("42000000-0000-4000-8000-000000000008");
    private static readonly Guid Unit88 = Guid.Parse("42000000-0000-4000-8000-000000000088");
    private static readonly DateOnly Feb15 = new(2027, 2, 15);

    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly IIntelligenceOrderReadStore _orders;
    private readonly IIntelligenceReadStore _p01;

    public OrderTermsReadTests()
    {
        var cs = Environment.GetEnvironmentVariable("EASYLIFT_INTEL_READER_CS");
        if (string.IsNullOrWhiteSpace(cs))
            throw new InvalidOperationException("Set EASYLIFT_INTEL_READER_CS to the reader connection string for easylift_intel_test.");
        if (!cs.Contains("easylift_intel_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("STOP: these tests may only run on easylift_intel_test.");
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:IntelligenceReader"] = cs })
            .Build();
        var services = new ServiceCollection();
        services.AddIntelligenceReadAccess(config, "PostgreSQL");
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
        _orders = _scope.ServiceProvider.GetRequiredService<IIntelligenceOrderReadStore>();
        _p01 = _scope.ServiceProvider.GetRequiredService<IIntelligenceReadStore>();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    [Fact]
    public async Task Reads_the_current_terms_of_an_order_inside_one_snapshot()
    {
        var o = await _p01.InSnapshotAsync(ct => _orders.GetOrderTermsAsync(Ro01, ct), CancellationToken.None);

        Assert.NotNull(o);
        Assert.Equal("TP4-RO-01", o!.OrderNumber);
        Assert.Equal(Customer, o.CustomerId);
        Assert.Equal(RentalOrderStatus.Active, o.Status);
        Assert.Equal(RateBasis.Monthly, o.RateBasis);
        var line = Assert.Single(o.Lines);
        Assert.Equal((1, (Guid?)Unit01, 1m, 30000m, 5m), (line.SortOrder, line.EquipmentId, line.Quantity, line.UnitRate, line.TaxPercent));
    }

    [Fact]
    public async Task Two_unit_order_gives_two_obligations_in_sort_order()
    {
        var o = await _orders.GetOrderTermsAsync(Ro08, CancellationToken.None);
        Assert.Equal(new[] { Unit08, Unit88 }, o!.Lines.Select(l => l.EquipmentId!.Value));

        var ob = EffectiveObligationBuilder.Build(o, null, null, Feb15).Obligation!;
        Assert.Equal(2, ob.Obligations.Count);
        Assert.All(ob.Obligations, x => Assert.Null(Assert.Single(x.Segments).PreState));
    }

    [Fact]
    public async Task Trip_order_from_the_fixture_is_not_assessable()
    {
        var o = await _orders.GetOrderTermsAsync(Ro16, CancellationToken.None);
        Assert.Equal(RateBasis.Trip, o!.RateBasis);
        var seg = Assert.Single(Assert.Single(EffectiveObligationBuilder.Build(o, null, null, Feb15).Obligation!.Obligations).Segments);
        Assert.Equal("not_assessable", seg.PreState);
    }

    [Fact]
    public async Task Unknown_order_is_null()
        => Assert.Null(await _orders.GetOrderTermsAsync(Guid.Parse("43000000-0000-4000-8000-0000000000ff"), CancellationToken.None));
}
