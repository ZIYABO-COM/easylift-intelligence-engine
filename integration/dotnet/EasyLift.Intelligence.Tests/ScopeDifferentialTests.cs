using System.Text.Json;
using System.Text.RegularExpressions;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Infrastructure.Intelligence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P02 EL-W02-05 — EL-T14 / EL-S07: two fixture states that differ ONLY in a restricted value (supplier rate,
/// customer receivable, sub-rental status). A caller who may not see that value must get a byte-identical answer in
/// both states (only the correlation ID is normalised); a caller who may see it gets a different answer (proof that
/// the change is real). The broad caller runs before AND after the narrow caller: nothing carries over.
/// Needs EASYLIFT_INTEL_READER_CS, EASYLIFT_INTEL_ADMIN_CS (disposable DB, used only to change and restore one value),
/// EASYLIFT_EVALUATOR_URL, EVALUATOR_SERVICE_TOKEN.
/// </summary>
public sealed class ScopeDifferentialTests : IDisposable
{
    private static readonly Guid Qt0006 = Guid.Parse("40000000-0000-4000-8000-000000000006");
    private const string Sr1 = "b0000000-0000-4000-8000-000000000001";
    private const string Inv1 = "c0000000-0000-4000-8000-000000000001";
    private const string Body =
        "{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":0," +
        "\"scenario\":{\"startDate\":\"2027-01-01\",\"endDateExclusive\":\"2027-01-20\"}}";

    private static readonly PreviewAccess Supply = new(true, true, true) { CanUseSupplierSupply = true, CanUseInvestorSupply = true };

    private readonly string _adminCs;
    private readonly ServiceProvider _provider;

    public ScopeDifferentialTests()
    {
        _adminCs = Environment.GetEnvironmentVariable("EASYLIFT_INTEL_ADMIN_CS") ?? "";
        if (!_adminCs.Contains("easylift_intel_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Set EASYLIFT_INTEL_ADMIN_CS to an admin connection string for easylift_intel_test.");
        var cs = Environment.GetEnvironmentVariable("EASYLIFT_INTEL_READER_CS");
        if (string.IsNullOrWhiteSpace(cs) || !cs.Contains("easylift_intel_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Set EASYLIFT_INTEL_READER_CS to the reader connection string for easylift_intel_test.");

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:IntelligenceReader"] = cs,
            ["Intelligence:EvaluatorBaseUrl"] = Environment.GetEnvironmentVariable("EASYLIFT_EVALUATOR_URL"),
            ["Intelligence:EvaluatorToken"] = Environment.GetEnvironmentVariable("EVALUATOR_SERVICE_TOKEN"),
            ["Intelligence:EvaluatorTimeoutSeconds"] = "5"
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(new FixedClock(new DateTimeOffset(2026, 12, 3, 6, 0, 0, TimeSpan.Zero)));
        services.AddIntelligence(config, "PostgreSQL");
        _provider = services.BuildServiceProvider();
    }

    public void Dispose() => _provider.Dispose();

    private void Admin(string sql)
    {
        using var conn = new NpgsqlConnection(_adminCs);
        conn.Open();
        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.ExecuteNonQuery();
    }

    /// <summary>One preview in its own scope (as one HTTP request), serialized; the random correlation ID is normalised.</summary>
    private async Task<string> Answer(PreviewAccess access)
    {
        using var scope = _provider.CreateScope();
        var o = await scope.ServiceProvider.GetRequiredService<IQuotationPreviewService>()
            .PreviewAsync(Qt0006, Body, access, CancellationToken.None);
        Assert.Equal(200, o.StatusCode);
        var json = JsonSerializer.Serialize(Assert.IsType<AssessmentResultDto>(o.Body), IntelligenceJson.Options);
        return Regex.Replace(json, "\"correlationId\":\"[^\"]*\"", "\"correlationId\":\"*\"");
    }

    private async Task Differential(PreviewAccess narrow, PreviewAccess broad, string change, string restore)
    {
        var broadBefore = await Answer(broad);
        var narrowBefore = await Answer(narrow);
        string narrowAfter, broadAfter;
        try
        {
            Admin(change);
            narrowAfter = await Answer(narrow);
            broadAfter = await Answer(broad);
        }
        finally
        {
            Admin(restore);
        }
        var broadRestored = await Answer(broad);
        var narrowRestored = await Answer(narrow);

        Assert.Equal(narrowBefore, narrowAfter);        // the restricted change is invisible to the narrow caller
        Assert.NotEqual(broadBefore, broadAfter);       // ... but real: the permitted caller sees it
        Assert.Equal(broadBefore, broadRestored);       // restored
        Assert.Equal(narrowBefore, narrowRestored);     // nothing carries over from the broad runs
    }

    [Fact]
    public Task EL_T14_supplier_rate_change_is_invisible_without_cost_permission()
        => Differential(
            narrow: Supply,
            broad: Supply with { CanViewCosts = true },
            change: $"""UPDATE "SubRentalOrders" SET "UnitRate" = 9999 WHERE "Id" = '{Sr1}';""",
            restore: $"""UPDATE "SubRentalOrders" SET "UnitRate" = 1500 WHERE "Id" = '{Sr1}';""");

    [Fact]
    public Task EL_T14_customer_receivable_change_is_invisible_without_exposure_permission()
        => Differential(
            narrow: Supply,
            broad: Supply with { CanViewExposure = true },
            change: $"""UPDATE "Invoices" SET "GrandTotal" = 12000 WHERE "Id" = '{Inv1}';""",
            restore: $"""UPDATE "Invoices" SET "GrandTotal" = 10000 WHERE "Id" = '{Inv1}';""");

    [Fact]
    public Task EL_T14_sub_rental_status_change_is_invisible_without_sub_rental_permission()
        => Differential(
            narrow: new PreviewAccess(true, true, true) { CanUseInvestorSupply = true },
            broad: Supply,
            change: $"""UPDATE "SubRentalOrders" SET "Status" = 6 WHERE "Id" = '{Sr1}';""",     // Cancelled
            restore: $"""UPDATE "SubRentalOrders" SET "Status" = 1 WHERE "Id" = '{Sr1}';""");   // Confirmed

    [Fact]
    public async Task EL_T14_narrow_answer_contains_no_restricted_value_or_identity()
    {
        var narrow = await Answer(new PreviewAccess(true, false, false));   // quotation only
        foreach (var hidden in new[]
                 {
                     "1500", "18000", "6000.00", "customerExposure", "\"knownCost\":", "e-cost", "e-exposure", "e-supplier",
                     "TST-CR-14", "TST-SR-", "TST-PLT", "TST Supplier", "TST Investor", "/rental-orders/", "/equipment/", "TST-RO-"
                 })
            Assert.DoesNotContain(hidden, narrow);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
