using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Domain.Enums;

namespace EasyLift.Application.Features.Intelligence.Extensions;

/// <summary>Everything one extension preview reads, in one snapshot. <c>SubRentals</c> null = not in the caller's scope.</summary>
public sealed record ExtensionFacts(
    OrderTermsSnapshot Order,
    DateTime? PlannedReturnDateUtc,
    IReadOnlyList<EquipmentSnapshot> LineUnits,
    IReadOnlyList<EquipmentSnapshot> CategoryOwnedUnits,
    IReadOnlyList<OrderCommitmentSnapshot> OrderCommitments,
    IReadOnlyList<MobilizationSnapshot> OpenMobilizations,
    IReadOnlyList<MobilizationSnapshot> CompletedMobilizations,
    IReadOnlyList<MobilizationSnapshot> ThisOrderMobilizations,
    IReadOnlyList<SubRentalSnapshot>? SubRentals);

/// <summary>What an evidence key stands for, so the public result (EL-W05-05) can label and link it within field scope.</summary>
public sealed record ExtensionEvidenceSource(string Kind, Guid SourceId, Guid? OrderId);

/// <summary>Opaque keys -> EasyLift records. Never sent to the evaluator.</summary>
public sealed record ExtensionKeyMap(
    IReadOnlyDictionary<string, OrderTermLineSnapshot> Obligations,
    IReadOnlyDictionary<string, EquipmentSnapshot> Units,
    IReadOnlyDictionary<string, ExtensionCommitment> Commitments,
    IReadOnlyDictionary<string, ExtensionEvidenceSource> Evidence);

public sealed record BuiltExtensionInput(OrderExtensionInput Input, ExtensionKeyMap Keys);

/// <summary>
/// P05 (EL-W05-03, contract §3.4 - §4): ERP facts -> evaluator input with opaque keys only (no GUIDs, numbers, names,
/// plates, routes, rates or tokens). Only called for an assessable scenario.
/// </summary>
public static class ExtensionInputBuilder
{
    public const int MaxLines = 100;
    public const int MaxCandidates = 500;
    public const int MaxCommitments = 2000;
    public const int MaxEvidence = 3000;

    private static readonly IReadOnlySet<EquipmentStatus> NotReady = new HashSet<EquipmentStatus>
    {
        EquipmentStatus.UnderMaintenance, EquipmentStatus.UnderService, EquipmentStatus.Damaged,
        EquipmentStatus.Retired, EquipmentStatus.Purchasing
    };

    /// <summary>Thrown when a bound of contract §4 is exceeded (the request answers 503).</summary>
    public sealed class BoundsExceededException(string message) : Exception(message);

