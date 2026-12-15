using EasyLift.Domain.Enums;

namespace EasyLift.Application.Features.Intelligence.Common;

/// <summary>One open quotation revision that may be a queue candidate (P06 contract §3.2). Keys and status only.</summary>
public sealed record QueueQuotationCandidate(Guid Id, string Number, int Revision, QuotationStatus Status, DateTime? ValidUntilUtc);

/// <summary>One billable rental order that may be a queue candidate (P06 contract §3.2). Keys and status only.</summary>
public sealed record QueueOrderCandidate(Guid Id, string Number, RentalOrderStatus Status, DateTime? RentalStartUtc);

/// <summary>How many candidates exist in the caller's scope, and the first <c>bound</c> of them in the contract order.</summary>
public sealed record QueueCandidateRead<T>(int Found, IReadOnlyList<T> Selected);

/// <summary>
/// P06 (EL-W06-03): the two bounded candidate reads of the portfolio queue. Implemented in Infrastructure on the same
/// read-only IntelligenceReadDbContext (reader login easylift_intel_reader), so both reads share one snapshot
/// (IIntelligenceReadStore.InSnapshotAsync). Record scope = the ERP rule at 273a07b: every non-deleted record (no owner
/// filter exists); the CALLER's source permissions are checked by the service before these reads run. No Save.
/// </summary>
public interface IIntelligenceQueueReadStore
{
    /// <summary>
    /// Quotations: not deleted, type Rental, status Draft / Sent / PendingSalesReview / SalesApproved / Approved (Revised =
    /// superseded, excluded), the latest revision of its chain, Valid Until empty or not before <paramref name="validFromUtc"/>
    /// (start of the assessment day). Order: Valid Until (empty last), quotation number, id.
    /// </summary>
    Task<QueueCandidateRead<QueueQuotationCandidate>> GetQueueQuotationCandidatesAsync(DateTime validFromUtc, int bound, CancellationToken ct);

    /// <summary>Rental orders: not deleted, P04 billable class (Active, ReturnDue, Returned, FinalBilling). Order: rental
    /// start (empty last), order number, id.</summary>
    Task<QueueCandidateRead<QueueOrderCandidate>> GetQueueOrderCandidatesAsync(int bound, CancellationToken ct);
}
