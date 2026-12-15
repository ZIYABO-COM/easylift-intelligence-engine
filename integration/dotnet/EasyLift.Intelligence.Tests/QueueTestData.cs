using System.Text.Json;
using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Application.Features.Intelligence.Contracts;
using EasyLift.Application.Features.Intelligence.Orders;
using EasyLift.Application.Features.Intelligence.Queue;
using EasyLift.Application.Features.Intelligence.Quotations;
using EasyLift.Domain.Enums;

namespace EasyLift.Intelligence.Tests;

/// <summary>
/// P06: in-memory candidates and CANNED P01 / P02 and P04 results for the queue tests. Canned quotation results are the
/// service_level_canned_quotation technique of contract §2.3 (the ERP stores no quotation service dates, so a dated
/// quotation result exists only here). Records and expected values follow the hand-calculated oracle
/// contracts/portfolio-queue-v1/fixtures/EL-S12_oracle_cases.json (assessment date 20 Jan 2027).
/// </summary>
internal static class QueueTestData
{
    public static readonly DateTime AssessedAt = new(2027, 1, 20, 6, 0, 0, DateTimeKind.Utc);

    public static Guid QuoteId(int n) => Guid.Parse($"61000000-0000-4000-8000-{n:D12}");
    public static Guid OrderId(int n) => Guid.Parse($"62000000-0000-4000-8000-{n:D12}");

    public static readonly PreviewAccess QuoteAccess = new(true, true, true) { CanUseSupplierSupply = true, CanUseInvestorSupply = true };
    public static readonly OrderPerformanceAccess OrderAccess = new(true, true, true, true, false, false);
    public static QueueAccess Broad(string user = "user-broad") => new(user, QuoteAccess, OrderAccess);
    public static QueueAccess Narrow(string user = "user-narrow") => new(user, QuoteAccess, null);
    public static QueueAccess QueueOnly(string user = "user-queue-only") => new(user, null, null);

    public static QueueQuotationCandidate Quote(int n, DateTime? validUntil, int revision = 1, QuotationStatus status = QuotationStatus.Sent, string? number = null)
        => new(QuoteId(n), number ?? $"TP6-QT-{n:D2}", revision, status, validUntil);

