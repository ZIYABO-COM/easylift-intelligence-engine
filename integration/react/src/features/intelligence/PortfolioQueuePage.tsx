// P06 — Review queue page (EL-W06-04). Lists quotations and rental orders that need a decision, WHY (finding) and the
// NEXT CHECK, with a link to the exact quotation or rental order. Read-only: nothing is saved, no work is assigned and
// no ERP action starts; decisions stay on the existing pages, which run their own checks again when opened.
// Shown only with the feature switched on for this build AND Intelligence.PortfolioQueue.View; the server checks
// everything again on every request (feature flag, permissions, scope, filters, page token).
import { useCallback, useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { AppLayout } from '../../layouts/AppLayout';
import { can } from '../../utils/permissions';
import { isIntelligenceUiEnabled } from './RentalDecisionPanel';
import { queryPortfolioQueue, PortfolioQueueResponse } from './portfolioQueueApi';
import type { AnchorType, PortfolioQueueResult, QueueFilters, ReviewerFunction } from './portfolioQueueTypes';

export const PORTFOLIO_QUEUE_PERMISSION = 'Intelligence.PortfolioQueue.View';
const PAGE_SIZE = 20;

export function canSeePortfolioQueue(): boolean {
  return isIntelligenceUiEnabled() && can(PORTFOLIO_QUEUE_PERMISSION);
}

const TYPE_LABEL: Record<AnchorType, string> = { quotation: 'Quotation', rental_order: 'Rental order' };
const FUNCTION_LABEL: Record<ReviewerFunction, string> = {
  sales: 'Sales', operations: 'Operations', procurement: 'Procurement', finance: 'Finance', commercial_review: 'Commercial review',
};
const FUNCTIONS: ReviewerFunction[] = ['sales', 'operations', 'procurement', 'finance', 'commercial_review'];
const TYPES: AnchorType[] = ['quotation', 'rental_order'];

const FINDING: Record<string, string> = {
  dates_unverified: 'Service dates are not set on the quotation',
  requirement_unresolved: 'The requirement is not clear enough to check',
  return_unconfirmed: 'A unit’s return from another order is not confirmed',
  supplier_unconfirmed: 'Supplier capacity is not confirmed',
  equipment_fit_unconfirmed: 'Equipment suitability is not confirmed',
  maintenance_unconfirmed: 'Maintenance readiness is not confirmed',
  driver_readiness_unconfirmed: 'Driver readiness is not confirmed',
  site_clearance_unconfirmed: 'Site clearance is not confirmed',
  equipment_conflict: 'The units are already booked in this period',
  incomplete_coverage: 'Available units do not cover the whole requirement',
  no_feasible_plan: 'No supply plan covers the requirement',
  plan_conditions_unconfirmed: 'The best plan still has open conditions',
  not_assessable: 'A period could not be assessed',
  reconciliation_required: 'Billing records need review',
  covered_alternate: 'Billed through another record — needs a check',
  pending_draft: 'Only a draft invoice exists',
  verified_gap: 'Work done but not billed (verified)',
};

const NEXT: Record<string, string> = {
  confirm_requirements: 'Confirm the requirement and dates',
  review_alternatives: 'Review other units or supply options',
  confirm_return: 'Confirm the unit’s return',
  verify_operations: 'Verify operational readiness',
  confirm_supplier: 'Confirm with the supplier',
  verify_commercial_terms: 'Verify the commercial terms',
  select_unit_on_order: 'Select a unit on the order line',
  link_deployment_to_order: 'Link the deployment to the order',
  approve_timesheet: 'Approve the timesheet',
  confirm_draft_invoice: 'Confirm or cancel the draft invoice',
  review_overlapping_invoices: 'Review the overlapping invoices',
  verify_alternate_coverage: 'Verify the alternate billing record',
  check_billing_record: 'Check the billing record',
};

const BASIS: Record<string, string> = {
  service_window_start: 'service start',
  valid_until: 'quotation valid until (ordering only — not a rental date)',
  earliest_actionable_period: 'earliest period needing action',
  none: 'no date',
};

const LIMITATION: Record<string, string> = {
  rules_unconfirmed: 'Which items are listed, who reviews them and the order are engineering defaults awaiting business confirmation.',
  source_not_in_scope: 'Some record types are not in your access, so they are not checked or counted.',
  bound_reached: 'Only a limited number of records is checked per request. More exist — use the filters to narrow the list.',
  candidates_not_assessed: 'Some records could not be checked right now; they are not shown as "nothing to do".',
  quotation_dates_not_stored: 'Quotations have no service dates in EasyLift, so quotations are ordered by their Valid Until date.',
};

const SAFE_LINK = /^\/(quotations|rental-orders)\/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/;

function day(iso: string): string {
  const [y, m, d] = iso.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d)).toLocaleDateString('en-GB', { timeZone: 'UTC', day: '2-digit', month: 'short', year: 'numeric' });
}

