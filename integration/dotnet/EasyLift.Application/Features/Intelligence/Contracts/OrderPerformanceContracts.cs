namespace EasyLift.Application.Features.Intelligence.Contracts;

// P04 (EL-W04-03): C# shapes of contracts/order-performance-v1/order-performance-v1.schema.json, internal messages.
// Same JSON settings as v1 (IntelligenceJson.Options): camelCase, nulls written, unknown fields rejected.
// The quotation contract (AssessmentContracts.cs) is unchanged.

public static class OrderContractVersions
{
    public const string Schema = "1.0";
    public const string Rule = "EL-ORDER-1.0";
}

// ── Internal input: EasyLift API -> private evaluator ───────────────────────

public sealed class OrderPerformanceInput
{
    public string Kind { get; init; } = "order_performance_input";
    public string SchemaVersion { get; init; } = OrderContractVersions.Schema;
    public string RuleVersion { get; init; } = OrderContractVersions.Rule;
    public string? QuantificationPolicyVersion { get; init; }
    public required string CorrelationId { get; init; }
    public required string AssessmentDate { get; init; }
    public required DateWindowDto Window { get; init; }
    public required OrderFactsDto Order { get; init; }
    public required List<ObligationDto> Obligations { get; init; }
    public required List<DeploymentDto> Deployments { get; init; }
    public required List<WorkDto> Work { get; init; }
    public required List<OrderInvoiceDto> Invoices { get; init; }
    public required List<CollectionDto> Collections { get; init; }
    public required List<OrderCostDto> Costs { get; init; }
    public required List<MissingCostComponentDto> MissingCostComponents { get; init; }
    public required CompletenessDto Completeness { get; init; }
    public required List<OrderEvidenceDto> Evidence { get; init; }
}

public sealed class OrderFactsDto
{
    public required string OrderKey { get; init; }
    public required string StatusClass { get; init; }
    public required string RateBasis { get; init; }
    public required string CustomerKey { get; init; }
}

public sealed class ObligationDto
{
    public required string ObligationKey { get; init; }
    public required string? UnitKey { get; init; }
    public required string Quantity { get; init; }
    public required MoneyDto? UnitRate { get; init; }
    public required List<DateWindowDto> Segments { get; init; }
    public required List<string> EvidenceKeys { get; init; }
}

public sealed class DeploymentDto
{
    public required string DeploymentKey { get; init; }
    public required string UnitKey { get; init; }
    public required bool OrderLinked { get; init; }
    public required string StartDate { get; init; }
    public required string? EndDateExclusive { get; init; }
    public required List<string> EvidenceKeys { get; init; }
}

public sealed class WorkDto
{
    public required string WorkKey { get; init; }
    public required string DeploymentKey { get; init; }
    public required int PeriodMonth { get; init; }
    public required int PeriodYear { get; init; }
    public required string Status { get; init; }
    public required List<string> EvidenceKeys { get; init; }
}

public sealed class OrderInvoiceDto
{
    public required string InvoiceKey { get; init; }
    public required string PathType { get; init; }
    public required string SourceMatch { get; init; }
    public required bool CustomerMatch { get; init; }
    public required string Status { get; init; }
    public required DateWindowDto? Period { get; init; }
    public required List<string> ObligationCopies { get; init; }
    public required MoneyDto? Total { get; init; }
    public required List<string> EvidenceKeys { get; init; }
}

public sealed class CollectionDto
{
    public required string InvoiceKey { get; init; }
    public required MoneyDto Paid { get; init; }
    public required MoneyDto CreditsApplied { get; init; }
}

public sealed class OrderCostDto
{
    public required string CostKey { get; init; }
    public required string Kind { get; init; }
    public required string Status { get; init; }
    public required MoneyDto? Amount { get; init; }
    public required List<string> EvidenceKeys { get; init; }
}

public sealed class MissingCostComponentDto
{
    public required string Component { get; init; }
    public required List<string> EvidenceKeys { get; init; }
}

public sealed class CompletenessDto
{
    public required string Orders { get; init; }
    public required string Deployments { get; init; }
    public required string Work { get; init; }
    public required string Invoices { get; init; }
    public required string Costs { get; init; }
}

public sealed class OrderEvidenceDto
{
    public required string EvidenceKey { get; init; }
    public required string Kind { get; init; }
    public required string ObservedAt { get; init; }
}

// ── Internal output: private evaluator -> EasyLift API ──────────────────────

public sealed class OrderPerformanceEvaluation
{
    public required string Kind { get; init; }
    public required string SchemaVersion { get; init; }
    public required string RuleVersion { get; init; }
    public required string CorrelationId { get; init; }
    public required List<SegmentResultDto> Segments { get; init; }
    public required QuantificationDto Quantification { get; init; }
    public required List<string> Limitations { get; init; }
}

public sealed class SegmentResultDto
{
    public required string ObligationKey { get; init; }
    public required DateWindowDto Period { get; init; }
    public required string State { get; init; }
    public required List<string> ReasonCodes { get; init; }
    public required List<string> EvidenceKeys { get; init; }
    public required string NextCheck { get; init; }
}

public sealed class QuantificationDto
{
    public required bool Withheld { get; init; }
    public required string? Reason { get; init; }
    public required List<GapAmountDto> Gaps { get; init; }
}

public sealed class GapAmountDto
{
    public required string ObligationKey { get; init; }
    public required DateWindowDto Period { get; init; }
    public required MoneyDto Amount { get; init; }
}
