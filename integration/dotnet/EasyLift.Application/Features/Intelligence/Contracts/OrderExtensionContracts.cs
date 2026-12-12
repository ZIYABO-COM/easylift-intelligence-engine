namespace EasyLift.Application.Features.Intelligence.Contracts;

// P05 (EL-W05-03): C# shapes of contracts/order-extension-v1/order-extension-v1.schema.json, internal messages.
// Same JSON settings as v1 (IntelligenceJson.Options): camelCase, nulls written, unknown fields rejected.
// The quotation (AssessmentContracts.cs) and order-performance (OrderPerformanceContracts.cs) contracts are unchanged.

public static class ExtensionContractVersions
{
    public const string Schema = "1.0";
    public const string Rule = "EL-EXT-1.0";
}

// ── Internal input: EasyLift API -> private evaluator ───────────────────────

public sealed class OrderExtensionInput
{
    public string Kind { get; init; } = "order_extension_input";
    public string SchemaVersion { get; init; } = ExtensionContractVersions.Schema;
    public string RuleVersion { get; init; } = ExtensionContractVersions.Rule;
    public required string CorrelationId { get; init; }
    public required string AssessmentDate { get; init; }
    public required ExtensionScenarioDto Scenario { get; init; }
    public required List<ExtensionObligationDto> Obligations { get; init; }
    public required List<ReplacementCandidateDto> ReplacementCandidates { get; init; }
    public required List<ExtensionCommitmentDto> Commitments { get; init; }
    public required ExtensionCompletenessDto Completeness { get; init; }
    public required List<ExtensionEvidenceDto> Evidence { get; init; }
}

public sealed class ExtensionScenarioDto
{
    public required string OrderKey { get; init; }
    public required string CurrentLastDay { get; init; }
    public required string ProposedLastDay { get; init; }
    public required DateWindowDto AdditionalWindow { get; init; }
}

public sealed class ExtensionObligationDto
{
    public required string ObligationKey { get; init; }
    public required string? UnitKey { get; init; }
    public required string? Ownership { get; init; }
    public required string? UnitStatusClass { get; init; }
    public required List<DateWindowDto> SupplierCover { get; init; }
    public required List<string> EvidenceKeys { get; init; }
}

public sealed class ReplacementCandidateDto
{
    public required string UnitKey { get; init; }
    public required List<string> ForObligationKeys { get; init; }
    public required string UnitStatusClass { get; init; }
    public required List<string> EvidenceKeys { get; init; }
}

public sealed class OpenIntervalDto
{
    public required string? StartDate { get; init; }
    public required string? EndDateExclusive { get; init; }
}

public sealed class ExtensionCommitmentDto
{
    public required string CommitmentKey { get; init; }
    public required string UnitKey { get; init; }
    public required string Kind { get; init; }
    public required string HoldClass { get; init; }
    public required OpenIntervalDto Interval { get; init; }
    public required List<string> EvidenceKeys { get; init; }
}

public sealed class ExtensionCompletenessDto
{
    public required string Orders { get; init; }
    public required string Mobilizations { get; init; }
    public required string Units { get; init; }
    public required string SubRentals { get; init; }
}

public sealed class ExtensionEvidenceDto
{
    public required string EvidenceKey { get; init; }
    public required string Kind { get; init; }
    public required string ObservedAt { get; init; }
}

// ── Internal output: private evaluator -> EasyLift API ──────────────────────

public sealed class OrderExtensionEvaluation
{
    public required string Kind { get; init; }
    public required string SchemaVersion { get; init; }
    public required string RuleVersion { get; init; }
    public required string CorrelationId { get; init; }
    public required string Outcome { get; init; }
    public required List<string> OutcomeReasons { get; init; }
    public required List<ExtensionLineResultDto> Lines { get; init; }
    public required ExtensionAlternativesDto Alternatives { get; init; }
}

public sealed class ExtensionLineResultDto
{
    public required string ObligationKey { get; init; }
    public required string State { get; init; }
    public required List<string> ReasonCodes { get; init; }
    public required List<string> Conditions { get; init; }
    public required List<ExtensionOverlapDto> Conflicts { get; init; }
    public required List<ExtensionOtherHoldDto> OtherHolds { get; init; }
    public required List<string> AdjacentCommitmentKeys { get; init; }
    public required string? LastFreeDay { get; init; }
    public required string NextCheck { get; init; }
    public required List<string> EvidenceKeys { get; init; }
}

public sealed class ExtensionOverlapDto
{
    public required string CommitmentKey { get; init; }
    public required DateWindowDto Overlap { get; init; }
}

public sealed class ExtensionOtherHoldDto
{
    public required string CommitmentKey { get; init; }
    public required string HoldClass { get; init; }
    public required DateWindowDto Overlap { get; init; }
}

public sealed class ExtensionAlternativesDto
{
    public required ShortenedExtensionDto? ShortenedExtension { get; init; }
    public required string? ShortenedNotOfferedReason { get; init; }
    public required List<ReplacementDto> Replacements { get; init; }
}

public sealed class ShortenedExtensionDto
{
    public required string ProposedLastDay { get; init; }
    public required DateWindowDto AdditionalWindow { get; init; }
    public required List<string> Conditions { get; init; }
    public required List<string> EvidenceKeys { get; init; }
}

public sealed class ReplacementDto
{
    public required string ObligationKey { get; init; }
    public required DateWindowDto SwapWindow { get; init; }
    public required List<ReplacementCandidateResultDto> Candidates { get; init; }
    public required bool NoneFound { get; init; }
}

public sealed class ReplacementCandidateResultDto
{
    public required string UnitKey { get; init; }
    public required List<string> Conditions { get; init; }
    public required List<string> EvidenceKeys { get; init; }
}
