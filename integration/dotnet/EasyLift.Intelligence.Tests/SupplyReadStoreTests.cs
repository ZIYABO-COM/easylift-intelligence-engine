using System.Data.Common;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Domain.Enums;
using EasyLift.Infrastructure.Intelligence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P02 EL-W02-02: investor / supplier reads against easylift_intel_test as the read-only reader,
/// using the P02 fixtures (integration/db/postgres/08_test_fixtures_p02.sql). Needs EASYLIFT_INTEL_READER_CS.
/// </summary>
public sealed class SupplyReadStoreTests : IDisposable
{
    private static readonly Guid Cat80 = Guid.Parse("20000000-0000-4000-8000-000000000002");
    private static readonly Guid Cr11 = Guid.Parse("30000000-0000-4000-8000-000000000011");
    private static readonly Guid Cr12 = Guid.Parse("30000000-0000-4000-8000-000000000012");
    private static readonly Guid Cr13 = Guid.Parse("30000000-0000-4000-8000-000000000013");
    private static readonly Guid Cr14 = Guid.Parse("30000000-0000-4000-8000-000000000014");
    private static readonly Guid Sup11 = Guid.Parse("30000000-0000-4000-8000-000000000015");
    private static readonly Guid Supplier = Guid.Parse("90000000-0000-4000-8000-000000000001");
    private static readonly Guid Qt0006 = Guid.Parse("40000000-0000-4000-8000-000000000006");
    private static readonly Guid Qt0001 = Guid.Parse("40000000-0000-4000-8000-000000000001");
    private static readonly Guid Sr1 = Guid.Parse("b0000000-0000-4000-8000-000000000001");
    private static readonly Guid Sr2 = Guid.Parse("b0000000-0000-4000-8000-000000000002");
    private static readonly Guid Sr3 = Guid.Parse("b0000000-0000-4000-8000-000000000003");

    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly IIntelligenceSupplyReadStore _supply;

    public SupplyReadStoreTests()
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
        _supply = _scope.ServiceProvider.GetRequiredService<IIntelligenceSupplyReadStore>();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    [Fact]
    public async Task Receivables_of_the_fixture_customer_are_read_with_granted_columns_only()
    {
        var finance = _scope.ServiceProvider.GetRequiredService<IIntelligenceFinanceReadStore>();
        Assert.Same(_supply, finance);   // same instance = same snapshot transaction

        var r = await finance.GetCustomerReceivablesAsync(Guid.Parse("10000000-0000-4000-8000-000000000001"), CancellationToken.None);
        Assert.Equal(2, r.Invoices.Count);                                   // INV-01, INV-02 confirmed; draft / cancelled not read
        Assert.Equal(3, r.Payments.Count);                                   // 2 linked + 1 unallocated
        Assert.Single(r.Payments, p => p.InvoiceId is null);
        Assert.Equal(3, r.CreditNotes.Count);
        Assert.All(r.Invoices, i => Assert.Equal(DateTimeKind.Utc, i.InvoiceDateUtc.Kind));
    }

    [Fact]
    public async Task Supplier_rate_of_the_fixture_sub_rental_is_read_separately()
    {
        var rates = await _supply.GetSubRentalRatesAsync(new[] { Sr1 }, CancellationToken.None);
        var r = Assert.Single(rates);
        Assert.Equal((RateBasis.Daily, 1500m, 5m), (r.RateBasis, r.UnitRate, r.TaxPercent));
    }

    [Fact]
    public void Both_interfaces_are_the_same_instance_so_reads_share_one_snapshot()
    {
        var main = _scope.ServiceProvider.GetRequiredService<IIntelligenceReadStore>();
        Assert.Same(main, _supply);
    }

