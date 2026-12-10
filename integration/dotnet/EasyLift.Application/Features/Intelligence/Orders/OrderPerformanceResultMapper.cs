using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;

namespace EasyLift.Application.Features.Intelligence.Orders;

/// <summary>What the caller may see and open (EL-W04-05). Links follow the existing ERP view permissions.</summary>
public sealed record OrderPerformanceAccess(
    bool CanViewRentalOrders,
    bool CanOpenInvoices,
    bool CanOpenTimesheets,
    bool CanOpenSubRentals,
    bool AmountsAllowed,
    bool CostsAllowed);

/// <summary>
/// P04 (EL-W04-05): turns a validated evaluation into the public order_performance_result. Opaque evidence keys become
/// public evidence IDs (ev-7 -> E7); links are built here from the key map, only to approved EasyLift screens and only
/// when the caller may open that screen. Amounts and costs appear only when they were in scope (else null).
/// </summary>
public static class OrderPerformanceResultMapper
{
    public static OrderPerformanceResultDto Map(
        EffectiveObligation ob, OrderInputBuild build, OrderPerformanceEvaluation ev, OrderPerformanceAccess access,
        OrderFieldScope scope, DateTime assessedAtUtc)
    {
        var input = build.Input;
        var keys = build.Keys;

        // EL-W04-06 (P04 review, EL-P01 / EL-P02 / EL-P05): a caller without Finance.Invoices.View must not learn
        // that particular invoices exist. Invoice evidence is therefore removed HERE, at the server response
        // boundary: no invoice evidence entries, no invoice IDs in segments, empty unlinked / overlapping lists, no
        // collections. Coverage states and reason codes of THIS order's obligations stay (they are the purpose of
        // Intelligence.OrderPerformance.View and identify no invoice); the evaluation itself is unchanged (EL-T14).
        var hideInvoices = !access.CanOpenInvoices;
        var withheld = hideInvoices
            ? keys.Evidence.Where(kv => kv.Value.Kind == "invoice").Select(kv => kv.Key).ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        // Public IDs are numbered over the VISIBLE evidence only (E1, E2, ... without gaps), so a hidden invoice does
        // not show up as a missing number either (no indirect count, EL-P02).
        var publicIds = input.Evidence.Where(e => !withheld.Contains(e.EvidenceKey))
            .Select((e, i) => (e.EvidenceKey, Id: $"E{i + 1}"))
            .ToDictionary(x => x.EvidenceKey, x => x.Id, StringComparer.Ordinal);
        string Pub(string evidenceKey) => publicIds[evidenceKey];

        // ── obligations and segments (evaluation order = input order) ──
        var obligations = new List<PublicObligationDto>();
        var n = 0;
        for (var i = 0; i < ob.Obligations.Count; i++)
        {
            var plan = ob.Obligations[i];
            var dto = input.Obligations[i];
            var segments = new List<PublicSegmentDto>();
            foreach (var _ in dto.Segments)
            {
                var s = ev.Segments[n++];
                segments.Add(new PublicSegmentDto
                {
                    Period = s.Period,
                    State = s.State,
                    Reasons = s.ReasonCodes.ToList(),
                    NextCheck = s.NextCheck,
                    EvidenceIds = s.EvidenceKeys.Where(k => !withheld.Contains(k)).Select(Pub).ToList()
                });
            }
            obligations.Add(new PublicObligationDto
            {
                ObligationId = plan.LineId.ToString(),
                Label = Label(plan),
                UnitId = plan.UnitId?.ToString(),
                UnitRate = dto.UnitRate,
                Segments = segments
            });
        }

        // ── billing summary ──
        int Count(string state) => ev.Segments.Count(s => s.State == state);
        var invoiceEvidence = input.Invoices.ToDictionary(i => i.InvoiceKey, i => i.EvidenceKeys[0], StringComparer.Ordinal);
        var unlinked = hideInvoices ? new List<string>() : input.Invoices
            .Where(i => i.Status != "cancelled" && i.SourceMatch == "none" && i.CustomerMatch)
            .Select(i => Pub(i.EvidenceKeys[0])).ToList();
        var invoiceEvKeys = invoiceEvidence.Values.ToHashSet(StringComparer.Ordinal);
        var overlapping = hideInvoices ? new List<string>() : ev.Segments.Where(s => s.ReasonCodes.Contains("overlapping_coverage"))
            .SelectMany(s => s.EvidenceKeys).Where(invoiceEvKeys.Contains).Distinct().Select(Pub).ToList();

        // ── collections (amount scope) ──
        List<PublicCollectionDto>? collections = null;
        if (build.Economics.AmountsInScope && !hideInvoices)   // amounts already require Finance.Invoices.View; kept explicit
        {
            var byInvoice = keys.Invoices.ToDictionary(kv => kv.Value, kv => kv.Key);
            collections = build.Economics.Collections.Select(c => new PublicCollectionDto
            {
                InvoiceId = Pub(invoiceEvidence[byInvoice[c.InvoiceId]]),
                Invoiced = Money(c.Invoiced, scope.Currency!),
                Paid = Money(c.Paid, scope.Currency!),
                CreditsApplied = Money(c.CreditsApplied, scope.Currency!)
            }).ToList();
        }

        // ── costs (cost scope; withheld when the cost read is incomplete) ──
        PublicCostsDto? costs = null;
        if (build.Economics.CostsInScope && build.Economics.CostsComplete)
        {
            costs = new PublicCostsDto
            {
                KnownAttributable = input.Costs.Where(c => c.Status != "draft").Select(c => new KnownCostDto
                {
                    EvidenceId = Pub(c.EvidenceKeys[0]),
                    Amount = c.Amount!,
                    Status = c.Status
                }).ToList(),
                MissingComponents = input.MissingCostComponents.Select(m => new MissingComponentDto
                {
                    Component = m.Component,
                    EvidenceIds = m.EvidenceKeys.Select(Pub).ToList()
                }).ToList()
            };
        }

        // ── evidence with links to approved screens only ──
        var evidence = input.Evidence.Where(e => !withheld.Contains(e.EvidenceKey)).Select(e =>
        {
            var (kind, id) = keys.Evidence[e.EvidenceKey];
            string? href = kind switch
            {
                "order" or "order_line" => $"/rental-orders/{ob.OrderId}",
                "invoice" when access.CanOpenInvoices => $"/invoices/{id}",
                "timesheet" when access.CanOpenTimesheets => $"/timesheets/{id}",
                "sub_rental" when access.CanOpenSubRentals => $"/sub-rental-orders/{id}",
                _ => null   // deployments: list route only; vendor bills: no approved deep link
            };
            return new PublicOrderEvidenceDto { Id = Pub(e.EvidenceKey), Kind = kind, ObservedAt = e.ObservedAt, Href = href };
        }).ToList();

        return new OrderPerformanceResultDto
        {
            CorrelationId = input.CorrelationId,
            Order = new OrderAnchorDto
            {
                OrderId = ob.OrderId.ToString(),
                OrderNumber = Truncate(ob.OrderNumber, 64, "order"),
                Stamp = IntelligenceJson.Utc(ob.StampUtc),
                AssessedAt = IntelligenceJson.Utc(assessedAtUtc),
                Window = input.Window,
                WindowSource = ob.WindowSource == WindowSource.Request ? "request" : "order_period",
                RateBasis = EffectiveObligationBuilder.RateBasisName(ob.RateBasis)
            },
            Obligations = obligations,
            BillingSummary = new BillingSummaryDto
            {
                Counts = new StateCountsDto
                {
                    NotAssessable = Count("not_assessable"), PeriodOpen = Count("period_open"),
                    ReconciliationRequired = Count("reconciliation_required"), CoveredConfirmed = Count("covered_confirmed"),
                    CoveredAlternate = Count("covered_alternate"), PendingDraft = Count("pending_draft"), VerifiedGap = Count("verified_gap")
                },
                UnlinkedInvoiceIds = unlinked,
                OverlappingInvoiceIds = overlapping
            },
            Collections = collections,
            Costs = costs,
            Limitations = ev.Limitations.ToList(),
            Evidence = evidence
        };
    }

