using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Infrastructure.Intelligence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

// These tests add and remove their own TST rows, so no test may run at the same time as another.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P01 step 3 review items:
/// (1) Record scope: EasyLift (ERP reference 273a07b) has no record-level quotation scope; any quotation that is
///     not deleted is visible to a user who may view quotations. The preview must follow exactly that rule.
/// (2) R2-F: ERP records changed by someone else WHILE a preview is running must not mix into that preview.
///
/// Needs, besides the variables of PreviewServiceTests:
///   EASYLIFT_INTEL_ADMIN_CS = an owner/admin connection string to the DISPOSABLE database easylift_intel_test.
///   It is used ONLY to create, change and remove the TST rows of these tests (the "other user" editing the ERP).
/// </summary>
public sealed class RecordScopeAndConcurrencyTests : IDisposable
{
    private static readonly Guid OtherCustomer = Guid.Parse("10000000-0000-4000-8000-000000000099");
    private static readonly Guid TempUnit = Guid.Parse("30000000-0000-4000-8000-000000000099");
    private static readonly Guid TempQuote = Guid.Parse("40000000-0000-4000-8000-000000000099");
    private static readonly Guid TempLine = Guid.Parse("50000000-0000-4000-8000-000000000099");
    private static readonly Guid Category = Guid.Parse("20000000-0000-4000-8000-000000000001");

    private const string Body =
        "{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":0," +
        "\"scenario\":{\"startDate\":\"2027-01-10\",\"endDateExclusive\":\"2027-01-20\"}}";

    private readonly string _adminCs;

    public RecordScopeAndConcurrencyTests()
    {
        _adminCs = Environment.GetEnvironmentVariable("EASYLIFT_INTEL_ADMIN_CS") ?? "";
        if (!_adminCs.Contains("easylift_intel_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Set EASYLIFT_INTEL_ADMIN_CS to an admin connection string for the disposable database easylift_intel_test.");

        Admin("""
            DO $$ BEGIN
              IF current_database() <> 'easylift_intel_test' THEN
                RAISE EXCEPTION 'STOP: tests may only change easylift_intel_test (current: %)', current_database();
              END IF;
            END $$;
            """);
        RemoveTempRows();

        // A quotation of ANOTHER customer, prepared by another user (if any user exists), on its own owned unit.
        Admin($"""
            INSERT INTO "Customers" ("Id","CreatedDate","CustomerType","IsActive","IsDeleted","Name")
            VALUES ('{OtherCustomer}','2026-11-01 00:00:00+00',0,true,false,'TST Other Customer - Intelligence');

            INSERT INTO "Equipment" ("Id","CreatedDate","EquipmentCode","IsActive","IsDeleted","Name","OwnershipType","SourceType","Status","CategoryId")
            VALUES ('{TempUnit}','2026-11-01 00:00:00+00','TST-CR-99',true,false,'TST Crane 99 (temporary test unit)',0,0,0,'{Category}');

            INSERT INTO "Quotations" ("Id","CreatedDate","CustomerId","GrandTotal","HasMobDemobCharge","IsDeleted","MobDemobCharge","QuotationDate","QuotationNumber","QuotationType","RevisionNumber","Status","SubTotal","TaxAmount","TotalDiscount","ValidUntil","OriginalQuotationId","PreparedByUserId")
            VALUES ('{TempQuote}','2026-11-27 00:00:00+00','{OtherCustomer}',0,false,false,0,'2026-11-27 00:00:00+00','TST-QT-0099',1,0,3,0,0,0,'2026-12-27 00:00:00+00',NULL,
                    (SELECT "Id" FROM "Users" ORDER BY "Id" LIMIT 1));

            INSERT INTO "QuotationLines" ("Id","CreatedDate","Description","DiscountAmount","HasMobDemobCharge","IncludesAlDhafraCharge","IsDeleted","LineTotal","MobDemobCharge","PricingBasis","Quantity","QuotationId","SortOrder","TaxPercent","UnitRate","EquipmentId","ChargeType")
            VALUES ('{TempLine}','2026-11-27 00:00:00+00','TST 50T crane (other customer)',0,false,false,false,0,0,0,1,'{TempQuote}',1,5,0,'{TempUnit}',NULL);
            """);
    }

    public void Dispose() => RemoveTempRows();

    private void RemoveTempRows() => Admin($"""
        DELETE FROM "QuotationLines" WHERE "Id" = '{TempLine}';
        DELETE FROM "Quotations"     WHERE "Id" = '{TempQuote}';
        DELETE FROM "Equipment"      WHERE "Id" = '{TempUnit}';
        DELETE FROM "Customers"      WHERE "Id" = '{OtherCustomer}';
        """);

    private void Admin(string sql)
    {
        using var conn = new NpgsqlConnection(_adminCs);
        conn.Open();
        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.ExecuteNonQuery();
    }

    private Task AdminAsync(string sql) => Task.Run(() => Admin(sql));   // a separate connection = another user

    private static ServiceProvider Services(Func<IIntelligenceReadStore, IIntelligenceReadStore>? wrapStore = null)
    {
        var reader = Environment.GetEnvironmentVariable("EASYLIFT_INTEL_READER_CS");
        if (string.IsNullOrWhiteSpace(reader) || !reader.Contains("easylift_intel_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Set EASYLIFT_INTEL_READER_CS to the reader connection string for easylift_intel_test.");

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:IntelligenceReader"] = reader,
            ["Intelligence:EvaluatorBaseUrl"] = Environment.GetEnvironmentVariable("EASYLIFT_EVALUATOR_URL"),
            ["Intelligence:EvaluatorToken"] = Environment.GetEnvironmentVariable("EVALUATOR_SERVICE_TOKEN"),
            ["Intelligence:EvaluatorTimeoutSeconds"] = "5"
        }).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(new FixedClock(new DateTimeOffset(2026, 12, 3, 6, 0, 0, TimeSpan.Zero)));
        services.AddIntelligence(config, "PostgreSQL");
        if (wrapStore is not null)
        {
            services.AddScoped<IntelligenceReadStore>();
            services.AddScoped<IIntelligenceReadStore>(sp => wrapStore(sp.GetRequiredService<IntelligenceReadStore>()));
        }
        return services.BuildServiceProvider();
    }

