namespace EasyLift.Application.Features.Intelligence.Contracts;

// P05 (EL-W05-04 / 05): C# shapes of the PUBLIC order-extension messages (contract §2 and §6,
// contracts/order-extension-v1/order-extension-v1.schema.json). Same JSON settings as v1 (IntelligenceJson.Options).
// The P04 state counts are reused as they are (StateCountsDto), so the history carries P04's own numbers.

public sealed class OrderExtensionRequest
{
    public required string Kind { get; init; }
    public required string SchemaVersion { get; init; }
    public string? ExpectedStamp { get; init; }
    public required string ProposedLastDay { get; init; }
}

public sealed class OrderExtensionResultDto
{
    public string Kind { get; init; } = "order_extension_result";
    public string SchemaVersion { get; init; } = ExtensionContractVersions.Schema;
    public string RuleVersion { get; init; } = ExtensionContractVersions.Rule;
    public required string CorrelationId { get; init; }
    public required ExtensionOrderAnchorDto Order { get; init; }
    public required string Outcome { get; init; }
    public required List<string> OutcomeReasons { get; init; }
    public required List<PublicExtensionLineDto> Lines { get; init; }
    public required PublicExtensionAlternativesDto Alternatives { get; init; }
    public required ExtensionHistoryDto History { get; init; }
    public required List<string> Limitations { get; init; }
    public required List<PublicExtensionEvidenceDto> Evidence { get; init; }
}

public sealed class ExtensionOrderAnchorDto
{
    public required string OrderId { get; init; }
    public required string OrderNumber { get; init; }
    public required string Stamp { get; init; }
    public required string AssessedAt { get; init; }
    public string Timezone { get; init; } = "Asia/Dubai";
    public string TermsBasis { get; init; } = "current_known_terms";
    public required string? CurrentLastDay { get; init; }
    public required string? CurrentLastDaySource { get; init; }
    public required string ProposedLastDay { get; init; }
    public required DateWindowDto? AdditionalWindow { get; init; }
    public string Scenario { get; init; } = "proposed_extension_not_saved";
}

public sealed class PublicExtensionUnitDto
{
    public required string UnitId { get; init; }
    public required string Code { get; init; }
    public required string Ownership { get; init; }
    public required string? Href { get; init; }
}

public sealed class OrderReferenceDto
{
    public required string OrderId { get; init; }
    public required string OrderNumber { get; init; }
    public required string Href { get; init; }
}

public sealed class PublicHoldDto
{
    public required DateWindowDto Overlap { get; init; }
    public required int Days { get; init; }
    public required string HoldClass { get; init; }
    public required string CommitmentKind { get; init; }
    public required OrderReferenceDto? Reference { get; init; }
    public required string EvidenceId { get; init; }
}

public sealed class PublicExtensionLineDto
{
    public required string LineId { get; init; }
    public required string Label { get; init; }
    public required PublicExtensionUnitDto? Unit { get; init; }
    public required string State { get; init; }
    public required List<string> Reasons { get; init; }
    public required List<string> Conditions { get; init; }
    public required List<PublicHoldDto> Conflicts { get; init; }
    public required List<PublicHoldDto> OtherHolds { get; init; }
    public required bool AdjacentCommitment { get; init; }
    public required string? LastFreeDay { get; init; }
    public required string NextCheck { get; init; }
    public required List<string> EvidenceIds { get; init; }
}

public sealed class PublicShortenedExtensionDto
{
    public required string ProposedLastDay { get; init; }
    public required int AdditionalDays { get; init; }
    public string State { get; init; } = "conditional";
    public required List<string> Conditions { get; init; }
    public required List<string> EvidenceIds { get; init; }
}

public sealed class PublicReplacementCandidateDto
{
    public required string UnitId { get; init; }
    public required string Code { get; init; }
    public required string? Href { get; init; }
    public string State { get; init; } = "conditional";
    public required List<string> Conditions { get; init; }
    public required string EvidenceId { get; init; }
}

public sealed class PublicReplacementDto
{
    public required string LineId { get; init; }
    public required DateWindowDto SwapWindow { get; init; }
    public required List<PublicReplacementCandidateDto> Candidates { get; init; }
    public required bool NoneFound { get; init; }
}

public sealed class PublicExtensionAlternativesDto
{
    public required PublicShortenedExtensionDto? ShortenedExtension { get; init; }
    public required string? ShortenedNotOfferedReason { get; init; }
    public required List<PublicReplacementDto> Replacements { get; init; }
    public string Ranking { get; init; } = "not_ranked";
}

public sealed class CollectionsTotalsDto
{
    public required MoneyDto Invoiced { get; init; }
    public required MoneyDto Paid { get; init; }
    public required MoneyDto CreditsApplied { get; init; }
}

/// <summary>Contract §3.10: the accepted P04 result of the same order, summarised — never recomputed or extrapolated.</summary>
public sealed class ExtensionHistoryDto
{
    public required string Availability { get; init; }          // shown | not_in_scope | unavailable
    public string Basis { get; init; } = "current_term_only";
    public required DateWindowDto? Window { get; init; }
    public required StateCountsDto? BillingCounts { get; init; }
    public required CollectionsTotalsDto? CollectionsTotals { get; init; }
    public required MoneyDto? KnownCosts { get; init; }
    public required List<string>? MissingCostComponents { get; init; }
    public required List<string>? P04Limitations { get; init; }
}

public sealed class PublicExtensionEvidenceDto
{
    public required string Id { get; init; }
    public required string Kind { get; init; }
    public required string ObservedAt { get; init; }
    public required string? Href { get; init; }
}