    /// <summary>
    /// Evaluation for an order without a known period (G-P04-08): every segment was decided from the order terms, so
    /// the evaluator is not called. Same validation and mapping as an evaluator answer.
    /// </summary>
    public static OrderPerformanceEvaluation FromOrderTerms(OrderPerformanceInput input, EffectiveObligation ob)
    {
        var segments = new List<SegmentResultDto>();
        for (var i = 0; i < ob.Obligations.Count; i++)
            for (var j = 0; j < ob.Obligations[i].Segments.Count; j++)
            {
                var plan = ob.Obligations[i].Segments[j];
                segments.Add(new SegmentResultDto
                {
                    ObligationKey = input.Obligations[i].ObligationKey,
                    Period = input.Obligations[i].Segments[j],
                    State = plan.PreState!,
                    ReasonCodes = plan.Reasons.ToList(),
                    EvidenceKeys = new() { input.Obligations[i].EvidenceKeys[1] },
                    NextCheck = plan.NextCheck
                });
            }
        return new OrderPerformanceEvaluation
        {
            Kind = "order_performance_evaluation",
            SchemaVersion = input.SchemaVersion,
            RuleVersion = input.RuleVersion,
            CorrelationId = input.CorrelationId,
            Segments = segments,
            Quantification = new QuantificationDto { Withheld = true, Reason = "basis_not_approved", Gaps = new() },
            Limitations = ob.Limitations.ToList()
        };
    }

    private static string Label(ObligationPlan plan)
    {
        var text = plan.Label?.Trim();
        return string.IsNullOrEmpty(text) ? $"Line {plan.SortOrder}" : Truncate(text, 200, $"Line {plan.SortOrder}");
    }

    private static string Truncate(string value, int max, string fallback)
        => string.IsNullOrEmpty(value) ? fallback : value.Length <= max ? value : value[..max];

    private static MoneyDto Money(decimal amount, string currency)
        => new() { Amount = OwnedFleetProjectionBuilder.Amount(amount), Currency = currency, TaxBasis = "inclusive" };
}
