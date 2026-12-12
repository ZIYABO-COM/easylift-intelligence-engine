using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Extensions;
using EasyLift.Domain.Enums;
using EasyLift.Infrastructure.Intelligence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static EasyLift.Intelligence.Tests.ExtensionTestFacts;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P05 EL-W05-03: the extension reads against easylift_intel_test as the read-only reader, using the P05 fixtures
/// (integration/db/postgres/28_test_fixtures_p05_extension.sql). Needs EASYLIFT_INTEL_READER_CS.
/// </summary>
public sealed class ExtensionReadTests : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    public ExtensionReadTests()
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
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    private Task<ExtensionFacts?> Read(int order, bool subRentals = true)
    {
        var sp = _scope.ServiceProvider;
        var p01 = sp.GetRequiredService<IIntelligenceReadStore>();
        var p05 = sp.GetRequiredService<IIntelligenceExtensionReadStore>();
        Assert.Same(p01, p05);   // same instance = same snapshot transaction
        return p01.InSnapshotAsync(ct => ExtensionFactsReader.ReadAsync(
            p01, sp.GetRequiredService<IIntelligenceOrderReadStore>(), p05, OrderId(order), subRentals, ct), CancellationToken.None);
    }

    private static string? Hold(ExtensionFacts facts)
    {
        var (s, built) = Build(facts);
        Assert.True(s.IsAssessable);
        return built!.Input.Commitments.SingleOrDefault(c => c.UnitKey == "unit-1")?.HoldClass;
    }

    [Fact]
    public async Task El_s11_order_reads_the_confirmed_booking_and_the_free_same_category_unit()
    {
        var facts = (await Read(1))!;
        Assert.Equal(new DateTime(2027, 1, 31, 0, 0, 0, DateTimeKind.Utc), facts.PlannedReturnDateUtc);
        var input = Build(facts).Built!.Input;
        var c = Assert.Single(input.Commitments);
        Assert.Equal(("confirmed", "2027-02-10", "2027-02-28"), (c.HoldClass, c.Interval.StartDate, c.Interval.EndDateExclusive));
        Assert.Equal("TP5-U01R", Build(facts).Built!.Keys.Units[Assert.Single(input.ReplacementCandidates).UnitKey].EquipmentCode);
    }

    [Theory]
    [InlineData(3, "provisional")]           // C02 draft
    [InlineData(9, null)]                    // C05 cancelled: not read
    [InlineData(11, "release_unverified")]   // C06 returned, no release evidence
    [InlineData(13, "release_unverified")]   // C07 open mobilization, not this order
    [InlineData(23, null)]                   // C14 released: later deployment to this order
    [InlineData(25, null)]                   // C15 released: earlier order demobilized
    public async Task Release_evidence_and_hold_classes_come_from_the_database(int order, string? hold)
        => Assert.Equal(hold, Hold((await Read(order))!));

    [Fact]
    public async Task Supplier_cover_is_read_only_in_scope()
    {
        var covered = (await Read(16))!;
        Assert.Equal("TP5-SR-09", Assert.Single(covered.SubRentals!).SubRentalOrderNumber);
        Assert.Single(Build(covered).Built!.Input.Obligations[0].SupplierCover);
        var narrow = (await Read(16, subRentals: false))!;
        Assert.Null(narrow.SubRentals);
        Assert.Equal("not_in_scope", Build(narrow).Built!.Input.Completeness.SubRentals);
    }

    [Fact]
    public async Task Unknown_order_reads_nothing()
        => Assert.Null(await Read(999));
}