    public static BuiltExtensionInput Build(
        ExtensionFacts facts, ExtensionScenario scenario, DateOnly assessmentDate, DateTime assessedAtUtc, Guid correlationId)
    {
        if (!scenario.IsAssessable) throw new InvalidOperationException("Scenario is not assessable; the evaluator is not called.");
        var windowStart = scenario.WindowStart!.Value;
        var windowEnd = scenario.WindowEndExclusive!.Value;
        var order = facts.Order;
        if (order.Lines.Count > MaxLines) throw new BoundsExceededException("Too many order lines.");

        var observedAt = IntelligenceJson.Utc(assessedAtUtc);
        var evidence = new List<ExtensionEvidenceDto>();
        var evidenceMap = new Dictionary<string, ExtensionEvidenceSource>(StringComparer.Ordinal);
        string Ev(string kind, Guid id, Guid? orderId = null)
        {
            var key = $"ev-{evidence.Count + 1}";
            evidence.Add(new ExtensionEvidenceDto { EvidenceKey = key, Kind = kind, ObservedAt = observedAt });
            evidenceMap[key] = new ExtensionEvidenceSource(kind, id, orderId);
            return key;
        }

        var unitKeys = new Dictionary<Guid, string>();
        var unitMap = new Dictionary<string, EquipmentSnapshot>(StringComparer.Ordinal);
        string UnitKey(EquipmentSnapshot u)
        {
            if (!unitKeys.TryGetValue(u.Id, out var key))
            {
                key = $"unit-{unitKeys.Count + 1}";
                unitKeys[u.Id] = key;
                unitMap[key] = u;
            }
            return key;
        }

        Ev("order", order.Id, order.Id);
        var lineUnits = facts.LineUnits.ToDictionary(u => u.Id);
        IReadOnlySet<Guid> orderUnitIds = order.Lines.Where(l => l.EquipmentId is not null).Select(l => l.EquipmentId!.Value).ToHashSet();

        // ── Obligations (one per order line, in screen order) ──
        var obligations = new List<ExtensionObligationDto>();
        var obligationMap = new Dictionary<string, OrderTermLineSnapshot>(StringComparer.Ordinal);
        var obligationsByCategory = new Dictionary<Guid, List<string>>();
        foreach (var (line, i) in order.Lines.Select((l, i) => (l, i + 1)))
        {
            var key = $"obl-{i}";
            obligationMap[key] = line;
            var keys = new List<string> { Ev("order_line", line.Id, order.Id) };
            if (line.EquipmentId is not Guid uid || !lineUnits.TryGetValue(uid, out var unit))
            {
                obligations.Add(new ExtensionObligationDto
                {
                    ObligationKey = key, UnitKey = null, Ownership = null, UnitStatusClass = null,
                    SupplierCover = new List<DateWindowDto>(), EvidenceKeys = keys
                });
                continue;
            }
            keys.Add(Ev("unit", unit.Id));
            var ownership = Ownership(unit);
            var cover = new List<DateWindowDto>();
            if (ownership == "supplier" && facts.SubRentals is not null)
            {
                foreach (var sr in SupplierCover(unit, order.Id, facts.SubRentals))
                {
                    cover.Add(Window(OwnedFleetProjectionBuilder.BusinessDate(sr.RentalStartDateUtc),
                        OwnedFleetProjectionBuilder.BusinessDate(sr.RentalEndDateUtc ?? sr.ExpectedReturnDateUtc!.Value)));
                    keys.Add(Ev("sub_rental", sr.Id));
                }
            }
            obligations.Add(new ExtensionObligationDto
            {
                ObligationKey = key, UnitKey = UnitKey(unit), Ownership = ownership, UnitStatusClass = StatusClass(unit),
                SupplierCover = cover, EvidenceKeys = keys
            });
            if (unit.CategoryId is Guid cat)
            {
                if (!obligationsByCategory.TryGetValue(cat, out var list)) obligationsByCategory[cat] = list = new List<string>();
                list.Add(key);
            }
        }

        // ── Replacement candidates: owned, active, ready, same category, not on this order (max 100 per category) ──
        var candidateUnits = SelectCandidates(facts.CategoryOwnedUnits, obligationsByCategory.Keys.ToHashSet(), orderUnitIds);
        foreach (var unit in candidateUnits) UnitKey(unit);
        if (candidateUnits.Count > MaxCandidates) throw new BoundsExceededException("Too many replacement candidates.");

        // ── Commitments of the line units and the candidates (contract §3.4) ──
        var known = unitMap.Values.ToDictionary(u => u.Id);
        var classified = CommitmentClassifier.Classify(
            order.Id, windowStart, assessmentDate, known,
            facts.OrderCommitments.Where(c => known.ContainsKey(c.EquipmentId)).ToList(),
            facts.OpenMobilizations.Where(m => known.ContainsKey(m.EquipmentId)).ToList(),
            facts.CompletedMobilizations, facts.ThisOrderMobilizations);
        if (classified.Count > MaxCommitments) throw new BoundsExceededException("Too many commitments.");

        var commitments = new List<ExtensionCommitmentDto>();
        var commitmentMap = new Dictionary<string, ExtensionCommitment>(StringComparer.Ordinal);
        foreach (var c in classified)
        {
            var key = $"cmt-{commitments.Count + 1}";
            commitmentMap[key] = c;
            var evKind = c.Kind == "rental_order" ? "other_order_line" : "mobilization";
            commitments.Add(new ExtensionCommitmentDto
            {
                CommitmentKey = key, UnitKey = unitKeys[c.EquipmentId], Kind = c.Kind, HoldClass = c.HoldClass,
                Interval = new OpenIntervalDto
                {
                    StartDate = c.Start is DateOnly s ? IntelligenceJson.Date(s) : null,
                    EndDateExclusive = c.EndExclusive is DateOnly e ? IntelligenceJson.Date(e) : null
                },
                EvidenceKeys = new List<string> { Ev(evKind, c.SourceId, c.OrderId) }
            });
        }

        var candidates = candidateUnits.Select(x => new ReplacementCandidateDto
        {
            UnitKey = unitKeys[x.Id], ForObligationKeys = obligationsByCategory[x.CategoryId!.Value].ToList(),
            UnitStatusClass = StatusClass(x), EvidenceKeys = new List<string> { Ev("unit", x.Id) }
        }).ToList();
        if (evidence.Count > MaxEvidence) throw new BoundsExceededException("Too many evidence entries.");

        var input = new OrderExtensionInput
        {
            CorrelationId = correlationId.ToString(),
            AssessmentDate = IntelligenceJson.Date(assessmentDate),
            Scenario = new ExtensionScenarioDto
            {
                OrderKey = "order-1",
                CurrentLastDay = IntelligenceJson.Date(scenario.CurrentLastDay!.Value),
                ProposedLastDay = IntelligenceJson.Date(scenario.ProposedLastDay),
                AdditionalWindow = Window(windowStart, windowEnd)
            },
            Obligations = obligations,
            ReplacementCandidates = candidates,
            Commitments = commitments,
            Completeness = new ExtensionCompletenessDto
            {
                Orders = "complete", Mobilizations = "complete", Units = "complete",
                SubRentals = facts.SubRentals is null ? "not_in_scope" : "complete"
            },
            Evidence = evidence
        };
        return new BuiltExtensionInput(input, new ExtensionKeyMap(obligationMap, unitMap, commitmentMap, evidenceMap));
    }

