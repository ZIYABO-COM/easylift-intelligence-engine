using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Orders;
using EasyLift.Application.Features.Intelligence.Quotations;

namespace EasyLift.Application.Features.Intelligence.Extensions;

/// <summary>
/// What the caller may see (contract §7). Built by the controller from permissions and configuration.
/// <c>OtherOrderIdentityAllowed</c> = level B: the default-off approval switch
/// Intelligence:OrderExtension:OtherOrderIdentityApproved AND Sales.RentalOrders.View AND the ERP's own access rule for
/// opening that order (at ERP 273a07b the order-detail endpoint applies the permission only, no record scope).
/// <c>History</c> null = no Intelligence.OrderPerformance.View (history not in scope, P04 not called).
/// </summary>
public sealed record ExtensionAccess(
    bool CanViewRentalOrders,
    bool OtherOrderIdentityAllowed,
    bool CanOpenEquipment,
    bool CanViewSubRentals,
    OrderPerformanceAccess? History);

/// <summary>
/// P05 (EL-W05-05, contract §6 - §7): validated evaluation -> public order_extension_result. Opaque keys become public
/// evidence IDs: only the evidence that supports the returned result is listed, renumbered E1..En without gaps, so
/// neither a withheld identity nor unused evaluator input can be counted. Links only to approved EasyLift screens and only within the caller's scope. Another
/// order's number and link only at level B; its customer, site, rates and full period never.
/// </summary>
public static class ExtensionResultMapper
{
    private static readonly string[] LimitationOrder =
    {
        "historical_terms_unavailable", "rules_unconfirmed", "term_end_from_planned_return",
        "additional_window_starts_before_assessment_date", "other_order_identity_withheld", "history_not_in_scope",
        "history_unavailable", "customer_exposure_not_shown"
    };

