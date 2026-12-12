using System.Globalization;
using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Orders;
using EasyLift.Application.Features.Intelligence.Quotations;

namespace EasyLift.Application.Features.Intelligence.Extensions;

/// <summary>
/// P05 (EL-W05-04, contract §3.10): the history section of the extension answer. It is the accepted P04
/// order-performance result of the SAME order for the SAME caller (P04 permission and P04 field scope, unchanged),
/// summarised: P04's own state counts copied as they are; collections summed from P04's per-invoice values only where
/// P04 shows them; known costs and missing cost components only where P04 shows them. Nothing is recomputed, and
/// nothing is projected onto the additional window (no revenue, cost or profit forecast). History is separate from the
/// conflict decision: if P04 cannot answer, the history is "unavailable" and the conflict result still stands.
/// </summary>
public static class ExtensionHistoryBuilder
{
    private static readonly HashSet<string> P04Limitations = new(StringComparer.Ordinal)
    {
        "historical_terms_unavailable", "quantification_withheld", "billing_schedule_unconfirmed",
        "alternate_coverage_fallback", "rate_basis_unsupported"
    };

    public static ExtensionHistoryDto NotInScope() => Empty("not_in_scope");

    /// <summary>
    /// Asks the accepted P04 service for this order, for this caller, pinned to the stamp the extension answer was
    /// built on (a change in between gives P04's 409 -> "unavailable", never a mixed answer).
    /// <paramref name="access"/> null = the caller has no Intelligence.OrderPerformance.View -> "not_in_scope"
    /// (P04 is not called at all). Any P04 failure -> "unavailable"; the conflict result is still returned.
    /// </summary>
    public static async Task<ExtensionHistoryDto> ReadAsync(
        IOrderPerformancePreviewService p04, IIntelligenceFinanceReadStore finance,
        Guid orderId, string stamp, OrderPerformanceAccess? access, CancellationToken ct)
    {
        if (access is null) return NotInScope();
        var body = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["kind"] = "order_performance_request", ["schemaVersion"] = "1.0", ["expectedStamp"] = stamp, ["window"] = null
        });
        try
        {
            var outcome = await p04.PreviewAsync(orderId, body, access, ct);
            var currency = outcome is { StatusCode: 200, Body: OrderPerformanceResultDto { Costs: not null } }
                ? await finance.GetCompanyCurrencyAsync(ct)
                : null;
            return FromP04(outcome, currency);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return Unavailable();
        }
    }

    public static ExtensionHistoryDto Unavailable() => Empty("unavailable");

    /// <summary>
    /// <paramref name="p04"/> is the P04 preview outcome for this order and caller; anything but an HTTP 200
    /// order_performance_result is "unavailable". <paramref name="currency"/> is the company currency (read only when
    /// P04 showed costs), used for a 0.00 known-cost total when P04 lists no known cost.
    /// </summary>
    public static ExtensionHistoryDto FromP04(PreviewOutcome? p04, string? currency)
    {
        if (p04 is not { StatusCode: 200, Body: OrderPerformanceResultDto r }) return Unavailable();

        CollectionsTotalsDto? totals = null;
        if (r.Collections is { Count: > 0 } rows && Same(rows.SelectMany(c => new[] { c.Invoiced, c.Paid, c.CreditsApplied })))
        {
            totals = new CollectionsTotalsDto
            {
                Invoiced = Sum(rows.Select(c => c.Invoiced)),
                Paid = Sum(rows.Select(c => c.Paid)),
                CreditsApplied = Sum(rows.Select(c => c.CreditsApplied))
            };
        }

        MoneyDto? known = null;
        List<string>? missing = null;
        if (r.Costs is PublicCostsDto costs)
        {
            var amounts = costs.KnownAttributable.Select(k => k.Amount).ToList();
            if (amounts.Count > 0 && Same(amounts))
                known = Sum(amounts);
            else if (amounts.Count == 0 && currency is not null)
                known = new MoneyDto { Amount = OwnedFleetProjectionBuilder.Amount(0m), Currency = currency, TaxBasis = "exclusive" };
            if (known is not null)
                missing = costs.MissingComponents.Select(m => m.Component).Distinct(StringComparer.Ordinal).ToList();
        }

        return new ExtensionHistoryDto
        {
            Availability = "shown",
            Window = r.Order.Window,
            BillingCounts = r.BillingSummary.Counts,
            CollectionsTotals = totals,
            KnownCosts = known,
            MissingCostComponents = missing,
            P04Limitations = r.Limitations.Where(P04Limitations.Contains).Distinct(StringComparer.Ordinal).ToList()
        };
    }

    private static ExtensionHistoryDto Empty(string availability) => new()
    {
        Availability = availability, Window = null, BillingCounts = null, CollectionsTotals = null,
        KnownCosts = null, MissingCostComponents = null, P04Limitations = null
    };

    /// <summary>Values are summed only when they share one currency and one tax basis (otherwise not shown).</summary>
    private static bool Same(IEnumerable<MoneyDto> values)
        => values.Select(v => (v.Currency, v.TaxBasis)).Distinct().Count() == 1;

    private static MoneyDto Sum(IEnumerable<MoneyDto> values)
    {
        var list = values.ToList();
        var total = list.Sum(v => decimal.Parse(v.Amount, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture));
        return new MoneyDto { Amount = OwnedFleetProjectionBuilder.Amount(total), Currency = list[0].Currency, TaxBasis = list[0].TaxBasis };
    }
}
