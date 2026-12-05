using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Infrastructure.Intelligence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P02 EL-W02-03: full preview path on the P02 fixtures (08_test_fixtures_p02.sql) with the real evaluator.
/// TST-QT-0006 needs 2 units of the 80T category, 1-19 Jan 2027 (UAE days, 20 Jan exclusive).
/// Hand calculation (independent of the code):
///   The line asks for a driver (WithDriver), and driver readiness is not read -> every unit is at best CONDITIONAL.
///   owned: CR-11 free and selected; CR-12 rented 1-14 Jan (free from 15 Jan, return pending)
///          -> 1-14 Jan only 1 of 2 units -> owned plan INFEASIBLE.
///   mixed: + CR-13 investor and 1 supplier unit 8-24 Jan (confirmed sub-rental; draft SR-0002 is the same vehicle)
///          -> every day 2 conditional units -> mixed plan CONDITIONAL.
///   CR-14 (C/O Sponsor) is listed as unsupported, never counted. SR-0003 is cancelled.
/// Needs EASYLIFT_INTEL_READER_CS, EASYLIFT_EVALUATOR_URL and EVALUATOR_SERVICE_TOKEN.
/// </summary>
public sealed class MixedPlanPreviewTests : IDisposable
{
    private static readonly Guid Qt0006 = Guid.Parse("40000000-0000-4000-8000-000000000006");
    private const string Body =
        "{\"kind\":\"quotation_assessment_request\",\"schemaVersion\":\"1.0\",\"expectedRevision\":0," +
        "\"scenario\":{\"startDate\":\"2027-01-01\",\"endDateExclusive\":\"2027-01-20\"}}";

    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    public MixedPlanPreviewTests()
    {
        var cs = Environment.GetEnvironmentVariable("EASYLIFT_INTEL_READER_CS");
        if (string.IsNullOrWhiteSpace(cs) || !cs.Contains("easylift_intel_test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Set EASYLIFT_INTEL_READER_CS to the reader connection string for easylift_intel_test.");
        var url = Environment.GetEnvironmentVariable("EASYLIFT_EVALUATOR_URL");
        if (string.IsNullOrWhiteSpace(url))
            throw new InvalidOperationException("Set EASYLIFT_EVALUATOR_URL (for example http://127.0.0.1:8090).");

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:IntelligenceReader"] = cs,
            ["Intelligence:EvaluatorBaseUrl"] = url,
            ["Intelligence:EvaluatorToken"] = Environment.GetEnvironmentVariable("EVALUATOR_SERVICE_TOKEN"),
            ["Intelligence:EvaluatorTimeoutSeconds"] = "5"
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(new FixedClock(new DateTimeOffset(2026, 12, 3, 6, 0, 0, TimeSpan.Zero)));
        services.AddIntelligence(config, "PostgreSQL");
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    private static readonly PreviewAccess Broad = new(true, true, true) { CanUseSupplierSupply = true, CanUseInvestorSupply = true };

    private async Task<AssessmentResultDto> Preview(PreviewAccess? access = null)
    {
        var o = await _scope.ServiceProvider.GetRequiredService<IQuotationPreviewService>()
            .PreviewAsync(Qt0006, Body, access ?? Broad, CancellationToken.None);
        Assert.Equal(200, o.StatusCode);
        return Assert.IsType<AssessmentResultDto>(o.Body);
    }

    [Fact]
    public async Task EL_T07_owned_plan_is_infeasible_and_mixed_plan_is_conditional()
    {
        var r = await Preview();

        Assert.Equal(new[] { "plan-owned", "plan-mixed" }, r.Plans.Select(p => p.PlanKey));
        var owned = r.Plans[0];
        var mixed = r.Plans[1];

        Assert.Equal("infeasible", owned.State);
        var first = owned.Coverage.First();
        Assert.Equal("2026-12-31T20:00:00Z", first.Interval.StartUtc);      // 1 Jan 00:00 UAE
        Assert.Equal("2027-01-14T20:00:00Z", first.Interval.EndUtcExclusive); // CR-12 free from 15 Jan
        Assert.Equal((0, 1), (first.VerifiedUnits, first.ConditionalUnits));   // driver to confirm -> conditional
        Assert.Contains(owned.Reasons, x => x.Code == "driver_readiness_unconfirmed");

        Assert.Equal("conditional", mixed.State);
        Assert.All(mixed.Coverage, c => Assert.Equal((2, 0, 2), (c.RequiredUnits, c.VerifiedUnits, c.ConditionalUnits)));
        Assert.Equal("2026-12-31T20:00:00Z", mixed.Coverage.First().Interval.StartUtc);
        Assert.Equal("2027-01-19T20:00:00Z", mixed.Coverage.Last().Interval.EndUtcExclusive);
    }

    [Fact]
    public async Task EL_T08_the_same_supplier_vehicle_appears_once_and_cancelled_sub_rental_is_not_used()
    {
        var r = await Preview();
        var supplierEvidence = r.Evidence.Where(e => e.EvidenceId.StartsWith("e-supplier-", StringComparison.Ordinal)
                                                     && !e.EvidenceId.EndsWith("-fit", StringComparison.Ordinal)).ToList();
        var single = Assert.Single(supplierEvidence);   // SR-0001 + SR-0002 + supplier record = ONE capacity
        Assert.Contains("8 Jan 2027 to 24 Jan 2027: 1 unit(s) from a confirmed sub-rental", single.Label);
        Assert.DoesNotContain("more unit(s)", single.Label);                 // the draft SR-0002 adds nothing
        Assert.Contains("2 linked sub-rental records", single.Label);
    }

    [Fact]
    public async Task Unsupported_class_is_a_visible_limitation()
    {
        var r = await Preview();
        var lim = Assert.Single(r.Limitations, l => l.Code == "unsupported_supply_class");
        Assert.Contains(r.Evidence, e => lim.EvidenceIds.Contains(e.EvidenceId) && e.Label.Contains("TST-CR-14"));
    }

    [Fact]
    public async Task Field_scope_no_supplier_or_investor_identity_in_the_answer()
    {
        var json = JsonSerializer.Serialize(await Preview(), IntelligenceJson.Options);
        foreach (var hidden in new[] { "TST Investor A", "TST Supplier", "TST-PLT-1111", "TST-SR-000", "90000000-0000-4000-8000-000000000001" })
            Assert.DoesNotContain(hidden, json);
    }

    [Fact]
    public async Task Caller_without_supply_permissions_gets_the_owned_plan_only_and_it_does_not_depend_on_them()
    {
        var broad = await Preview();
        var narrow = await Preview(new PreviewAccess(true, true, true));   // no sub-rental / investor permission

        Assert.Equal(new[] { "plan-owned" }, narrow.Plans.Select(p => p.PlanKey));
        Assert.DoesNotContain(narrow.Evidence, e => e.EvidenceId.StartsWith("e-supplier", StringComparison.Ordinal));
        Assert.DoesNotContain(narrow.Evidence, e => e.Label.Contains("Investor", StringComparison.OrdinalIgnoreCase));
        // The owned plan is the same for both callers (restricted sources do not change it).
        Assert.Equal(JsonSerializer.Serialize(broad.Plans[0], IntelligenceJson.Options),
                     JsonSerializer.Serialize(narrow.Plans[0], IntelligenceJson.Options));
    }

    [Fact]
    public async Task Caller_with_investor_but_not_sub_rental_permission_gets_no_supplier_supply()
    {
        var r = await Preview(new PreviewAccess(true, true, true) { CanUseInvestorSupply = true });

        Assert.Equal(new[] { "plan-owned", "plan-mixed" }, r.Plans.Select(p => p.PlanKey));
        Assert.DoesNotContain(r.Evidence, e => e.EvidenceId.StartsWith("e-supplier", StringComparison.Ordinal));
        Assert.Equal("conditional", r.Plans[1].State);    // CR-11 + CR-13 investor, both to confirm
    }

    // ── P02 EL-W02-04: customer exposure on the finance fixtures (13_test_fixtures_p02_finance.sql) ──

    [Fact]
    public async Task EL_T11_exposure_on_fixtures_is_6000_current_and_6000_overdue()
    {
        var r = await Preview(Broad with { CanViewExposure = true });
        var x = Assert.IsType<CustomerExposureDto>(r.CustomerExposure);
        Assert.Equal(("6000.00", "6000.00", "inclusive"), (x.CurrentOutstanding.Amount, x.OverdueOutstanding.Amount, x.CurrentOutstanding.TaxBasis));
        Assert.Matches("^[A-Z]{3}$", x.CurrentOutstanding.Currency);
        var label = r.Evidence.Single(e => e.EvidenceId == "e-exposure").Label;
        Assert.Contains("unallocated receipts", label);
        Assert.Contains("500.00", label);
        Assert.Contains("700.00", label);      // confirmed credit note not yet applied
        Assert.DoesNotContain("TST-INV", label);
    }

    [Fact]
    public async Task Exposure_is_absent_without_permission_and_does_not_change_the_plans()
    {
        var without = await Preview(Broad);                       // CanViewExposure = false (default)
        var with = await Preview(Broad with { CanViewExposure = true });

        Assert.Null(without.CustomerExposure);
        Assert.DoesNotContain(without.Evidence, e => e.EvidenceId == "e-exposure");
        Assert.DoesNotContain("customerExposure", JsonSerializer.Serialize(without, IntelligenceJson.Options));
        Assert.Equal(JsonSerializer.Serialize(without.Plans, IntelligenceJson.Options),
                     JsonSerializer.Serialize(with.Plans, IntelligenceJson.Options));
    }

    // ── P02 EL-W02-04 part 2: costs on the fixtures (SR-0001: 1,500 per day, daily, 5% tax) ──

    [Fact]
    public async Task EL_T10_costs_on_fixtures_known_supplier_amount_missing_transport_no_ranking()
    {
        var r = await Preview(Broad with { CanViewCosts = true });

        Assert.Equal("insufficient_evidence", r.Economics.State);           // transport / owned cost missing, no policy
        Assert.Contains(r.Economics.Limitations, l => l.Code == "material_cost_missing");
        // Hand calculation: supplier slice 8-19 Jan in the period = 12 days x 1,500 x 1 unit = 18,000.00.
        Assert.Contains("= AED 18000.00", r.Evidence.Single(e => e.EvidenceId == "e-cost-supplier-1-p1c").Label);
        foreach (var k in r.Economics.KnownCosts)                            // only if the mixed plan uses the supplier
        {
            Assert.Equal("plan-mixed", k.GetProperty("planKey").GetString());
            Assert.Equal("18000.00", k.GetProperty("knownCost").GetProperty("amount").GetString());
        }
    }

    [Fact]
    public async Task Without_cost_permission_economics_is_unavailable_and_no_rate_is_shown()
    {
        var r = await Preview(Broad);
        Assert.Equal("unavailable", r.Economics.State);
        Assert.Empty(r.Economics.KnownCosts);
        Assert.DoesNotContain(r.Evidence, e => e.EvidenceId.StartsWith("e-cost", StringComparison.Ordinal));
        Assert.DoesNotContain("1500.00", JsonSerializer.Serialize(r, IntelligenceJson.Options));
    }

    [Fact]
    public async Task Costs_do_not_change_coverage()
    {
        var without = await Preview(Broad);
        var with = await Preview(Broad with { CanViewCosts = true });
        Assert.Equal(JsonSerializer.Serialize(without.Plans, IntelligenceJson.Options),
                     JsonSerializer.Serialize(with.Plans, IntelligenceJson.Options));
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