    public static OrderExtensionResultDto Map(
        ExtensionFacts facts, ExtensionScenario scenario, BuiltExtensionInput built, OrderExtensionEvaluation ev,
        ExtensionAccess access, ExtensionHistoryDto history, DateTime assessedAtUtc, DateOnly assessmentDate)
    {
        var keys = built.Keys;
        var input = built.Input;
        var withheld = false;

        // EL-W05-05 review §6 (G-P05-08): publish ONLY the evidence that supports what this caller receives — the order
        // itself, the line evidence, the conflict / hold evidence, the shortened-extension evidence and the evidence of
        // replacement candidates actually returned. Evidence that was only evaluator input (for example a candidate
        // that was not eligible, and that candidate's own bookings) is never published, so its existence or count cannot
        // be learnt. Public IDs are renumbered E1..En in input order, without gaps (same rule as P04 G-P04-16).
        var used = new HashSet<string>(StringComparer.Ordinal) { input.Evidence[0].EvidenceKey };   // ev-1 = this order
        string FirstKey(string commitmentKey) => input.Commitments.First(x => x.CommitmentKey == commitmentKey).EvidenceKeys[0];
        foreach (var l in ev.Lines)
        {
            used.UnionWith(l.EvidenceKeys);
            foreach (var h in l.Conflicts) used.Add(FirstKey(h.CommitmentKey));
            foreach (var h in l.OtherHolds) used.Add(FirstKey(h.CommitmentKey));
        }
        if (ev.Alternatives.ShortenedExtension is ShortenedExtensionDto sx) used.UnionWith(sx.EvidenceKeys);
        foreach (var c in ev.Alternatives.Replacements.SelectMany(r => r.Candidates)) used.Add(c.EvidenceKeys[0]);
        var publicIds = input.Evidence.Where(e => used.Contains(e.EvidenceKey))
            .Select((e, i) => (e.EvidenceKey, Id: $"E{i + 1}"))
            .ToDictionary(x => x.EvidenceKey, x => x.Id, StringComparer.Ordinal);
        string Pub(string evidenceKey) => publicIds[evidenceKey];

        PublicHoldDto Hold(string commitmentKey, string holdClass, DateWindowDto overlap)
        {
            var c = keys.Commitments[commitmentKey];
            OrderReferenceDto? reference = null;
            if (c.Kind == "rental_order" && access.OtherOrderIdentityAllowed && c.OrderId is Guid oid && c.OrderNumber is string number)
                reference = new OrderReferenceDto { OrderId = oid.ToString(), OrderNumber = number, Href = $"/rental-orders/{oid}" };
            if (c.Kind == "rental_order" && reference is null) withheld = true;
            var s = DateOnly.ParseExact(overlap.StartDate, "yyyy-MM-dd");
            var e = DateOnly.ParseExact(overlap.EndDateExclusive, "yyyy-MM-dd");
            return new PublicHoldDto
            {
                Overlap = overlap, Days = e.DayNumber - s.DayNumber, HoldClass = holdClass, CommitmentKind = c.Kind,
                Reference = reference,
                EvidenceId = Pub(FirstKey(commitmentKey))
            };
        }

        PublicExtensionUnitDto? Unit(string? unitKey)
        {
            if (unitKey is null) return null;
            var u = keys.Units[unitKey];
            return new PublicExtensionUnitDto
            {
                UnitId = u.Id.ToString(), Code = u.EquipmentCode, Ownership = ExtensionInputBuilder.Ownership(u),
                Href = access.CanOpenEquipment ? $"/equipment/{u.Id}" : null
            };
        }

        var obligations = input.Obligations.ToDictionary(o => o.ObligationKey, StringComparer.Ordinal);
        var lines = ev.Lines.Select(l =>
        {
            var line = keys.Obligations[l.ObligationKey];
            return new PublicExtensionLineDto
            {
                LineId = line.Id.ToString(),
                Label = Label(line),
                Unit = Unit(obligations[l.ObligationKey].UnitKey),
                State = l.State,
                Reasons = l.ReasonCodes.ToList(),
                Conditions = l.Conditions.ToList(),
                Conflicts = l.Conflicts.Select(h => Hold(h.CommitmentKey, "confirmed", h.Overlap)).ToList(),
                OtherHolds = l.OtherHolds.Select(h => Hold(h.CommitmentKey, h.HoldClass, h.Overlap)).ToList(),
                AdjacentCommitment = l.AdjacentCommitmentKeys.Count > 0,
                LastFreeDay = l.LastFreeDay,
                NextCheck = l.NextCheck,
                EvidenceIds = l.EvidenceKeys.Select(Pub).ToList()
            };
        }).ToList();

        PublicShortenedExtensionDto? shortened = null;
        if (ev.Alternatives.ShortenedExtension is ShortenedExtensionDto se)
        {
            var day = DateOnly.ParseExact(se.ProposedLastDay, "yyyy-MM-dd");
            shortened = new PublicShortenedExtensionDto
            {
                ProposedLastDay = se.ProposedLastDay,
                AdditionalDays = day.DayNumber - scenario.CurrentLastDay!.Value.DayNumber,
                Conditions = se.Conditions.ToList(),
                EvidenceIds = se.EvidenceKeys.Select(Pub).ToList()
            };
        }

        var replacements = ev.Alternatives.Replacements.Select(r => new PublicReplacementDto
        {
            LineId = keys.Obligations[r.ObligationKey].Id.ToString(),
            SwapWindow = r.SwapWindow,
            Candidates = r.Candidates.Select(c =>
            {
                var u = keys.Units[c.UnitKey];
                return new PublicReplacementCandidateDto
                {
                    UnitId = u.Id.ToString(), Code = u.EquipmentCode,
                    Href = access.CanOpenEquipment ? $"/equipment/{u.Id}" : null,
                    Conditions = c.Conditions.ToList(), EvidenceId = Pub(c.EvidenceKeys[0])
                };
            }).ToList(),
            NoneFound = r.NoneFound
        }).ToList();

        var evidence = input.Evidence.Where(e => publicIds.ContainsKey(e.EvidenceKey)).Select(e =>
        {
            var src = keys.Evidence[e.EvidenceKey];
            string? href = src.Kind switch
            {
                "order" or "order_line" => $"/rental-orders/{facts.Order.Id}",
                "unit" => access.CanOpenEquipment ? $"/equipment/{src.SourceId}" : null,
                "other_order_line" => access.OtherOrderIdentityAllowed && src.OrderId is Guid oid ? $"/rental-orders/{oid}" : null,
                "sub_rental" => access.CanViewSubRentals ? $"/sub-rental-orders/{src.SourceId}" : null,
                _ => null      // mobilizations have no deep link
            };
            return new PublicExtensionEvidenceDto { Id = Pub(e.EvidenceKey), Kind = e.Kind, ObservedAt = e.ObservedAt, Href = href };
        }).ToList();

        return new OrderExtensionResultDto
        {
            CorrelationId = ev.CorrelationId,
            Order = Anchor(facts, scenario, assessedAtUtc),
            Outcome = ev.Outcome,
            OutcomeReasons = ev.OutcomeReasons.ToList(),
            Lines = lines,
            Alternatives = new PublicExtensionAlternativesDto
            {
                ShortenedExtension = shortened,
                ShortenedNotOfferedReason = ev.Alternatives.ShortenedNotOfferedReason,
                Replacements = replacements
            },
            History = history,
            Limitations = Limitations(scenario, assessmentDate, withheld, history),
            Evidence = evidence
        };
    }

