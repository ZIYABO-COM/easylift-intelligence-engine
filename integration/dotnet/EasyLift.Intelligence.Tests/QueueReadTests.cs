using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Domain.Enums;
using EasyLift.Infrastructure.Intelligence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P06 EL-W06-03: the queue candidate reads against easylift_intel_test as the read-only reader, using the P06 fixtures
/// (integration/db/postgres/31_test_fixtures_p06_queue.sql, after 30_reader_grants_p06_queue.sql). Selection rules of
/// contract §3.2 (S01 - S03). Needs EASYLIFT_INTEL_READER_CS. Valid for a run until 31 Dec 2026.
/// </summary>
public sealed class QueueReadTests : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    public QueueReadTests()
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

    private static Guid Q(int n) => Guid.Parse($"61000000-0000-4000-8000-{n:D12}");
    private static Guid O(int n) => Guid.Parse($"62000000-0000-4000-8000-{n:D12}");

    private Task<(QueueCandidateRead<QueueQuotationCandidate> Quotes, QueueCandidateRead<QueueOrderCandidate> Orders)> Read(int bound)
    {
        var store = _scope.ServiceProvider.GetRequiredService<IIntelligenceReadStore>();
        var queue = _scope.ServiceProvider.GetRequiredService<IIntelligenceQueueReadStore>();
        var today = OwnedFleetProjectionBuilder.BusinessDate(DateTime.UtcNow);
        return store.InSnapshotAsync(async ct =>
            (await queue.GetQueueQuotationCandidatesAsync(OwnedFleetProjectionBuilder.LocalMidnightUtc(today), bound, ct),
             await queue.GetQueueOrderCandidatesAsync(bound, ct)), CancellationToken.None);
    }

    [Fact]
    public async Task S01_S02_open_latest_rental_quotations_only()
    {
        var (quotes, _) = await Read(1000);
        var ids = quotes.Selected.Select(q => q.Id).ToHashSet();
        foreach (var n in new[] { 1, 4, 6, 10, 11 }) Assert.Contains(Q(n), ids);
        // 2 Converted, 3 Revised (superseded), 5 older revision, 7 Sales type, 8 deleted, 9 Valid Until passed
        foreach (var n in new[] { 2, 3, 5, 7, 8, 9 }) Assert.DoesNotContain(Q(n), ids);
        Assert.Equal(25, quotes.Selected.Count(q => q.Number.StartsWith("TP6-QB-", StringComparison.Ordinal)));
        Assert.Equal(quotes.Found, quotes.Selected.Count);
        var rev = quotes.Selected.Single(q => q.Id == Q(4));
        Assert.Equal((1, QuotationStatus.Sent, "TP6-QT-03-R1"), (rev.Revision, rev.Status, rev.Number));
    }

    [Fact]
    public async Task Quotations_ordered_by_valid_until_missing_last_then_number()
    {
        var (quotes, _) = await Read(1000);
        var list = quotes.Selected.ToList();
        Assert.Equal(Q(10), list.Last(q => q.Number.StartsWith("TP6-", StringComparison.Ordinal)).Id);
        var dated = list.Where(q => q.ValidUntilUtc is not null).Select(q => q.ValidUntilUtc!.Value).ToList();
        Assert.Equal(dated.OrderBy(d => d), dated);
        var firstMissing = list.FindIndex(q => q.ValidUntilUtc is null);
        if (firstMissing >= 0) Assert.All(list.Skip(firstMissing), q => Assert.Null(q.ValidUntilUtc));
    }

    [Fact]
    public async Task S03_billable_orders_only_and_earliest_start_first()
    {
        var (_, orders) = await Read(1000);
        var ids = orders.Selected.Select(o => o.Id).ToList();
        Assert.Contains(O(1), ids);
        Assert.Contains(O(2), ids);
        Assert.DoesNotContain(O(3), ids);   // Draft
        Assert.DoesNotContain(O(4), ids);   // deleted
        Assert.All(orders.Selected, o => Assert.Contains(o.Status,
            new[] { RentalOrderStatus.Active, RentalOrderStatus.ReturnDue, RentalOrderStatus.Returned, RentalOrderStatus.FinalBilling }));
        var starts = orders.Selected.Where(o => o.RentalStartUtc is not null).Select(o => o.RentalStartUtc!.Value).ToList();
        Assert.Equal(starts.OrderBy(d => d), starts);
    }

    [Fact]
    public async Task Bound_20_keeps_the_contract_order_and_reports_what_was_found()
    {
        var (quotes, orders) = await Read(20);
        Assert.True(quotes.Selected.Count <= 20 && orders.Selected.Count <= 20);
        Assert.True(quotes.Found > 20);                      // 25 TP6-QB quotations alone exceed the bound
        Assert.Contains(Q(1), quotes.Selected.Select(q => q.Id));
        Assert.Contains(O(2), orders.Selected.Select(o => o.Id));
        Assert.Equal(Math.Min(orders.Found, 20), orders.Selected.Count);
    }
}
