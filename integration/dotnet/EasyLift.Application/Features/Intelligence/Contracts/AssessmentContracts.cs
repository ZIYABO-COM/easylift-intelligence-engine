using System.Text.Json;
using System.Text.Json.Serialization;

namespace EasyLift.Application.Features.Intelligence.Contracts;

// C# shapes of the v1 contract (contracts/v1/assessment-v1.schema.json).
// Property names become camelCase JSON names (IntelligenceJson.Options).
// "required" = the JSON field must be present when we read a message (missing field -> rejected).

public static class ContractVersions
{
    public const string Schema = "1.0";
    public const string Rule = "EL-QUOTE-1.0";
}

/// <summary>The only JSON settings used for intelligence messages (independent of EasyLift's MVC settings).</summary>
public static class IntelligenceJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,          // null fields are written as null
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, // unknown fields are rejected
        NumberHandling = JsonNumberHandling.Strict,
        MaxDepth = 32
    };

    /// <summary>UTC instant in the contract format, for example 2027-01-10T00:00:00Z.</summary>
    public static string Utc(DateTime value)
        => DateTime.SpecifyKind(value, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");

    public static string Date(DateOnly value) => value.ToString("yyyy-MM-dd");
}

// ── Shared pieces ───────────────────────────────────────────────────────────

public sealed class IntervalDto
{
    public required string StartUtc { get; init; }
    public required string EndUtcExclusive { get; init; }
}

public sealed class DateWindowDto
{
    public required string StartDate { get; init; }
    public required string EndDateExclusive { get; init; }
}

public sealed class ReasonDto
{
    public required string Code { get; init; }
    public required List<string> EvidenceIds { get; init; }
}

public sealed class CoverageDto
{
    public required string RequirementKey { get; init; }
    public required IntervalDto Interval { get; init; }
    public required int RequiredUnits { get; init; }
    public required int VerifiedUnits { get; init; }
    public required int ConditionalUnits { get; init; }
    public required List<string> EvidenceIds { get; init; }
}

// ── Public request: browser -> EasyLift API ─────────────────────────────────

public sealed class QuotationAssessmentRequest
{
    public required string Kind { get; init; }
    public required string SchemaVersion { get; init; }
    public required int ExpectedRevision { get; init; }
    public DateWindowDto? Scenario { get; init; }
}

// ── Internal input: EasyLift API -> private evaluator ───────────────────────

public sealed class EvaluationInput
{
    public string Kind { get; init; } = "evaluation_input";
    public string SchemaVersion { get; init; } = ContractVersions.Schema;
    public required Guid CorrelationId { get; init; }
    public required string AssessmentKey { get; init; }
    public required string AssessedAt { get; init; }
    public required EvaluationPolicyDto Policy { get; init; }
    public required EvaluationWindowDto? ServiceWindow { get; init; }
    public required List<RequirementInputDto> Requirements { get; init; }
    public required List<CandidatePlanDto> CandidatePlans { get; init; }
    public required List<ProjectionDto> Projections { get; init; }
    public required List<InternalEvidenceDto> Evidence { get; init; }
}

public sealed class EvaluationPolicyDto
{
    public required string RuleVersion { get; init; }
    public required string? EconomicPolicyVersion { get; init; }
}

public sealed class EvaluationWindowDto
{
    public required IntervalDto Interval { get; init; }
    public required string Basis { get; init; }
}

public sealed class RequirementInputDto
{
    public required string RequirementKey { get; init; }
    public required int? RequiredUnits { get; init; }
    public required List<string> EvidenceIds { get; init; }
}

public sealed class CandidatePlanDto
{
    public required string PlanKey { get; init; }
    public required string PlanType { get; init; }
    public required List<CoverageClaimDto> CoverageClaims { get; init; }
    public required List<JsonElement> CostComponents { get; init; }
}

public sealed class CoverageClaimDto
{
    public required string RequirementKey { get; init; }
    public required string SupplyKey { get; init; }
    public required string SupplyType { get; init; }
    public required int CapacityUnits { get; init; }
    public required IntervalDto? CandidateWindow { get; init; }
    public required List<BlockedWindowDto> BlockedWindows { get; init; }
    public required List<GateDto> Gates { get; init; }
    public required List<string> EvidenceIds { get; init; }
}

public sealed class BlockedWindowDto
{
    public required IntervalDto Interval { get; init; }
    public required List<string> EvidenceIds { get; init; }
}

public sealed class GateDto
{
    public required string Code { get; init; }
    public required string State { get; init; }
    public required List<string> EvidenceIds { get; init; }
}

public sealed class ProjectionDto
{
    public required string Code { get; init; }
    public required string State { get; init; }
    public required string? ObservedAt { get; init; }
    public required List<string> EvidenceIds { get; init; }
}

public sealed class InternalEvidenceDto
{
    public required string EvidenceId { get; init; }
    public required string Kind { get; init; }
    public required string? ObservedAt { get; init; }
}

