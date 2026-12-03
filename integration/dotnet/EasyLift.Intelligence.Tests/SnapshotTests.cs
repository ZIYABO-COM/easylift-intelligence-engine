using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Infrastructure.Intelligence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>P01 review item R2-F: all reads of one preview see one consistent, read-only snapshot.</summary>
public sealed class SnapshotTests : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    public SnapshotTests()
    {
        var cs = Environment.GetEnvironmentVariable("EASYLIFT_INTEL_READER_CS");
        if (string.IsNullOrWhiteSpace(cs) || !cs.Contains("easylift_intel_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Set EASYLIFT_INTEL_READER_CS to the reader connection string for easylift_intel_test.");
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:IntelligenceReader"] = cs })
            .Build();
        var services = new ServiceCollection();
        services.AddIntelligenceReadAccess(config, "PostgreSQL");
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    [Fact]
    public async Task All_reads_run_in_one_repeatable_read_read_only_transaction()
    {
        var store = _scope.ServiceProvider.GetRequiredService<IIntelligenceReadStore>();
        var db = _scope.ServiceProvider.GetRequiredService<IntelligenceReadDbContext>();

        var (isolation, readOnly, firstMoment, secondMoment) = await store.InSnapshotAsync(async ct =>
        {
            var iso = await db.Database.SqlQueryRaw<string>("SELECT current_setting('transaction_isolation') AS \"Value\"").SingleAsync(ct);
            var ro = await db.Database.SqlQueryRaw<string>("SELECT current_setting('transaction_read_only') AS \"Value\"").SingleAsync(ct);
            var t1 = await db.Database.SqlQueryRaw<string>("SELECT now()::text AS \"Value\"").SingleAsync(ct);
            await Task.Delay(50, ct);
            var t2 = await db.Database.SqlQueryRaw<string>("SELECT now()::text AS \"Value\"").SingleAsync(ct);
            return (iso, ro, t1, t2);
        }, CancellationToken.None);

        Assert.Equal("repeatable read", isolation);
        Assert.Equal("on", readOnly);
        Assert.Equal(firstMoment, secondMoment);   // now() is the transaction start: same transaction for every read
    }

    [Fact]
    public async Task Snapshot_reads_return_the_same_data_as_normal_reads()
    {
        var store = _scope.ServiceProvider.GetRequiredService<IIntelligenceReadStore>();
        var id = Guid.Parse("40000000-0000-4000-8000-000000000001");

        var inside = await store.InSnapshotAsync(ct => store.GetQuotationAsync(id, ct), CancellationToken.None);
        var outside = await store.GetQuotationAsync(id, CancellationToken.None);

        Assert.NotNull(inside);
        Assert.Equal(outside!.QuotationNumber, inside!.QuotationNumber);
        Assert.Equal(outside.Lines.Count, inside.Lines.Count);
    }
}