function problemText(r: Extract<PortfolioQueueResponse, { ok: false }>): string {
  switch (r.status) {
    case 0:   return 'Could not reach the server. Check your connection and try again.';
    case 400: return r.problem?.message ?? 'The request was not accepted.';
    case 401: return 'Your session has expired. Please sign in again.';
    case 403: return 'You do not have permission to use the review queue.';
    case 404: return 'The review queue is not available.';
    case 429: return 'Too many requests in a short time. Please wait a moment and try again.';
    default:  return 'The review queue is temporarily unavailable, so no list is shown. Quotations and rental orders are not affected.';
  }
}

/** P06 queue content. P07: also shown inside the list-page insight drawer, fixed to one record type. */
export function PortfolioQueueView({ fixedType, embedded = false }: { fixedType?: AnchorType; embedded?: boolean }) {
  const [filters, setFilters] = useState<QueueFilters>({ anchorTypes: fixedType ? [fixedType] : [], reviewerFunctions: [] });
  const [draft, setDraft] = useState<QueueFilters>({ anchorTypes: fixedType ? [fixedType] : [], reviewerFunctions: [] });
  const [result, setResult] = useState<PortfolioQueueResult | null>(null);
  const [loading, setLoading] = useState(false);
  const [failure, setFailure] = useState<{ text: string; reference?: string } | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const abortRef = useRef<AbortController | null>(null);
  const seqRef = useRef(0);

  const load = useCallback(async (f: QueueFilters, token: string | null) => {
    abortRef.current?.abort();
    const controller = new AbortController();
    abortRef.current = controller;
    const seq = ++seqRef.current;
    setLoading(true);
    setFailure(null);
    try {
      const r = await queryPortfolioQueue(f, PAGE_SIZE, token, controller.signal);
      if (controller.signal.aborted || seq !== seqRef.current) return;
      if (r.ok) {
        setResult(r.result);
      } else if (r.status === 400 && token) {
        // The list changed or the page link expired (contract §6): start again at page 1 with a short notice.
        setNotice('The list changed since the last page was loaded, so it was reloaded from the first page.');
        void load(f, null);
        return;
      } else {
        setResult(null);
        setFailure({ text: problemText(r), reference: r.problem?.correlationId });
      }
    } catch {
      // cancelled: nothing to show
    } finally {
      if (abortRef.current === controller) setLoading(false);
    }
  }, []);

  useEffect(() => {
    if (canSeePortfolioQueue()) void load(filters, null);
    return () => abortRef.current?.abort();
  }, [filters, load]);

  if (!canSeePortfolioQueue()) {
    return <div className="el-card" style={{ margin: embedded ? 0 : 16 }}>The review queue is not available for your account.</div>;
  }

  function toggle<T extends string>(list: T[], value: T): T[] {
    return list.includes(value) ? list.filter((v) => v !== value) : [...list, value];
  }

  const comp = result?.completeness;
  const groups = result?.groups ?? [];
  const firstPosition = groups.length ? groups[0].position : 0;

  return (
    <div style={{ padding: embedded ? 0 : 16 }} data-testid={embedded ? 'portfolio-queue-embedded' : 'portfolio-queue-page'} aria-busy={loading}>
      {!embedded && (<>
      <h2 style={{ marginTop: 0, marginBottom: 4 }}>Review queue</h2>
      <div style={{ fontSize: 13, color: '#57606a', marginBottom: 12 }}>
        Quotations and rental orders that need a check, why, and who would usually check it. Read-only: nothing is saved,
        no work is assigned and nothing changes in EasyLift. Open a record to act on it there.
      </div>
      </>)}

      <div className="el-card" style={{ marginBottom: 12, display: 'flex', gap: 24, flexWrap: 'wrap', alignItems: 'flex-end' }}>
        {!fixedType && (<fieldset style={{ border: 0, padding: 0, margin: 0 }}>
          <legend style={{ fontSize: 13, fontWeight: 600 }}>Record type</legend>
          {TYPES.map((t) => (
            <label key={t} style={{ marginRight: 12, fontSize: 13 }}>
              <input type="checkbox" checked={draft.anchorTypes.includes(t)}
                onChange={() => setDraft({ ...draft, anchorTypes: toggle(draft.anchorTypes, t) })} /> {TYPE_LABEL[t]}
            </label>
          ))}
        </fieldset>)}
        <fieldset style={{ border: 0, padding: 0, margin: 0 }}>
          <legend style={{ fontSize: 13, fontWeight: 600 }}>Reviewer</legend>
          {FUNCTIONS.map((f) => (
            <label key={f} style={{ marginRight: 12, fontSize: 13 }}>
              <input type="checkbox" checked={draft.reviewerFunctions.includes(f)}
                onChange={() => setDraft({ ...draft, reviewerFunctions: toggle(draft.reviewerFunctions, f) })} /> {FUNCTION_LABEL[f]}
            </label>
          ))}
        </fieldset>
        <button type="button" className="el-btn" disabled={loading}
          onClick={() => { setNotice(null); setFilters({ ...draft }); }}>
          {loading ? 'Loading…' : 'Apply'}
        </button>
        <span style={{ fontSize: 12, color: '#57606a' }}>No ticks = all.</span>
      </div>

      <div role="status" aria-live="polite" style={{ fontSize: 13, color: '#57606a', minHeight: 18 }}>
        {loading ? 'Checking records…' : notice}
      </div>

      {failure && (
        <div className="el-card" style={{ borderColor: '#b3261e', color: '#b3261e', marginBottom: 12 }} role="alert">
          {failure.text}
          {failure.reference && <div style={{ fontSize: 12, color: '#57606a' }}>Reference: {failure.reference}</div>}
          <div style={{ marginTop: 8 }}>
            <button type="button" className="el-btn" onClick={() => void load(filters, null)} disabled={loading}>Try again</button>
          </div>
        </div>
      )}

      {result && comp && (
        <>
          {comp.state === 'no_sources_in_scope' && (
            <div className="el-card" style={{ marginBottom: 12 }}>
              No review sources are in your access (quotation decision or order performance permissions are needed).
              This is not an empty queue.
            </div>
          )}
          {comp.state === 'partial' && (
            <div className="el-card" style={{ background: '#fff8c5', marginBottom: 12 }}>
              <strong>Partial list.</strong> {comp.candidatesAssessed} record(s) checked
              {comp.notAssessed > 0 && <>, {comp.notAssessed} could not be checked</>}
              {comp.boundReached && <>; more records exist than are checked per request</>}.
              The counts below describe the records checked, not the whole portfolio.
            </div>
          )}
          {comp.state === 'complete' && groups.length === 0 && result.counts.groups === 0 && (
            <div className="el-card" style={{ background: '#dafbe1', marginBottom: 12 }}>
              Nothing needs review among the {comp.candidatesAssessed} record(s) checked.
            </div>
          )}

          {result.counts.groups > 0 && (
            <div style={{ fontSize: 13, marginBottom: 8 }}>
              <strong>{result.counts.groups}</strong> item(s) with <strong>{result.counts.findings}</strong> finding(s) among the
              records checked — {FUNCTIONS.filter((f) => result.counts.byReviewerFunction[f] > 0)
                .map((f) => `${FUNCTION_LABEL[f]} ${result.counts.byReviewerFunction[f]}`).join(', ')}.
              {groups.length > 0 && <> Showing {firstPosition}–{firstPosition + groups.length - 1}.</>}
            </div>
          )}

          {groups.length > 0 && (
            <table className="el-table" style={{ width: '100%' }}>
              <thead>
                <tr><th>#</th><th>Record</th><th>Decision date</th><th>Why</th><th>Next check</th><th>Reviewer</th></tr>
              </thead>
              <tbody>
                {groups.map((g) => g.findings.map((f, i) => (
                  <tr key={`${g.position}-${f.code}-${f.nextCheck}`}>
                    {i === 0 && (
                      <>
                        <td rowSpan={g.findings.length}>{g.position}</td>
                        <td rowSpan={g.findings.length}>
                          {SAFE_LINK.test(g.anchor.link)
                            ? <Link to={g.anchor.link}>{g.anchor.number}</Link>
                            : g.anchor.number}
                          {g.anchor.revision !== null && <> (rev {g.anchor.revision})</>}
                          <div style={{ fontSize: 12, color: '#57606a' }}>{TYPE_LABEL[g.anchor.type]} · {g.anchor.status}</div>
                        </td>
                        <td rowSpan={g.findings.length}>
                          {g.decisionDate ? day(g.decisionDate) : '—'}
                          <div style={{ fontSize: 12, color: '#57606a' }}>{BASIS[g.decisionDateBasis] ?? ''}</div>
                        </td>
                      </>
                    )}
                    <td>{FINDING[f.code] ?? f.code}</td>
                    <td>{NEXT[f.nextCheck] ?? f.nextCheck}</td>
                    <td>{FUNCTION_LABEL[f.reviewerFunction] ?? f.reviewerFunction}</td>
                  </tr>
                )))}
              </tbody>
            </table>
          )}

          <div style={{ display: 'flex', gap: 8, marginTop: 12 }}>
            {firstPosition > 1 && (
              <button type="button" className="el-btn" disabled={loading} onClick={() => { setNotice(null); void load(filters, null); }}>
                First page
              </button>
            )}
            {result.page.nextPageToken && (
              <button type="button" className="el-btn" disabled={loading}
                onClick={() => { setNotice(null); void load(filters, result.page.nextPageToken); }}>
                Next page
              </button>
            )}
          </div>

          {result.limitations.length > 0 && (
            <ul style={{ fontSize: 12, color: '#57606a', marginTop: 12 }}>
              {result.limitations.map((l) => <li key={l}>{LIMITATION[l] ?? l}</li>)}
            </ul>
          )}
          <div style={{ fontSize: 12, color: '#57606a' }}>Checked {day(result.assessmentDate)} (Asia/Dubai). Not saved.</div>
        </>
      )}
    </div>
  );
}

/** P06 route page (kept unchanged as the P07-D1 fallback). */
export function PortfolioQueuePage() {
  return <AppLayout><PortfolioQueueView /></AppLayout>;
}

export default PortfolioQueuePage;
