using EasyLift.Application.Features.Intelligence.Contracts;

namespace EasyLift.Application.Features.Intelligence.Quotations;

/// <summary>
/// Builds the public answer from the evaluator result. All user-facing text is written here, in .NET,
/// from fixed templates. Nothing the evaluator sends becomes text or a link.
/// </summary>
public static class AssessmentResultMapper
{
    private static readonly Dictionary<string, string> ReasonText = new(StringComparer.Ordinal)
    {
        ["equipment_conflict"] = "A unit is committed elsewhere during part of this period.",
        ["requirement_unresolved"] = "The equipment requirement is not clear enough to assess (unit, quantity or type missing).",
        ["dates_unverified"] = "No service dates are set. Enter scenario dates to preview coverage.",
        ["incomplete_coverage"] = "Not enough eligible units cover the whole period.",
        ["return_unconfirmed"] = "A unit's return or release before this period is not confirmed yet.",
        ["supplier_unconfirmed"] = "A supplier commitment is not confirmed.",
        ["equipment_fit_unconfirmed"] = "Operations must confirm that a same-category unit or supplier vehicle fits this requirement.",
        ["maintenance_unconfirmed"] = "A unit's maintenance or service status must be confirmed.",
        ["driver_readiness_unconfirmed"] = "Driver readiness is not confirmed.",
        ["site_clearance_unconfirmed"] = "Site clearance is not confirmed.",
        ["commercial_basis_unconfirmed"] = "The commercial basis is not confirmed.",
        ["material_cost_missing"] = "Comparable costs are incomplete.",
        ["data_stale"] = "Some source data is out of date.",
        ["source_unavailable"] = "Some source data is unavailable.",
        ["unsupported_supply_class"] = "Some units of the requested category have a supply type (Sponsor, C/O Sponsor or Muroor) that is not assessed yet. They are not counted."
    };

    private static readonly Dictionary<string, string> ActionText = new(StringComparer.Ordinal)
    {
        ["review_supported_plan"] = "Review the supported plan in the normal quotation workflow.",
        ["confirm_requirements"] = "Confirm the equipment, quantity and service dates on the quotation.",
        ["confirm_supplier"] = "Ask Procurement to confirm the supplier commitment.",
        ["confirm_return"] = "Ask Operations to confirm the unit's return or release date.",
        ["verify_operations"] = "Ask Operations to confirm unit fit and readiness.",
        ["verify_commercial_terms"] = "Ask Finance to confirm the commercial terms.",
        ["review_alternatives"] = "No plan covers this period. Review other dates or units."
    };

    public static string TextFor(string reasonCode)
        => ReasonText.TryGetValue(reasonCode, out var t) ? t : "See the evidence for details.";

    public static AssessmentResultDto Map(
        BuiltAssessment built, EvaluationResult result, Guid quotationId, int quotationRevision)
    {
        return new AssessmentResultDto
        {
            CorrelationId = built.Input.CorrelationId,
            AssessedAt = built.Input.AssessedAt,
            RuleVersion = built.Input.Policy.RuleVersion,
            QuotationId = quotationId,
            QuotationRevision = quotationRevision,
            AssessmentState = result.AssessmentState,
            ServiceWindow = built.Window,
            Requirements = built.Requirements,
            Plans = result.Plans.Select(p => new PublicPlanDto
            {
                PlanKey = p.PlanKey,
                PlanType = p.PlanType,
                State = p.State,
                Coverage = p.Coverage,
                Reasons = p.Reasons.Select(Reason).ToList()
            }).ToList(),
            Economics = new PublicEconomicsDto
            {
                State = result.Economics.State,
                KnownCosts = result.Economics.KnownCosts,
                Limitations = result.Economics.Limitations.Select(Reason).ToList()
            },
            // Evaluator limitations first, then the ones .NET knows itself (P02: unsupported supply class).
            Limitations = result.Limitations.Select(Reason)
                .Concat(built.NetLimitations.Where(n => result.Limitations.All(l => l.Code != n.Code)).Select(Reason))
                .ToList(),
            NextAction = result.NextAction is null ? null : new PublicActionDto
            {
                Code = result.NextAction.Code,
                PlanKey = result.NextAction.PlanKey,
                Text = ActionText.TryGetValue(result.NextAction.Code, out var t) ? t : "Review the evidence.",
                EvidenceIds = result.NextAction.EvidenceIds
            },
            Evidence = built.Evidence.ToList(),
            CustomerExposure = built.Exposure
        };
    }

    private static PublicReasonDto Reason(ReasonDto r)
        => new() { Code = r.Code, Text = TextFor(r.Code), EvidenceIds = r.EvidenceIds };
}
