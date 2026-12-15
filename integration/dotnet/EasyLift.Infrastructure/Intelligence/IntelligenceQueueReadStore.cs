using EasyLift.Application.Features.Intelligence.Common;
using EasyLift.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EasyLift.Infrastructure.Intelligence;

/// <summary>
/// P06 (EL-W06-03): the portfolio-queue candidate reads (contract §3.2). Uses ONLY the read-only
/// IntelligenceReadDbContext (same scoped instance as IntelligenceReadStore, so the reads join its snapshot transaction).
/// Columns: Quotations Id, QuotationNumber, RevisionNumber, Status, QuotationType, OriginalQuotationId, IsDeleted (granted
/// in P01 / P02) + ValidUntil (granted by 30_reader_grants_p06_queue.sql); RentalOrders Id, OrderNumber, Status,
/// RentalStartDate, IsDeleted (granted in P01). Never saves.
/// </summary>
public sealed class IntelligenceQueueReadStore : IIntelligenceQueueReadStore
{
    private readonly IntelligenceReadDbContext _db;

    public IntelligenceQueueReadStore(IntelligenceReadDbContext db) => _db = db;

    public async Task<QueueCandidateRead<QueueQuotationCandidate>> GetQueueQuotationCandidatesAsync(
        DateTime validFromUtc, int bound, CancellationToken ct)
    {
        var from = DateTime.SpecifyKind(validFromUtc, DateTimeKind.Utc);
        var all = _db.QueueQuotations;
        var query = all.Where(q => !q.IsDeleted
            && q.QuotationType == QuotationType.Rental
            && (q.Status == QuotationStatus.Draft || q.Status == QuotationStatus.Sent || q.Status == QuotationStatus.PendingSalesReview
                || q.Status == QuotationStatus.SalesApproved || q.Status == QuotationStatus.Approved)
            && (q.ValidUntil == null || q.ValidUntil >= from)
            // latest revision: no later, non-deleted revision of the same chain (chain link = OriginalQuotationId)
            && !all.Any(o => !o.IsDeleted && o.RevisionNumber > q.RevisionNumber
                             && (o.OriginalQuotationId == q.Id
                                 || (q.OriginalQuotationId != null && o.OriginalQuotationId == q.OriginalQuotationId))));

        var found = await query.CountAsync(ct);
        var rows = await query
            .OrderBy(q => q.ValidUntil == null).ThenBy(q => q.ValidUntil).ThenBy(q => q.QuotationNumber).ThenBy(q => q.Id)
            .Take(bound)
            .Select(q => new { q.Id, q.QuotationNumber, q.RevisionNumber, q.Status, q.ValidUntil })
            .ToListAsync(ct);
        return new QueueCandidateRead<QueueQuotationCandidate>(found, rows
            .Select(r => new QueueQuotationCandidate(r.Id, r.QuotationNumber, r.RevisionNumber, r.Status,
                r.ValidUntil is DateTime v ? DateTime.SpecifyKind(v, DateTimeKind.Utc) : null))
            .ToList());
    }

    public async Task<QueueCandidateRead<QueueOrderCandidate>> GetQueueOrderCandidatesAsync(int bound, CancellationToken ct)
    {
        var query = _db.RentalOrders.Where(o => !o.IsDeleted
            && (o.Status == RentalOrderStatus.Active || o.Status == RentalOrderStatus.ReturnDue
                || o.Status == RentalOrderStatus.Returned || o.Status == RentalOrderStatus.FinalBilling));

        var found = await query.CountAsync(ct);
        var rows = await query
            .OrderBy(o => o.RentalStartDate == null).ThenBy(o => o.RentalStartDate).ThenBy(o => o.OrderNumber).ThenBy(o => o.Id)
            .Take(bound)
            .Select(o => new { o.Id, o.OrderNumber, o.Status, o.RentalStartDate })
            .ToListAsync(ct);
        return new QueueCandidateRead<QueueOrderCandidate>(found, rows
            .Select(r => new QueueOrderCandidate(r.Id, r.OrderNumber, r.Status,
                r.RentalStartDate is DateTime s ? DateTime.SpecifyKind(s, DateTimeKind.Utc) : null))
            .ToList());
    }
}