// ── Internal result: private evaluator -> EasyLift API ──────────────────────

public sealed class EvaluationResult
{
    public required string Kind { get; init; }
    public required string SchemaVersion { get; init; }
    public required Guid CorrelationId { get; init; }
    public required string AssessmentKey { get; init; }
    public required string RuleVersion { get; init; }
    public required string AssessmentState { get; init; }
    public required List<InternalPlanDto> Plans { get; init; }
    public required InternalEconomicsDto Economics { get; init; }
    public required List<ReasonDto> Limitations { get; init; }
    public required ActionDto? NextAction { get; init; }
}

public sealed class InternalPlanDto
{
    public required string PlanKey { get; init; }
    public required string PlanType { get; init; }
    public required string State { get; init; }
    public required List<CoverageDto> Coverage { get; init; }
    public required List<ReasonDto> Reasons { get; init; }
}

public sealed class InternalEconomicsDto
{
    public required string State { get; init; }
    public required List<JsonElement> KnownCosts { get; init; }
    public required List<ReasonDto> Limitations { get; init; }
}

public sealed class ActionDto
{
    public required string Code { get; init; }
    public required string? PlanKey { get; init; }
    public required List<string> EvidenceIds { get; init; }
}

// ── Public result: EasyLift API -> browser ──────────────────────────────────

public sealed class AssessmentResultDto
{
    public string Kind { get; init; } = "assessment_result";
    public string SchemaVersion { get; init; } = ContractVersions.Schema;
    public required Guid CorrelationId { get; init; }
    public required string AssessedAt { get; init; }
    public required string RuleVersion { get; init; }
    public required Guid QuotationId { get; init; }
    public required int QuotationRevision { get; init; }
    public required string AssessmentState { get; init; }
    public required PublicWindowDto? ServiceWindow { get; init; }
    public required List<PublicRequirementDto> Requirements { get; init; }
    public required List<PublicPlanDto> Plans { get; init; }
    public required PublicEconomicsDto Economics { get; init; }
    public required List<PublicReasonDto> Limitations { get; init; }
    public required PublicActionDto? NextAction { get; init; }
    public required List<PublicEvidenceDto> Evidence { get; init; }

    /// <summary>
    /// P02 (EL-W02-04): customer exposure (contract v1 optional field "customerExposure"). Only for callers allowed to see
    /// it; otherwise the field is ABSENT — never a zero.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CustomerExposureDto? CustomerExposure { get; init; }
}

/// <summary>Money in the contract format: decimal string, ISO currency, tax basis.</summary>
public sealed class MoneyDto
{
    public required string Amount { get; init; }
    public required string Currency { get; init; }
    public required string TaxBasis { get; init; }
}

/// <summary>Contract v1 "exposure".</summary>
public sealed class CustomerExposureDto
{
    public required string AsOfUtc { get; init; }
    public required MoneyDto CurrentOutstanding { get; init; }
    public required MoneyDto OverdueOutstanding { get; init; }
    public required List<string> EvidenceIds { get; init; }
}

public sealed class PublicWindowDto
{
    public required DateWindowDto Dates { get; init; }
    public required string Timezone { get; init; }
    public required string Basis { get; init; }
}

public sealed class PublicRequirementDto
{
    public required string RequirementKey { get; init; }
    public required string Label { get; init; }
    public required int? RequiredUnits { get; init; }
    public required List<string> EvidenceIds { get; init; }
}

public sealed class PublicPlanDto
{
    public required string PlanKey { get; init; }
    public required string PlanType { get; init; }
    public required string State { get; init; }
    public required List<CoverageDto> Coverage { get; init; }
    public required List<PublicReasonDto> Reasons { get; init; }
}

public sealed class PublicReasonDto
{
    public required string Code { get; init; }
    public required string Text { get; init; }
    public required List<string> EvidenceIds { get; init; }
}

public sealed class PublicEconomicsDto
{
    public required string State { get; init; }
    public required List<JsonElement> KnownCosts { get; init; }
    public required List<PublicReasonDto> Limitations { get; init; }
}

public sealed class PublicActionDto
{
    public required string Code { get; init; }
    public required string? PlanKey { get; init; }
    public required string Text { get; init; }
    public required List<string> EvidenceIds { get; init; }
}

public sealed class PublicEvidenceDto
{
    public required string EvidenceId { get; init; }
    public required string Kind { get; init; }
    public required string? ObservedAt { get; init; }
    public required string Label { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IntervalDto? EffectiveWindow { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Href { get; init; }
}

public sealed class ProblemDto
{
    public string Kind { get; init; } = "problem";
    public string SchemaVersion { get; init; } = ContractVersions.Schema;
    public required Guid CorrelationId { get; init; }
    public required string Code { get; init; }
    public required string Message { get; init; }
}
