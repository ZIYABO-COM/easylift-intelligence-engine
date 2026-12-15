using System.Text.Json.Serialization;

namespace EasyLift.Application.Features.Intelligence.Contracts;

// P06 (EL-W06-03): C# shapes of contracts/portfolio-queue-v1/portfolio-queue-v1.schema.json.
// Property names become camelCase JSON names (IntelligenceJson.Options); snake_case JSON names are set explicitly.
// The quotation (assessment v1), order-performance v1 and order-extension v1 shapes are unchanged.

public static class QueueContractVersions
{
    public const string Schema = "1.0";
    public const string Rule = "EL-QUEUE-1.0";
    public const int TotalBound = 40;
    public const int PageSizeMax = 20;
}

/// <summary>Fixed code lists of contract sections 3 - 5 (the reviewer-function table is the only mapping table).</summary>
public static class QueueCodes
{
    public const string Quotation = "quotation";
    public const string RentalOrder = "rental_order";
    public static readonly string[] AnchorTypes = { Quotation, RentalOrder };
    public static readonly string[] Functions = { "sales", "operations", "procurement", "finance", "commercial_review" };

    /// <summary>Contract section 4.4: the reviewer function depends only on the next check.</summary>
    public static readonly IReadOnlyDictionary<string, string> NextCheckFunction = new Dictionary<string, string>
    {
        ["confirm_requirements"] = "sales",
        ["review_alternatives"] = "sales",
        ["confirm_supplier"] = "procurement",
        ["confirm_return"] = "operations",
        ["verify_operations"] = "operations",
        ["verify_commercial_terms"] = "commercial_review",
        ["select_unit_on_order"] = "operations",
        ["link_deployment_to_order"] = "operations",
        ["approve_timesheet"] = "operations",
        ["confirm_draft_invoice"] = "finance",
        ["review_overlapping_invoices"] = "finance",
        ["verify_alternate_coverage"] = "finance",
        ["check_billing_record"] = "finance",
    };

    /// <summary>Contract section 4.2: quotation reasons that are findings, with their next check.</summary>
    public static readonly IReadOnlyDictionary<string, string> QuoteReasonNextCheck = new Dictionary<string, string>
    {
        ["dates_unverified"] = "confirm_requirements",
        ["requirement_unresolved"] = "confirm_requirements",
        ["return_unconfirmed"] = "confirm_return",
        ["supplier_unconfirmed"] = "confirm_supplier",
        ["equipment_fit_unconfirmed"] = "verify_operations",
        ["maintenance_unconfirmed"] = "verify_operations",
        ["driver_readiness_unconfirmed"] = "verify_operations",
        ["site_clearance_unconfirmed"] = "verify_operations",
        ["equipment_conflict"] = "review_alternatives",
        ["incomplete_coverage"] = "review_alternatives",
    };

    public static readonly HashSet<string> QuoteSummaryCodes = new() { "no_feasible_plan", "plan_conditions_unconfirmed" };
    public static readonly HashSet<string> QuoteDegraded = new() { "data_stale", "source_unavailable" };
    public static readonly HashSet<string> OrderFindingStates = new()
        { "not_assessable", "reconciliation_required", "covered_alternate", "pending_draft", "verified_gap" };
    public static readonly HashSet<string> OrderNotActionableChecks = new() { "none", "await_period_end" };

    public static int AnchorOrder(string type) => type == Quotation ? 0 : 1;
    public static int FunctionOrder(string function) => Array.IndexOf(Functions, function);
}

// ── Public request: browser -> EasyLift API ─────────────────────────────────

public sealed class PortfolioQueueRequest
{
    public required string Kind { get; init; }
    public required string SchemaVersion { get; init; }
    public QueueFiltersDto? Filters { get; init; }
    public int? PageSize { get; init; }
    public string? PageToken { get; init; }
}

public sealed class QueueFiltersDto
{
    public required List<string> AnchorTypes { get; init; }
    public required List<string> ReviewerFunctions { get; init; }
}

// ── Internal input: EasyLift API -> private evaluator (opaque keys and codes only) ──

public sealed class PortfolioQueueInput
{
    public string Kind { get; init; } = "portfolio_queue_input";
    public string SchemaVersion { get; init; } = QueueContractVersions.Schema;
    public string RuleVersion { get; init; } = QueueContractVersions.Rule;
    public required string CorrelationId { get; init; }
    public required string AssessmentDate { get; init; }
    public required QueueFiltersDto Filters { get; init; }
    public required QueueSourcesDto Sources { get; init; }
    public required List<QueueCandidateDto> Candidates { get; init; }
}

public sealed class QueueSourcesDto
{
    public required QueueSourceDto Quotation { get; init; }
    [JsonPropertyName("rental_order")] public required QueueSourceDto RentalOrder { get; init; }
}

public sealed class QueueSourceDto
{
    public required string Scope { get; init; }          // in_scope | not_in_scope
    public required int CandidatesFound { get; init; }
    public required int CandidatesSent { get; init; }
    public required int Bound { get; init; }
}

