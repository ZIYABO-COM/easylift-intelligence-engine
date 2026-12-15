using EasyLift.Application.Features.Intelligence.Contracts;

namespace EasyLift.Application.Features.Intelligence.Queue;

/// <summary>One selected candidate (server side only: id, number, revision and status never reach the evaluator).</summary>
/// <param name="AnchorType">quotation | rental_order</param>
/// <param name="Revision">Quotation revision number; null for a rental order.</param>
/// <param name="Status">ERP status name (for the public anchor only).</param>
/// <param name="FallbackDecisionDate">Quotation Valid Until as a UAE business date (ordering fallback, contract §2.3).</param>
public sealed record QueueCandidate(
    string AnchorType, Guid Id, string Number, int? Revision, string Status, DateOnly? FallbackDecisionDate);

/// <summary>A candidate with its signals, or the reason it was not assessed.</summary>
public sealed record QueueAssessment(
    QueueCandidate Candidate, string? NotAssessedReason, QueueQuotationSignalsDto? Quotation, QueueOrderSignalsDto? Order);

/// <summary>One source after scope and filters: in scope for the caller? active (in scope and not filtered out)?</summary>
public sealed record QueueSourceRead(bool InScope, bool Active, int Found);

public sealed record QueueInputBuild(PortfolioQueueInput Input, IReadOnlyDictionary<string, QueueCandidate> ByKey);

/// <summary>
/// P06 (EL-W06-03): builds portfolio_queue_input (contract §2.2, §3): opaque anchor keys A1…, tie-break rank by
/// (document number, id) within each type, source counts and bounds. Only keys and codes go to the evaluator.
/// </summary>
public static class QueueInputBuilder
{
    public static int BoundFor(int activeSources) => QueueContractVersions.TotalBound / Math.Max(1, activeSources);

    public static QueueInputBuild Build(
        Guid correlationId, DateOnly assessmentDate, QueueFiltersDto filters,
        QueueSourceRead quotations, QueueSourceRead orders, IReadOnlyList<QueueAssessment> assessed)
    {
        var bound = BoundFor((quotations.Active ? 1 : 0) + (orders.Active ? 1 : 0));
        var candidates = new List<QueueCandidateDto>();
        var byKey = new Dictionary<string, QueueCandidate>(StringComparer.Ordinal);

        foreach (var type in QueueCodes.AnchorTypes)
        {
            var mine = assessed
                .Where(a => a.Candidate.AnchorType == type)
                .OrderBy(a => a.Candidate.Number, StringComparer.Ordinal)
                .ThenBy(a => a.Candidate.Id)
                .ToList();
            for (var i = 0; i < mine.Count; i++)
            {
                var a = mine[i];
                var key = "A" + (candidates.Count + 1);
                byKey[key] = a.Candidate;
                var isAssessed = a.NotAssessedReason is null;
                candidates.Add(new QueueCandidateDto
                {
                    AnchorKey = key,
                    AnchorType = type,
                    TieBreakRank = i + 1,
                    Assessment = isAssessed ? "assessed" : "not_assessed",
                    NotAssessedReason = a.NotAssessedReason,
                    FallbackDecisionDate = a.Candidate.FallbackDecisionDate is DateOnly d ? IntelligenceJson.Date(d) : null,
                    Quotation = isAssessed && type == QueueCodes.Quotation ? a.Quotation : null,
                    Order = isAssessed && type == QueueCodes.RentalOrder ? a.Order : null
                });
            }
        }

        QueueSourceDto Source(QueueSourceRead s, string type) => new()
        {
            Scope = s.InScope ? "in_scope" : "not_in_scope",
            CandidatesFound = s.Active ? s.Found : 0,
            CandidatesSent = candidates.Count(c => c.AnchorType == type),
            Bound = bound
        };

        var input = new PortfolioQueueInput
        {
            CorrelationId = correlationId.ToString(),
            AssessmentDate = IntelligenceJson.Date(assessmentDate),
            Filters = filters,
            Sources = new QueueSourcesDto
            {
                Quotation = Source(quotations, QueueCodes.Quotation),
                RentalOrder = Source(orders, QueueCodes.RentalOrder)
            },
            Candidates = candidates
        };
        return new QueueInputBuild(input, byKey);
    }
}