    private static async Task<PreviewOutcome> Preview(ServiceProvider provider, Guid id, PreviewAccess access)
    {
        using var scope = provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IQuotationPreviewService>()
            .PreviewAsync(id, Body, access, CancellationToken.None);
    }

    /// <summary>What the user is shown about plans and limits (no correlation ID or time stamps).</summary>
    private static string Decision(PreviewOutcome o)
    {
        var r = Assert.IsType<AssessmentResultDto>(o.Body);
        return JsonSerializer.Serialize(new { r.AssessmentState, r.Requirements, r.Plans, r.Limitations }, IntelligenceJson.Options);
    }

    // ── (1) Record scope ──

    [Fact]
    public async Task Positive_any_quotation_of_any_customer_or_preparer_is_previewable_with_quotation_view()
    {
        using var provider = Services();

        var full = await Preview(provider, TempQuote, new PreviewAccess(true, true, true));
        var quoteOnly = await Preview(provider, TempQuote, new PreviewAccess(true, false, false));

        Assert.Equal(200, full.StatusCode);
        Assert.Equal(TempQuote, Assert.IsType<AssessmentResultDto>(full.Body).QuotationId);
        Assert.Equal(200, quoteOnly.StatusCode);
        var limited = Assert.IsType<AssessmentResultDto>(quoteOnly.Body);
                        // Only the quotation link (the user may view quotations); no order or equipment links without those permissions.
        Assert.All(limited.Evidence.Where(e => e.Href is not null), e => Assert.StartsWith("/quotations/", e.Href));   // no order or equipment links without those permissions
    }

    [Fact]
    public async Task Negative_without_quotation_view_the_same_quotation_is_hidden_like_a_missing_one()
    {
        using var provider = Services();

        var hidden = await Preview(provider, TempQuote, new PreviewAccess(false, true, true));
        var missing = await Preview(provider, Guid.NewGuid(), new PreviewAccess(true, true, true));

        Assert.Equal(404, hidden.StatusCode);
        var a = Assert.IsType<ProblemDto>(hidden.Body);
        var b = Assert.IsType<ProblemDto>(missing.Body);
        Assert.Equal(b.Code, a.Code);
        Assert.Equal(b.Message, a.Message);
    }