    /// <summary>Scenario-level not assessable (contract §3.2 / §3.3): answered without calling the evaluator.</summary>
    public static OrderExtensionResultDto NotAssessable(
        ExtensionFacts facts, ExtensionScenario scenario, ExtensionHistoryDto history, Guid correlationId,
        DateTime assessedAtUtc, DateOnly assessmentDate) => new()
    {
        CorrelationId = correlationId.ToString(),
        Order = Anchor(facts, scenario, assessedAtUtc),
        Outcome = "not_assessable",
        OutcomeReasons = new List<string> { scenario.NotAssessableReason! },
        Lines = new List<PublicExtensionLineDto>(),
        Alternatives = new PublicExtensionAlternativesDto
        {
            ShortenedExtension = null, ShortenedNotOfferedReason = null, Replacements = new List<PublicReplacementDto>()
        },
        History = history,
        Limitations = Limitations(scenario, assessmentDate, false, history),
        Evidence = new List<PublicExtensionEvidenceDto>
        {
            new() { Id = "E1", Kind = "order", ObservedAt = IntelligenceJson.Utc(assessedAtUtc), Href = $"/rental-orders/{facts.Order.Id}" }
        }
    };

    private static ExtensionOrderAnchorDto Anchor(ExtensionFacts facts, ExtensionScenario scenario, DateTime assessedAtUtc) => new()
    {
        OrderId = facts.Order.Id.ToString(),
        OrderNumber = facts.Order.OrderNumber,
        Stamp = IntelligenceJson.Utc(facts.Order.StampUtc),
        AssessedAt = IntelligenceJson.Utc(assessedAtUtc),
        CurrentLastDay = scenario.CurrentLastDay is DateOnly c ? IntelligenceJson.Date(c) : null,
        CurrentLastDaySource = scenario.CurrentLastDaySource,
        ProposedLastDay = IntelligenceJson.Date(scenario.ProposedLastDay),
        AdditionalWindow = scenario.IsAssessable
            ? new DateWindowDto
            {
                StartDate = IntelligenceJson.Date(scenario.WindowStart!.Value),
                EndDateExclusive = IntelligenceJson.Date(scenario.WindowEndExclusive!.Value)
            }
            : null
    };

    private static List<string> Limitations(ExtensionScenario scenario, DateOnly assessmentDate, bool withheld, ExtensionHistoryDto history)
    {
        var set = new HashSet<string>(StringComparer.Ordinal)
        {
            "historical_terms_unavailable", "rules_unconfirmed", "customer_exposure_not_shown"
        };
        if (scenario.CurrentLastDaySource == "planned_return_date") set.Add("term_end_from_planned_return");
        if (scenario.WindowStart is DateOnly ws && ws < assessmentDate) set.Add("additional_window_starts_before_assessment_date");
        if (withheld) set.Add("other_order_identity_withheld");
        if (history.Availability == "not_in_scope") set.Add("history_not_in_scope");
        if (history.Availability == "unavailable") set.Add("history_unavailable");
        return LimitationOrder.Where(set.Contains).ToList();
    }

    private static string Label(OrderTermLineSnapshot line)
    {
        var label = string.IsNullOrWhiteSpace(line.Description) ? $"Line {line.SortOrder}" : line.Description.Trim();
        return label.Length <= 200 ? label : label[..200];
    }
}