public sealed class QueueCandidateDto
{
    public required string AnchorKey { get; init; }
    public required string AnchorType { get; init; }
    public required int TieBreakRank { get; init; }
    public required string Assessment { get; init; }     // assessed | not_assessed
    public required string? NotAssessedReason { get; init; }
    public required string? FallbackDecisionDate { get; init; }
    public required QueueQuotationSignalsDto? Quotation { get; init; }
    public required QueueOrderSignalsDto? Order { get; init; }
}

public sealed class QueueQuotationSignalsDto
{
    public required string AssessmentState { get; init; }
    public required string? ServiceWindowStart { get; init; }
    public required List<QueuePlanSignalDto> Plans { get; init; }
    public required QueueNextActionDto? NextAction { get; init; }
    public required List<string> LimitationCodes { get; init; }
}

public sealed class QueuePlanSignalDto
{
    public required string PlanRef { get; init; }
    public required string State { get; init; }
    public required List<string> ReasonCodes { get; init; }
}

public sealed class QueueNextActionDto
{
    public required string Code { get; init; }
    public required string? PlanRef { get; init; }
}

public sealed class QueueOrderSignalsDto
{
    public required List<QueueSegmentSignalDto> Segments { get; init; }
}

public sealed class QueueSegmentSignalDto
{
    public required string StartDate { get; init; }
    public required string EndDateExclusive { get; init; }
    public required string State { get; init; }
    public required string NextCheck { get; init; }
}

// ── Internal answer: private evaluator -> EasyLift API ──────────────────────

public sealed class PortfolioQueueEvaluation
{
    public required string Kind { get; init; }
    public required string SchemaVersion { get; init; }
    public required string RuleVersion { get; init; }
    public required string CorrelationId { get; init; }
    public required List<QueueEvaluatedGroupDto> Groups { get; init; }
    public required QueueCountsDto Counts { get; init; }
    public required QueueCompletenessDto Completeness { get; init; }
    public required List<string> Limitations { get; init; }
}

public sealed class QueueEvaluatedGroupDto
{
    public required string AnchorKey { get; init; }
    public required string? DecisionDate { get; init; }
    public required string DecisionDateBasis { get; init; }
    public required List<QueueFindingDto> Findings { get; init; }
}

public sealed class QueueFindingDto
{
    public required string Source { get; init; }
    public required string Code { get; init; }
    public required string NextCheck { get; init; }
    public required string ReviewerFunction { get; init; }
}

public sealed class QueueCountsDto
{
    public required string Basis { get; init; }
    public required int Groups { get; init; }
    public required int Findings { get; init; }
    public required QueueFunctionCountsDto ByReviewerFunction { get; init; }
}

public sealed class QueueFunctionCountsDto
{
    public required int Sales { get; init; }
    public required int Operations { get; init; }
    public required int Procurement { get; init; }
    public required int Finance { get; init; }
    [JsonPropertyName("commercial_review")] public required int CommercialReview { get; init; }

    public int Get(string function) => function switch
    {
        "sales" => Sales,
        "operations" => Operations,
        "procurement" => Procurement,
        "finance" => Finance,
        _ => CommercialReview
    };
}

public sealed class QueueCompletenessDto
{
    public required string State { get; init; }
    public required int CandidatesAssessed { get; init; }
    public required int NotAssessed { get; init; }
    public required bool BoundReached { get; init; }
    public required List<string> SourcesNotInScope { get; init; }
}

// ── Public result: EasyLift API -> browser (one page) ───────────────────────

public sealed class PortfolioQueueResultDto
{
    public string Kind { get; init; } = "portfolio_queue_result";
    public string SchemaVersion { get; init; } = QueueContractVersions.Schema;
    public string RuleVersion { get; init; } = QueueContractVersions.Rule;
    public required string CorrelationId { get; init; }
    public required string AssessedAt { get; init; }
    public required string AssessmentDate { get; init; }
    public string Timezone { get; init; } = "Asia/Dubai";
    public required QueueFiltersDto Filters { get; init; }
    public required List<QueueResultGroupDto> Groups { get; init; }
    public required QueueCountsDto Counts { get; init; }
    public required QueueCompletenessDto Completeness { get; init; }
    public required QueuePageDto Page { get; init; }
    public required List<string> Limitations { get; init; }
}

public sealed class QueueResultGroupDto
{
    public required int Position { get; init; }
    public required QueueAnchorDto Anchor { get; init; }
    public required string? DecisionDate { get; init; }
    public required string DecisionDateBasis { get; init; }
    public required List<QueueFindingDto> Findings { get; init; }
}

public sealed class QueueAnchorDto
{
    public required string Type { get; init; }
    public required string Number { get; init; }
    public required int? Revision { get; init; }
    public required string Status { get; init; }
    public required string Link { get; init; }
}

public sealed class QueuePageDto
{
    public required int PageSize { get; init; }
    public required int Returned { get; init; }
    public required string? NextPageToken { get; init; }
}