    [Fact]
    public async Task Fleet_units_of_every_source_type_are_read_with_plate_and_supplier()
    {
        var units = await _supply.GetFleetUnitsInCategoriesAsync(new[] { Cat80 }, CancellationToken.None);

        Assert.Equal(new[] { Cr11, Cr12, Cr13, Cr14, Sup11 }.OrderBy(x => x), units.Select(u => u.Id).OrderBy(x => x));
        Assert.Equal(VehicleSourceType.Investor, units.Single(u => u.Id == Cr13).SourceType);
        Assert.True(units.Single(u => u.Id == Cr14).IsUnsupportedClass);

        var sup = units.Single(u => u.Id == Sup11);
        Assert.Equal(Supplier, sup.SourceSupplierId);
        Assert.Equal("TST-PLT-1111", sup.PlateNumber);
    }

    [Fact]
    public async Task Sub_rentals_linked_to_the_quote_or_its_order_are_read_once_each()
    {
        var list = await _supply.GetSubRentalsForQuotationAsync(Qt0006, CancellationToken.None);

        Assert.Equal(new[] { Sr1, Sr2, Sr3 }, list.Select(s => s.Id));   // SR-0001 via quote, SR-0002 via order RO-0012
        Assert.Equal(list.Count, list.Select(s => s.Id).Distinct().Count());
        var sr1 = list[0];
        Assert.Equal(SubRentalOrderStatus.Confirmed, sr1.Status);
        Assert.Equal("TST-PLT-1111", sr1.PlateNumber);
        Assert.Equal(1m, sr1.Quantity);
        Assert.Equal(DateTimeKind.Utc, sr1.RentalStartDateUtc.Kind);
    }

    [Fact]
    public async Task A_quote_without_sub_rentals_gets_none()
    {
        var list = await _supply.GetSubRentalsForQuotationAsync(Qt0001, CancellationToken.None);
        Assert.Empty(list);
    }

    [Fact]
    public async Task Ownership_shares_are_read_without_the_party_name()
    {
        var shares = await _supply.GetOwnershipSharesAsync(new[] { Cr13 }, CancellationToken.None);
        Assert.Equal(2, shares.Count);
        Assert.Equal(1m, shares.Sum(s => s.SharePercentage));
    }

    [Fact]
    public async Task EL_T08_fixture_supply_counts_one_supplier_unit_not_three()
    {
        var fleet = await _supply.GetFleetUnitsInCategoriesAsync(new[] { Cat80 }, CancellationToken.None);
        var subs = await _supply.GetSubRentalsForQuotationAsync(Qt0006, CancellationToken.None);
        var shares = await _supply.GetOwnershipSharesAsync(fleet.Select(u => u.Id).ToList(), CancellationToken.None);

        var s = SupplySourceProjector.Project(fleet, subs, shares);

        Assert.Equal(new[] { Cr11, Cr12 }.OrderBy(x => x), s.OwnedUnits.Select(u => u.Id).OrderBy(x => x));
        Assert.Equal(Cr13, Assert.Single(s.InvestorUnits).Id);
        Assert.Equal(Cr14, Assert.Single(s.UnsupportedUnits).Id);
        Assert.Equal(Sr3, Assert.Single(s.ExcludedSubRentals).Id);         // cancelled

        var c = Assert.Single(s.SupplierCapacities);                         // SR-0001 + SR-0002 + supplier record = ONE
        var slice = Assert.Single(c.Slices);
        Assert.Equal(1, slice.CommittedUnits);                               // confirmed SR-0001
        Assert.Equal(0, slice.CandidateUnits);                               // draft SR-0002 = same vehicle, adds nothing
        Assert.Equal(new[] { Sr1, Sr2 }.OrderBy(x => x), c.SubRentalIds);
        Assert.Equal(Sup11, Assert.Single(c.MatchingSupplierEquipmentIds));
    }

