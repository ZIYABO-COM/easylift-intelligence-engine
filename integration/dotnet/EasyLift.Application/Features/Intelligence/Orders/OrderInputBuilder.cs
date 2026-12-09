using System.Globalization;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Domain.Enums;

namespace EasyLift.Application.Features.Intelligence.Orders;

// P04 (EL-W04-03): builds the order_performance_input for the evaluator from the effective obligation and the
// reconciliation sources. Pure and deterministic. Opaque keys only: GUIDs, names, plates, invoice numbers and
// descriptions never leave .NET; the key map stays here to turn the evaluation back into ERP links.

/// <summary>What the caller may see (contract §7). Restricted values are removed BEFORE evaluation.</summary>
public sealed record OrderFieldScope(bool Amounts, bool Costs, string? Currency)
{
    public static readonly OrderFieldScope Narrow = new(false, false, null);
}

/// <summary>Opaque key -> ERP record, kept in .NET only.</summary>
public sealed class OrderKeyMap
{
    public Dictionary<string, Guid> Obligations { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, Guid> Deployments { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, Guid> Work { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, Guid> Invoices { get; } = new(StringComparer.Ordinal);
    /// <summary>Evidence key -> (kind, ERP record).</summary>
    public Dictionary<string, (string Kind, Guid Id)> Evidence { get; } = new(StringComparer.Ordinal);
}

public sealed record OrderInputBuild(OrderPerformanceInput Input, OrderKeyMap Keys)
{
    /// <summary>P04 (EL-W04-04): collections and costs for the result, computed in .NET (the evaluator does not use them).</summary>
    public OrderEconomicsSummary Economics { get; init; } = OrderEconomicsSummary.NotInScope;
}

/// <summary>Collections of one confirmed covering invoice (amount scope only). Shown separately from coverage.</summary>
public sealed record InvoiceCollection(Guid InvoiceId, decimal Invoiced, decimal Paid, decimal CreditsApplied);

/// <summary>A cost component the engine cannot attribute, by name (contract section 3). Refs are ERP record IDs.</summary>
public sealed record MissingCostComponent(string Component, IReadOnlyList<Guid> Refs);

/// <summary>
/// P04 (EL-W04-04): economics for the result. <see cref="Collections"/> only in amount scope; costs only in cost scope.
/// Known attributable cost = vendor bills (not cancelled) of sub-rentals linked to this order, each bill once.
/// No profitability, margin or contract total is computed (P04 section 7).
/// </summary>
public sealed record OrderEconomicsSummary(
    bool AmountsInScope, bool CostsInScope,
    IReadOnlyList<InvoiceCollection> Collections,
    decimal? KnownAttributableCost,
    IReadOnlyList<Guid> AttributedVendorBills,
    IReadOnlyList<MissingCostComponent> MissingCostComponents,
    bool CostsComplete)
{
    public static readonly OrderEconomicsSummary NotInScope =
        new(false, false, Array.Empty<InvoiceCollection>(), null, Array.Empty<Guid>(), Array.Empty<MissingCostComponent>(), true);
}

public static class OrderInputBuilder
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static OrderInputBuild Build(
        EffectiveObligation ob, OrderSourcesSnapshot src, OrderFieldScope scope,
        Guid correlationId, DateTime observedAtUtc, DateOnly assessmentDate, OrderEconomicsSnapshot? economics = null)
    {
        economics ??= OrderEconomicsSnapshot.None;
        var keys = new OrderKeyMap();
        var evidence = new List<OrderEvidenceDto>();
        var observed = IntelligenceJson.Utc(observedAtUtc);
        string Ev(string kind, Guid id)
        {
            var key = $"ev-{evidence.Count + 1}";
            evidence.Add(new OrderEvidenceDto { EvidenceKey = key, Kind = kind, ObservedAt = observed });
            keys.Evidence[key] = (kind, id);
            return key;
        }
        var amounts = scope.Amounts && scope.Currency is not null;
        var costScope = scope.Costs && scope.Currency is not null;

        // ── order and obligations ──
        var orderEv = Ev("order", ob.OrderId);
        var unitKeys = new Dictionary<Guid, string>();
        string UnitKey(Guid unit)
        {
            if (!unitKeys.TryGetValue(unit, out var k)) unitKeys[unit] = k = $"unit-{unitKeys.Count + 1}";
            return k;
        }
        var obligationKeyByLine = new Dictionary<Guid, string>();
        var obligations = new List<ObligationDto>();
        foreach (var o in ob.Obligations)
        {
            var key = $"obl-{obligations.Count + 1}";
            keys.Obligations[key] = o.LineId;
            obligationKeyByLine[o.LineId] = key;
            obligations.Add(new ObligationDto
            {
                ObligationKey = key,
                UnitKey = o.UnitId is Guid u ? UnitKey(u) : null,
                Quantity = Decimal(o.Quantity),
                UnitRate = amounts ? Money(o.UnitRate, scope.Currency!, "exclusive") : null,
                Segments = o.Segments.Select(s => Window(s.Start, s.EndExclusive)).ToList(),
                EvidenceKeys = new() { orderEv, Ev("order_line", o.LineId) }
            });
        }

        // ── deployments (mobilizations of the order's units) ──
        var deployments = new List<DeploymentDto>();
        var depKeyByMob = new Dictionary<Guid, string>();
        foreach (var d in src.Deployments.Where(d => unitKeys.ContainsKey(d.EquipmentId)))
        {
            var key = $"dep-{deployments.Count + 1}";
            keys.Deployments[key] = d.Id;
            depKeyByMob[d.Id] = key;
            var start = OwnedFleetProjectionBuilder.BusinessDate(d.MobilizationDateUtc);
            DateOnly? end = d.DemobilizationDateUtc is DateTime de ? OwnedFleetProjectionBuilder.BusinessDate(de) : null;
            if (end is DateOnly e0 && e0 <= start) end = start.AddDays(1);   // same-day return still counts one day
            deployments.Add(new DeploymentDto
            {
                DeploymentKey = key,
                UnitKey = unitKeys[d.EquipmentId],
                OrderLinked = d.RentalOrderId == ob.OrderId,
                StartDate = IntelligenceJson.Date(start),
                EndDateExclusive = end is DateOnly e ? IntelligenceJson.Date(e) : null,
                EvidenceKeys = new() { Ev("deployment", d.Id) }
            });
        }

        // ── work (timesheets of those deployments, months inside the window) ──
        var work = new List<WorkDto>();
        var workKeyBySheet = new Dictionary<Guid, string>();
        var firstMonth = new DateOnly(ob.WindowStart.Year, ob.WindowStart.Month, 1);
        foreach (var w in src.Work.Where(w => depKeyByMob.ContainsKey(w.MobilizationId)))
        {
            if (w.PeriodMonth is < 1 or > 12) continue;
            var month = new DateOnly(w.PeriodYear, w.PeriodMonth, 1);
            if (month < firstMonth || month >= ob.WindowEndExclusive) continue;
            var key = $"work-{work.Count + 1}";
            keys.Work[key] = w.Id;
            workKeyBySheet[w.Id] = key;
            work.Add(new WorkDto
            {
                WorkKey = key,
                DeploymentKey = depKeyByMob[w.MobilizationId],
                PeriodMonth = w.PeriodMonth,
                PeriodYear = w.PeriodYear,
                Status = w.Status switch
                {
                    TimesheetStatus.Approved => "approved",
                    TimesheetStatus.Submitted => "submitted",
                    TimesheetStatus.Rejected => "rejected",
                    _ => "draft"
                },
                EvidenceKeys = new() { Ev("timesheet", w.Id) }
            });
        }

        // ── invoices ──
        var invoices = new List<OrderInvoiceDto>();
        foreach (var i in src.Invoices)
        {
            var path = i.SourceType switch
            {
                InvoiceSourceType.RentalOrder => "rental_order",
                InvoiceSourceType.Timesheet => "timesheet",
                _ => "other"
            };
            var match = "none";
            if (i.SourceType == InvoiceSourceType.RentalOrder && i.SourceId == ob.OrderId) match = "this_order";
            else if (i.SourceType == InvoiceSourceType.Timesheet && i.SourceId is Guid sid && workKeyBySheet.TryGetValue(sid, out var wk))
                match = $"work:{wk}";
            else if (i.SourceType == InvoiceSourceType.Timesheet) continue;   // timesheet of a month outside the window

            var key = $"inv-{invoices.Count + 1}";
            keys.Invoices[key] = i.Id;
            invoices.Add(new OrderInvoiceDto
            {
                InvoiceKey = key,
                PathType = path,
                SourceMatch = match,
                CustomerMatch = i.CustomerId == ob.CustomerId,
                Status = i.Status switch
                {
                    InvoiceStatus.Confirmed => "confirmed",
                    InvoiceStatus.Cancelled => "cancelled",
                    _ => "draft"
                },
                Period = Period(i.RentalStartDateUtc, i.RentalEndDateUtc),
                ObligationCopies = path == "timesheet" ? new() : Copies(ob, i, obligationKeyByLine),
                Total = amounts ? Money(i.GrandTotal, scope.Currency!, "inclusive") : null,   // grand total includes tax
                EvidenceKeys = new() { Ev("invoice", i.Id) }
            });
        }

        // ── collections (amount scope): confirmed invoices that cover this order (of this order, or of its work) ──
        var collections = new List<CollectionDto>();
        var collectionSummary = new List<InvoiceCollection>();
        if (amounts)
        {
            foreach (var dto in invoices.Where(d => d.Status == "confirmed" && d.CustomerMatch
                                                    && (d.SourceMatch == "this_order" || d.SourceMatch.StartsWith("work:", StringComparison.Ordinal))))
            {
                var id = keys.Invoices[dto.InvoiceKey];
                var invoice = src.Invoices.First(i => i.Id == id);
                var paid = economics.PaidByInvoice.TryGetValue(id, out var p) ? p : 0m;
                var credits = economics.CreditsAppliedByInvoice.TryGetValue(id, out var c) ? c : 0m;
                collections.Add(new CollectionDto
                {
                    InvoiceKey = dto.InvoiceKey,
                    Paid = Money(paid, scope.Currency!, "inclusive"),
                    CreditsApplied = Money(credits, scope.Currency!, "inclusive")
                });
                collectionSummary.Add(new InvoiceCollection(id, invoice.GrandTotal, paid, credits));
            }
        }

        // ── costs (cost scope): vendor bills of sub-rentals linked to this order, each once; missing components named ──
        var costs = new List<OrderCostDto>();
        var missing = new List<MissingCostComponentDto>();
        var missingSummary = new List<MissingCostComponent>();
        var attributed = new List<Guid>();
        decimal? known = null;
        var costsComplete = true;
        if (costScope)
        {
            known = 0m;
            var srEvidence = economics.SubRentals.ToDictionary(r => r.Id, r => Ev("sub_rental", r.Id));
            foreach (var bill in economics.VendorBills.DistinctBy(b => b.Id))
            {
                var status = VendorBillStatus(bill.Status);
                if (status == "cancelled") continue;
                if (status is null) { costsComplete = false; continue; }   // unknown ERP status: not guessed
                costs.Add(new OrderCostDto
                {
                    CostKey = $"cost-{costs.Count + 1}",
                    Kind = "vendor_bill",
                    Status = status,
                    Amount = Money(bill.Amount, scope.Currency!, "inclusive"),
                    EvidenceKeys = new() { Ev("vendor_bill", bill.Id), srEvidence[bill.SubRentalOrderId] }
                });
                // A draft bill is listed (status draft) but is not a KNOWN cost yet (result schema: confirmed,
                // partially_paid, paid only).
                if (status == "draft") continue;
                known += bill.Amount;
                attributed.Add(bill.Id);
            }
            var billed = economics.VendorBills.Where(b => VendorBillStatus(b.Status) is "confirmed" or "partially_paid" or "paid")
                .Select(b => b.SubRentalOrderId).ToHashSet();
            var withoutBill = economics.SubRentals.Where(r => !billed.Contains(r.Id)).ToList();
            if (withoutBill.Count > 0)
            {
                missing.Add(new MissingCostComponentDto
                {
                    Component = "sub_rental_without_bill",
                    EvidenceKeys = withoutBill.Select(r => srEvidence[r.Id]).ToList()
                });
                missingSummary.Add(new MissingCostComponent("sub_rental_without_bill", withoutBill.Select(r => r.Id).ToList()));
            }
            if (economics.OwnedUnits.Count > 0)
            {
                var ownedLines = ob.Obligations.Where(o => o.UnitId is Guid u && economics.OwnedUnits.Contains(u)).ToList();
                missing.Add(new MissingCostComponentDto
                {
                    Component = "owned_unit_cost_unattributed",
                    // evidence = the order lines that carry an owned unit (index 1 of an obligation's evidence = its line)
                    EvidenceKeys = ownedLines.Select(o => obligations.First(x => x.ObligationKey == obligationKeyByLine[o.LineId]).EvidenceKeys[1]).ToList()
                });
                missingSummary.Add(new MissingCostComponent("owned_unit_cost_unattributed", economics.OwnedUnits.ToList()));
            }
            // The ERP has no allocation of operating expenses to an order; the engine says so instead of guessing.
            missing.Add(new MissingCostComponentDto { Component = "expense_not_allocated", EvidenceKeys = new() });
            missingSummary.Add(new MissingCostComponent("expense_not_allocated", Array.Empty<Guid>()));
        }

        var input = new OrderPerformanceInput
        {
            QuantificationPolicyVersion = null,   // EL-D07: no approved quantification policy
            CorrelationId = correlationId.ToString(),
            AssessmentDate = IntelligenceJson.Date(assessmentDate),
            Window = Window(ob.WindowStart, ob.WindowEndExclusive),
            Order = new OrderFactsDto
            {
                OrderKey = "order-1",
                StatusClass = ob.StatusClass switch
                {
                    OrderStatusClass.Billable => "billable",
                    OrderStatusClass.Closed => "closed",
                    OrderStatusClass.Cancelled => "cancelled",
                    _ => "not_started"
                },
                RateBasis = EffectiveObligationBuilder.RateBasisName(ob.RateBasis),
                CustomerKey = "cust-1"
            },
            Obligations = obligations,
            Deployments = deployments,
            Work = work,
            Invoices = invoices,
            Collections = collections,
            Costs = costs,
            MissingCostComponents = missing,
            Completeness = new CompletenessDto
            {
                Orders = "complete",
                Deployments = "complete",
                Work = "complete",
                Invoices = src.InvoicesComplete ? "complete" : "failed",
                Costs = !costScope ? "not_in_scope" : costsComplete ? "complete" : "failed"
            },
            Evidence = evidence
        };
        return new OrderInputBuild(input, keys)
        {
            Economics = new OrderEconomicsSummary(amounts, costScope, collectionSummary, known, attributed, missingSummary, costsComplete)
        };
    }

    /// <summary>
    /// Contract §3a: the invoice demonstrably covers an obligation when it holds EXACTLY ONE line whose SortOrder,
    /// Quantity, UnitRate and TaxPercent equal the obligation's order line. Text (name / plate) is never used.
    /// Engineering fallback (P04-A2 open): an edited or duplicated copy gives no proof.
    /// </summary>
    public static List<string> Copies(EffectiveObligation ob, OrderInvoiceSnapshot invoice, IReadOnlyDictionary<Guid, string> obligationKeyByLine)
    {
        var copies = new List<string>();
        foreach (var o in ob.Obligations)
        {
            var count = invoice.Lines.Count(l => l.SortOrder == o.SortOrder && l.Quantity == o.Quantity
                                                 && l.UnitRate == o.UnitRate && l.TaxPercent == o.TaxPercent);
            if (count == 1) copies.Add(obligationKeyByLine[o.LineId]);
        }
        return copies;
    }

    /// <summary>ERP vendor-bill status text -> contract code; "cancelled" is excluded; null = unknown (not guessed).</summary>
    public static string? VendorBillStatus(string status) => status switch
    {
        "Draft" => "draft",
        "Confirmed" => "confirmed",
        "PartiallyPaid" => "partially_paid",
        "Paid" => "paid",
        "Cancelled" => "cancelled",
        _ => null
    };

    /// <summary>Invoice rental period: ERP end dates are the last day (inclusive) -> exclusive end = next day.</summary>
    public static DateWindowDto? Period(DateTime? startUtc, DateTime? endUtc)
    {
        if (startUtc is not DateTime s) return null;
        var start = OwnedFleetProjectionBuilder.BusinessDate(s);
        var end = OwnedFleetProjectionBuilder.BusinessDate(endUtc ?? s).AddDays(1);
        if (end <= start) end = start.AddDays(1);
        return Window(start, end);
    }

    private static DateWindowDto Window(DateOnly start, DateOnly endExclusive)
        => new() { StartDate = IntelligenceJson.Date(start), EndDateExclusive = IntelligenceJson.Date(endExclusive) };

    /// <summary>Contract quantity format: plain decimal without trailing zeros (1, 2.5).</summary>
    public static string Decimal(decimal value)
    {
        var text = value.ToString("0.############", Inv);
        return text.StartsWith('-') ? "0" : text;
    }

    private static MoneyDto Money(decimal amount, string currency, string taxBasis)
        => new() { Amount = OwnedFleetProjectionBuilder.Amount(amount), Currency = currency, TaxBasis = taxBasis };
}
