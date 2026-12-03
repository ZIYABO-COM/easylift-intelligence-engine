using System.Data.Common;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Domain.Enums;
using EasyLift.Infrastructure.Intelligence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P01 step 2: the read store against the disposable test database (easylift_intel_test),
/// logged in as the read-only user. Uses the TST fixtures (integration/db/postgres/01_test_fixtures.sql).
/// Needs the environment variable EASYLIFT_INTEL_READER_CS.
/// </summary>
public sealed class ReadStoreTests : IDisposable
{
    // Fixture IDs (01_test_fixtures.sql)
    private static readonly Guid Category = Guid.Parse("20000000-0000-4000-8000-000000000001");
    private static readonly Guid Cr01 = Guid.Parse("30000000-0000-4000-8000-000000000001");
    private static readonly Guid Cr02 = Guid.Parse("30000000-0000-4000-8000-000000000002");
    private static readonly Guid Cr03 = Guid.Parse("30000000-0000-4000-8000-000000000003");
    private static readonly Guid Cr04 = Guid.Parse("30000000-0000-4000-8000-000000000004");
    private static readonly Guid Cr06 = Guid.Parse("30000000-0000-4000-8000-000000000006");
    private static readonly Guid Sup01 = Guid.Parse("30000000-0000-4000-8000-000000000007");
    private static readonly Guid Qt0001 = Guid.Parse("40000000-0000-4000-8000-000000000001");
    private static readonly Guid Qt0003 = Guid.Parse("40000000-0000-4000-8000-000000000003");
    private static readonly Guid Qt0004 = Guid.Parse("40000000-0000-4000-8000-000000000004");

    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly IIntelligenceReadStore _store;

    public ReadStoreTests()
    {
        var cs = Environment.GetEnvironmentVariable("EASYLIFT_INTEL_READER_CS");
        if (string.IsNullOrWhiteSpace(cs))
            throw new InvalidOperationException(
                "Set EASYLIFT_INTEL_READER_CS to the reader connection string for easylift_intel_test.");
        if (!cs.Contains("easylift_intel_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("STOP: these tests may only run on easylift_intel_test.");

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:IntelligenceReader"] = cs })
            .Build();

        var services = new ServiceCollection();
        services.AddIntelligenceReadAccess(config, "PostgreSQL");
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
        _store = _scope.ServiceProvider.GetRequiredService<IIntelligenceReadStore>();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    [Fact]
    public async Task Quotation_is_read_with_its_lines_in_order()
    {
        var q = await _store.GetQuotationAsync(Qt0001, CancellationToken.None);

        Assert.NotNull(q);
        Assert.Equal("TST-QT-0001", q!.QuotationNumber);
        Assert.Equal(QuotationStatus.Approved, q.Status);
        Assert.Equal(QuotationType.Rental, q.QuotationType);
        Assert.Equal(2, q.Lines.Count);

        Assert.Equal(Cr01, q.Lines[0].EquipmentId);
        Assert.Equal(2m, q.Lines[0].Quantity);
        Assert.False(q.Lines[0].IsChargeLine);

        Assert.True(q.Lines[1].IsChargeLine);          // Mob/Demob charge line (rule 8: skipped later)
        Assert.Null(q.Lines[1].EquipmentId);
    }

    [Fact]
    public async Task Unknown_quotation_returns_null()
    {
        var q = await _store.GetQuotationAsync(Guid.NewGuid(), CancellationToken.None);
        Assert.Null(q);
    }

    [Fact]
    public async Task Revision_points_to_its_earlier_revision()
    {
        var rev1 = await _store.GetQuotationAsync(Qt0004, CancellationToken.None);

        Assert.NotNull(rev1);
        Assert.Equal(1, rev1!.RevisionNumber);
        Assert.Equal(Qt0003, rev1.OriginalQuotationId);
        Assert.Single(rev1.Lines);
        Assert.Null(rev1.Lines[0].EquipmentId);        // the crane was lost in the revision (S5)
    }

    [Fact]
    public async Task Supplier_unit_is_read_but_not_owned()
    {
        var units = await _store.GetEquipmentAsync(new[] { Cr01, Sup01 }, CancellationToken.None);

        Assert.Equal(2, units.Count);
        Assert.True(units.Single(u => u.Id == Cr01).IsOwned);
        Assert.False(units.Single(u => u.Id == Sup01).IsOwned);
    }

    [Fact]
    public async Task Owned_candidates_exclude_the_supplier_unit()
    {
        var units = await _store.GetOwnedUnitsInCategoriesAsync(new[] { Category }, CancellationToken.None);

        Assert.Equal(6, units.Count);                  // TST-CR-01 .. TST-CR-06
        Assert.All(units, u => Assert.True(u.IsOwned));
        Assert.DoesNotContain(units, u => u.Id == Sup01);
    }

    [Fact]
    public async Task Order_commitments_are_read_with_utc_dates()
    {
        var c = await _store.GetOrderCommitmentsAsync(new[] { Cr02, Cr03, Cr06 }, CancellationToken.None);

        Assert.Equal(3, c.Count);

        var draft = c.Single(x => x.EquipmentId == Cr02);
        Assert.Equal(RentalOrderStatus.Draft, draft.OrderStatus);

        var december = c.Single(x => x.EquipmentId == Cr03);
        Assert.Equal(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), december.RentalStartDateUtc);
        Assert.Equal(DateTimeKind.Utc, december.RentalStartDateUtc!.Value.Kind);

        var openEnded = c.Single(x => x.EquipmentId == Cr06);
        Assert.Equal(RentalOrderStatus.Active, openEnded.OrderStatus);
        Assert.Null(openEnded.RentalEndDateUtc);       // rented with no end date (rule 5)
    }

    [Fact]
    public async Task Open_mobilization_is_read()
    {
        var m = await _store.GetOpenMobilizationsAsync(new[] { Cr04, Cr01 }, CancellationToken.None);

        Assert.Single(m);
        Assert.Equal(Cr04, m[0].EquipmentId);
        Assert.Null(m[0].RentalOrderId);
    }

    [Fact]
    public void Saving_is_blocked_in_code()
    {
        var db = _scope.ServiceProvider.GetRequiredService<IntelligenceReadDbContext>();
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    [Fact]
    public async Task Database_refuses_a_raw_write_from_the_reader_login()
    {
        var db = _scope.ServiceProvider.GetRequiredService<IntelligenceReadDbContext>();

        await Assert.ThrowsAnyAsync<DbException>(() => db.Database.ExecuteSqlRawAsync(
            "UPDATE \"Quotations\" SET \"Status\" = 0 WHERE \"Id\" = '40000000-0000-4000-8000-000000000001'"));

        var q = await _store.GetQuotationAsync(Qt0001, CancellationToken.None);
        Assert.Equal(QuotationStatus.Approved, q!.Status);   // unchanged
    }
}

/// <summary>P01 step 2: start-up safety checks. No database needed.</summary>
public sealed class RegistrationSafetyTests
{
    [Fact]
    public void Missing_reader_connection_stops_startup()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
        Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().AddIntelligenceReadAccess(config, "PostgreSQL"));
    }

    [Fact]
    public void Main_erp_connection_is_refused_as_reader()
    {
        const string main = "Host=localhost;Database=x;Username=postgres;Password=y";
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PostgresConnectionString"] = main,
            ["ConnectionStrings:IntelligenceReader"] = main
        }).Build();

        Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().AddIntelligenceReadAccess(config, "PostgreSQL"));
    }
}