    public static QueueOrderCandidate Order(int n, string? number = null, DateTime? start = null)
        => new(OrderId(n), number ?? $"TP6-RO-{n:D2}", RentalOrderStatus.Active, start ?? new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc));

    public static DateTime Utc(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);

    // ── canned P01 / P02 quotation results ──

    public sealed record Plan(string Key, string Type, string State, params string[] Reasons);

    public static PreviewOutcome QuoteResult(Guid id, int revision, string? windowStart, string assessmentState, Plan[] plans,
        string? nextCode, string? nextPlanKey, params string[] limitations)
    {
        PublicReasonDto R(string code) => new() { Code = code, Text = "text " + code, EvidenceIds = new List<string>() };
        return new PreviewOutcome(200, new AssessmentResultDto
        {
            CorrelationId = Guid.NewGuid(),
            AssessedAt = IntelligenceJson.Utc(AssessedAt),
            RuleVersion = ContractVersions.Rule,
            QuotationId = id,
            QuotationRevision = revision,
            AssessmentState = assessmentState,
            ServiceWindow = windowStart is null ? null : new PublicWindowDto
            {
                Dates = new DateWindowDto { StartDate = windowStart, EndDateExclusive = "2027-03-01" },
                Timezone = "Asia/Dubai",
                Basis = "verified_requirement"
            },
            Requirements = new List<PublicRequirementDto>(),
            Plans = plans.Select(p => new PublicPlanDto
            {
                PlanKey = p.Key, PlanType = p.Type, State = p.State, Coverage = new List<CoverageDto>(),
                Reasons = p.Reasons.Select(R).ToList()
            }).ToList(),
            Economics = new PublicEconomicsDto { State = "unavailable", KnownCosts = new List<JsonElement>(), Limitations = new List<PublicReasonDto>() },
            Limitations = limitations.Select(R).ToList(),
            NextAction = nextCode is null ? null : new PublicActionDto
            {
                Code = nextCode, PlanKey = nextPlanKey, Text = "next", EvidenceIds = new List<string>()
            },
            Evidence = new List<PublicEvidenceDto>()
        });
    }

    /// <summary>EL-S12 Q1 (canned, dated 25 Jan): owned plan infeasible, mixed plan conditional on return + supplier.</summary>
    public static PreviewOutcome Q1Result(Guid id, int revision = 1) => QuoteResult(id, revision, "2027-01-25", "assessed",
        new[]
        {
            new Plan("plan-owned", "owned", "infeasible", "equipment_conflict"),
            new Plan("plan-mixed", "mixed", "conditional", "return_unconfirmed", "supplier_unconfirmed")
        }, "confirm_return", "plan-mixed");

    /// <summary>The real ERP path (contract §2.3): no service dates -> every plan insufficient_evidence / dates_unverified.</summary>
    public static PreviewOutcome UndatedResult(Guid id, int revision = 1) => QuoteResult(id, revision, null, "insufficient_evidence",
        new[]
        {
            new Plan("plan-owned", "owned", "insufficient_evidence", "dates_unverified"),
            new Plan("plan-mixed", "mixed", "insufficient_evidence", "dates_unverified")
        }, "confirm_requirements", "plan-owned", "dates_unverified");

    public static PreviewOutcome FeasibleResult(Guid id, int revision = 1) => QuoteResult(id, revision, "2027-01-25", "assessed",
        new[] { new Plan("plan-owned", "owned", "feasible") }, "review_supported_plan", "plan-owned");

    // ── canned P04 order results ──

    public sealed record Seg(string Start, string End, string State, string NextCheck);

    public static PreviewOutcome OrderResult(Guid id, string number, params Seg[] segments)
        => new(200, new OrderPerformanceResultDto
        {
            CorrelationId = Guid.NewGuid().ToString(),
            Order = new OrderAnchorDto
            {
                OrderId = id.ToString(), OrderNumber = number, Stamp = "2027-01-01T00:00:00Z", AssessedAt = IntelligenceJson.Utc(AssessedAt),
                Window = new DateWindowDto { StartDate = "2027-01-01", EndDateExclusive = "2027-01-21" },
                WindowSource = "order_period", RateBasis = "weekly"
            },
            Obligations = new List<PublicObligationDto>
            {
                new()
                {
                    ObligationId = "O1", Label = "line 1", UnitId = null, UnitRate = null,
                    Segments = segments.Select(s => new PublicSegmentDto
                    {
                        Period = new DateWindowDto { StartDate = s.Start, EndDateExclusive = s.End },
                        State = s.State, Reasons = new List<string>(), NextCheck = s.NextCheck, EvidenceIds = new List<string>()
                    }).ToList()
                }
            },
            BillingSummary = new BillingSummaryDto
            {
                Counts = new StateCountsDto
                {
                    NotAssessable = 0, PeriodOpen = 0, ReconciliationRequired = 0, CoveredConfirmed = 0, CoveredAlternate = 0,
                    PendingDraft = 0, VerifiedGap = 0
                },
                UnlinkedInvoiceIds = new List<string>(),
                OverlappingInvoiceIds = new List<string>()
            },
            Collections = null,
            Costs = null,
            Limitations = new List<string>(),
            Evidence = new List<PublicOrderEvidenceDto>()
        });

    /// <summary>EL-S12 O1: ended weeks covered by confirmed invoices, current week open -> not actionable.</summary>
    public static PreviewOutcome O1Result(Guid id) => OrderResult(id, "TP6-RO-01",
        new Seg("2027-01-01", "2027-01-08", "covered_confirmed", "none"),
        new Seg("2027-01-08", "2027-01-15", "covered_confirmed", "none"),
        new Seg("2027-01-15", "2027-01-22", "period_open", "await_period_end"));

    /// <summary>EL-S12 O2: week 4 - 10 Jan verified unbilled -> verified_gap / check_billing_record (Finance).</summary>
    public static PreviewOutcome O2Result(Guid id) => OrderResult(id, "TP6-RO-02",
        new Seg("2027-01-04", "2027-01-11", "verified_gap", "check_billing_record"),
        new Seg("2027-01-11", "2027-01-18", "covered_confirmed", "none"),
        new Seg("2027-01-18", "2027-01-25", "period_open", "await_period_end"));

    public static PreviewOutcome Unavailable503()
        => new(503, new ProblemDto { CorrelationId = Guid.Empty, Code = "temporarily_unavailable", Message = "x" });

    public static string Request(string[]? types = null, string[]? functions = null, int? pageSize = null, string? token = null)
        => JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["kind"] = "portfolio_queue_request",
            ["schemaVersion"] = "1.0",
            ["filters"] = new Dictionary<string, object?> { ["anchorTypes"] = types ?? Array.Empty<string>(), ["reviewerFunctions"] = functions ?? Array.Empty<string>() },
            ["pageSize"] = pageSize,
            ["pageToken"] = token
        });
}