    [Fact]
    public async Task Negative_a_deleted_quotation_is_not_previewable_like_the_erp_detail_screen()
    {
        using var provider = Services();
        Admin($"""UPDATE "Quotations" SET "IsDeleted" = true WHERE "Id" = '{TempQuote}';""");

        var o = await Preview(provider, TempQuote, new PreviewAccess(true, true, true));

        Assert.Equal(404, o.StatusCode);
        Assert.Equal("not_found", Assert.IsType<ProblemDto>(o.Body).Code);
    }

    // ── (2) R2-F: concurrent ERP changes ──

    [Fact]
    public async Task Store_level_a_change_committed_during_the_snapshot_is_not_seen_until_the_next_snapshot()
    {
        using var provider = Services();
        using var scope = provider.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IIntelligenceReadStore>();

        var (before, during) = await store.InSnapshotAsync(async ct =>
        {
            var first = (await store.GetEquipmentAsync([TempUnit], ct)).Single().Status;
            await AdminAsync($"""UPDATE "Equipment" SET "Status" = 7 WHERE "Id" = '{TempUnit}';""");   // UnderMaintenance, committed
            var second = (await store.GetEquipmentAsync([TempUnit], ct)).Single().Status;
            return (first, second);
        }, CancellationToken.None);

        var after = await store.InSnapshotAsync(async ct => (await store.GetEquipmentAsync([TempUnit], ct)).Single().Status, CancellationToken.None);

        Assert.Equal(before, during);      // inside one snapshot: the old, consistent value
        Assert.NotEqual(before, after);    // the next snapshot sees the committed change
    }

    [Fact]
    public async Task Preview_level_a_change_made_while_the_preview_runs_does_not_mix_into_its_result()
    {
        // Baseline: nothing changes.
        using var plain = Services();
        var baseline = await Preview(plain, TempQuote, new PreviewAccess(true, true, true));
        Assert.Equal(200, baseline.StatusCode);

        // Another user puts the selected unit under maintenance right after the preview has read the quotation,
        // i.e. before it reads units, orders and mobilizations.
        var changed = false;
        using var racing = Services(inner => new ChangeAfterQuotationRead(inner, async () =>
        {
            if (changed) return;
            changed = true;
            await AdminAsync($"""UPDATE "Equipment" SET "Status" = 7 WHERE "Id" = '{TempUnit}';""");
        }));
        var during = await Preview(racing, TempQuote, new PreviewAccess(true, true, true));

        // A new preview after the change.
        var after = await Preview(plain, TempQuote, new PreviewAccess(true, true, true));

        Assert.True(changed);
        Assert.Equal(200, during.StatusCode);
        Assert.Equal(Decision(baseline), Decision(during));    // one moment in time: the change is not half-applied
        Assert.NotEqual(Decision(baseline), Decision(after));  // the change is used by the next preview
    }

    /// <summary>Test helper: the real read store, plus "another user" changing data right after the quotation read.</summary>
    private sealed class ChangeAfterQuotationRead(IIntelligenceReadStore inner, Func<Task> change) : IIntelligenceReadStore
    {
        public Task<T> InSnapshotAsync<T>(Func<CancellationToken, Task<T>> reads, CancellationToken ct) => inner.InSnapshotAsync(reads, ct);

        public async Task<QuotationSnapshot?> GetQuotationAsync(Guid quotationId, CancellationToken ct)
        {
            var q = await inner.GetQuotationAsync(quotationId, ct);
            await change();
            return q;
        }

        public Task<IReadOnlyList<EquipmentSnapshot>> GetEquipmentAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => inner.GetEquipmentAsync(ids, ct);
        public Task<IReadOnlyList<EquipmentSnapshot>> GetOwnedUnitsInCategoriesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => inner.GetOwnedUnitsInCategoriesAsync(ids, ct);
        public Task<IReadOnlyList<OrderCommitmentSnapshot>> GetOrderCommitmentsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => inner.GetOrderCommitmentsAsync(ids, ct);
        public Task<IReadOnlyList<MobilizationSnapshot>> GetOpenMobilizationsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => inner.GetOpenMobilizationsAsync(ids, ct);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}