    /// <summary>
    /// Replacement candidates (contract §3.5): owned, active, ready units of the line units' categories that are not on
    /// this order; at most 100 per category (P01 limit), in category then equipment-code order. Used by the reads too,
    /// so commitments are read only for these units.
    /// </summary>
    public static IReadOnlyList<EquipmentSnapshot> SelectCandidates(
        IEnumerable<EquipmentSnapshot> categoryOwnedUnits, IReadOnlySet<Guid> categories, IReadOnlySet<Guid> orderUnitIds)
        => categoryOwnedUnits
            .Where(u => u.CategoryId is Guid c && categories.Contains(c))
            .Where(u => u.IsOwned && u.IsActive && !NotReady.Contains(u.Status) && !orderUnitIds.Contains(u.Id))
            .GroupBy(u => u.CategoryId!.Value)
            .OrderBy(g => g.Key)
            .SelectMany(g => g.OrderBy(u => u.EquipmentCode, StringComparer.Ordinal).ThenBy(u => u.Id)
                .Take(OwnedFleetProjectionBuilder.MaxCandidatesPerCategory))
            .ToList();

    /// <summary>owned | investor | supplier. Sponsor, C/O Sponsor and Muroor have no approved mapping (EL-D04): treated
    /// as a supplier unit without cover, so the line can never be shown without a pending check.</summary>
    public static string Ownership(EquipmentSnapshot unit) => unit.SourceType switch
    {
        VehicleSourceType.Own => "owned",
        VehicleSourceType.Investor => "investor",
        _ => "supplier"
    };

    public static string StatusClass(EquipmentSnapshot unit)
        => NotReady.Contains(unit.Status) ? "not_ready"
         : unit.Status == EquipmentStatus.Available ? "available"
         : "in_use";

    /// <summary>
    /// Confirmed / Mobilized sub-rentals linked to this order, with the unit's supplier and plate (P02 plate rule),
    /// and a known end. Window end day not included (P02 shorter reading).
    /// </summary>
    public static IEnumerable<SubRentalSnapshot> SupplierCover(EquipmentSnapshot unit, Guid orderId, IReadOnlyList<SubRentalSnapshot> subRentals)
    {
        if (unit.SourceType != VehicleSourceType.Supplier || unit.SourceSupplierId is null) yield break;
        var plate = NormalizePlate(unit.PlateNumber);
        if (plate is null) yield break;
        foreach (var sr in subRentals.OrderBy(s => s.RentalStartDateUtc).ThenBy(s => s.Id))
        {
            if (sr.LinkedRentalOrderId != orderId) continue;
            if (sr.Status is not (SubRentalOrderStatus.Confirmed or SubRentalOrderStatus.Mobilized)) continue;
            if (sr.SupplierId != unit.SourceSupplierId || NormalizePlate(sr.PlateNumber) != plate) continue;
            if (sr.RentalEndDateUtc is null && sr.ExpectedReturnDateUtc is null) continue;
            var start = OwnedFleetProjectionBuilder.BusinessDate(sr.RentalStartDateUtc);
            var end = OwnedFleetProjectionBuilder.BusinessDate(sr.RentalEndDateUtc ?? sr.ExpectedReturnDateUtc!.Value);
            if (start < end) yield return sr;
        }
    }

    /// <summary>Same normalisation as the P02 supplier plate rule: letters and digits only, upper case.</summary>
    public static string? NormalizePlate(string? plate)
    {
        if (string.IsNullOrWhiteSpace(plate)) return null;
        var chars = plate.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray();
        return chars.Length == 0 ? null : new string(chars);
    }

    private static DateWindowDto Window(DateOnly start, DateOnly endExclusive)
        => new() { StartDate = IntelligenceJson.Date(start), EndDateExclusive = IntelligenceJson.Date(endExclusive) };
}