    [Fact]
    public async Task Reader_cannot_read_sub_rental_money_or_investor_names()
    {
        var db = _scope.ServiceProvider.GetRequiredService<IntelligenceReadDbContext>();
        await Assert.ThrowsAnyAsync<DbException>(() =>
            db.Database.SqlQueryRaw<decimal>("SELECT \"GrandTotal\" AS \"Value\" FROM \"SubRentalOrders\"").ToListAsync());
        await Assert.ThrowsAnyAsync<DbException>(() =>
            db.Database.SqlQueryRaw<string>("SELECT \"PartyName\" AS \"Value\" FROM \"EquipmentOwnershipShares\"").ToListAsync());
    }

    [Fact]
    public async Task G_P02_09_reader_cannot_read_equipment_names_rates_or_quotation_totals()
    {
        // After 09_reader_grants_hardening_g_p02_09.sql: only the mapped columns of the P01 tables are readable.
        var db = _scope.ServiceProvider.GetRequiredService<IntelligenceReadDbContext>();
        foreach (var sql in new[]
                 {
                     "SELECT \"SourceReferenceName\" AS \"Value\" FROM \"Equipment\"",
                     "SELECT CAST(\"PayableMonthlyRate\" AS text) AS \"Value\" FROM \"Equipment\"",
                     "SELECT CAST(\"GrandTotal\" AS text) AS \"Value\" FROM \"Quotations\"",
                     "SELECT CAST(\"UnitRate\" AS text) AS \"Value\" FROM \"QuotationLines\"",
                     "SELECT CAST(\"GrandTotal\" AS text) AS \"Value\" FROM \"RentalOrders\""
                 })
            await Assert.ThrowsAnyAsync<DbException>(() => db.Database.SqlQueryRaw<string>(sql).ToListAsync());
    }

    [Fact]
    public async Task Every_column_the_read_model_maps_is_granted_to_the_reader()
    {
        // Guards G-P02-09: a column added to the model without a grant would fail at run time, so check it here.
        var db = _scope.ServiceProvider.GetRequiredService<IntelligenceReadDbContext>();
        var granted = (await db.Database.SqlQueryRaw<string>(
                "SELECT table_name || '.' || column_name AS \"Value\" FROM information_schema.column_privileges " +
                "WHERE grantee = current_user AND privilege_type = 'SELECT'").ToListAsync())
            .ToHashSet(StringComparer.Ordinal);

        var mapped = db.Model.GetEntityTypes()
            .SelectMany(e =>
            {
                // Table-mapped rows, and the keyless view-mapped rate row (P02 Step 4b) on the same table.
                var store = e.GetTableName() is { } t
                    ? Microsoft.EntityFrameworkCore.Metadata.StoreObjectIdentifier.Table(t, e.GetSchema())
                    : Microsoft.EntityFrameworkCore.Metadata.StoreObjectIdentifier.View(e.GetViewName()!, e.GetViewSchema());
                return e.GetProperties().Select(p => $"{store.Name}.{p.GetColumnName(store)}");
            })
            .ToList();
        Assert.All(mapped, column => Assert.Contains(column, granted));
    }

    [Fact]
    public void EF_model_maps_only_the_granted_columns()
    {
        var db = _scope.ServiceProvider.GetRequiredService<IntelligenceReadDbContext>();
        string[] Columns(string table) => db.Model.GetEntityTypes()
            .Single(e => e.GetTableName() == table).GetProperties().Select(p => p.GetColumnName()).ToArray();

        var sub = Columns("SubRentalOrders");
        foreach (var forbidden in new[] { "UnitRate", "TaxPercent", "GrandTotal", "RateBasis", "CustomerId", "Notes", "TermsAndConditions", "EquipmentDescription" })
            Assert.DoesNotContain(forbidden, sub);
        Assert.DoesNotContain("PartyName", Columns("EquipmentOwnershipShares"));

        // Equipment: the model itself must not read names or money (and, after G-P02-09, the reader cannot either).
        var eq = Columns("Equipment");
        foreach (var forbidden in new[] { "SourceReferenceName", "PayableMonthlyRate", "MonthlyRentalRate" })
            Assert.DoesNotContain(forbidden, eq);
    }
}
