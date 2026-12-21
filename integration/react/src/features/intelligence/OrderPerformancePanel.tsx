// P04 — Order performance panel on the rental order detail page (EL-W04-05).
// Shows, per order line and calendar month, whether the period is covered by billing, still open, needs review or is a
// verified gap — with the reasons, the next EasyLift action and links to the evidence the user may open.
// Read-only: nothing is saved and no ERP record changes. Shown only with the feature switched on for this build AND
// both permissions; the server checks everything again on every request (feature flag, permissions, scope, stamp).
import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { can } from '../../utils/permissions';
import { isIntelligenceUiEnabled } from './RentalDecisionPanel';
import { previewOrderPerformance, OrderPerformanceResponse } from './orderPerformanceApi';
import type { OrderEvidence, OrderMoney, OrderPerformanceResult, SegmentState } from './orderPerformanceTypes';

export const ORDER_PERFORMANCE_PERMISSION = 'Intelligence.OrderPerformance.View';
const ORDER_VIEW = 'Sales.RentalOrders.View';

export function canSeeOrderPerformance(): boolean {
  return isIntelligenceUiEnabled() && can(ORDER_PERFORMANCE_PERMISSION) && can(ORDER_VIEW);
}

const STATE: Record<SegmentState, { label: string; bg: string; color: string }> = {
  covered_confirmed:       { label: 'Billed (timesheet invoice)',  bg: '#dafbe1', color: '#1a7f37' },
  covered_alternate:       { label: 'Billed (order invoice)',      bg: '#dafbe1', color: '#1a7f37' },
  pending_draft:           { label: 'Draft invoice only',          bg: '#fff8c5', color: '#9a6700' },
  reconciliation_required: { label: 'Needs review',                bg: '#fff8c5', color: '#9a6700' },
  verified_gap:            { label: 'Not billed (verified)',       bg: '#ffebe9', color: '#b3261e' },
  period_open:             { label: 'Period still running',        bg: '#f6f8fa', color: '#57606a' },
  not_assessable:          { label: 'Not assessed',                bg: '#f6f8fa', color: '#57606a' },
};

const REASON: Record<string, string> = {
  unit_not_selected: 'No unit is selected on this order line.',
  rate_basis_unsupported: 'This rate basis is not assessed yet (only daily, weekly and monthly).',
  order_not_billable: 'The order is not in a billable status.',
  order_period_unknown: 'The order has no rental start date, so there is no period to check.',
  period_not_ended: 'This month has not ended yet. This does not say whether billing is due.',
  overlapping_coverage: 'More than one confirmed invoice covers this month.',
  partial_match: 'An invoice exists that may relate to this month, but it does not clearly cover it.',
  obligation_not_demonstrated: 'An order invoice exists, but it does not clearly contain this line unchanged.',
  deployment_link_missing: 'The unit’s mobilization is not linked to this order for the whole month.',
  work_not_approved: 'A timesheet for this month is not approved.',
  source_read_incomplete: 'Some records could not be read completely.',
};

const NEXT: Record<string, string> = {
  none: '',
  select_unit_on_order: 'Select a unit on the order line.',
  link_deployment_to_order: 'Link the mobilization to this order.',
  approve_timesheet: 'Review and approve the timesheet.',
  confirm_draft_invoice: 'Review and confirm the draft invoice.',
  review_overlapping_invoices: 'Review the overlapping invoices.',
  verify_alternate_coverage: 'Check that the order invoice covers this unit.',
  check_billing_record: 'Check the billing record for this month.',
  await_period_end: 'Check again after the month ends.',
};

const LIMITATION: Record<string, string> = {
  historical_terms_unavailable: 'Based on the order’s current terms; earlier versions of the terms are not kept.',
  billing_schedule_unconfirmed: 'No approved billing schedule exists; months are calendar months, not billing due dates.',
  quantification_withheld: 'No amount is calculated for missing billing until a calculation basis is approved.',
  alternate_coverage_fallback: '“Billed (order invoice)” relies on the invoice containing an unchanged copy of the order line. Please verify.',
  rate_basis_unsupported: 'Lines with this rate basis are not assessed.',
};

const COMPONENT: Record<string, string> = {
  sub_rental_without_bill: 'Sub-rental without a confirmed vendor bill',
  owned_unit_cost_unattributed: 'Owned unit cost (not recorded per order)',
  expense_not_allocated: 'Operating expenses (not allocated to orders)',
};

const SAFE_HREF = /^\/(rental-orders|invoices|timesheets|sub-rental-orders)\/[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$/;
const KIND: Record<string, string> = {
  order: 'Order', order_line: 'Order line', deployment: 'Mobilization', timesheet: 'Timesheet',
  invoice: 'Invoice', sub_rental: 'Sub-rental', vendor_bill: 'Vendor bill',
};

function monthLabel(startIso: string, endExclusiveIso: string): string {
  const [y, m, d] = startIso.split('-').map(Number);
  const [ey, em, ed] = endExclusiveIso.split('-').map(Number);
  const start = new Date(Date.UTC(y, m - 1, d));
  const last = new Date(Date.UTC(ey, em - 1, ed - 1));
  // A whole calendar month runs from the 1st to the 1st of the next month (exclusive end).
  const whole = d === 1 && ed === 1 && (ey * 12 + em) - (y * 12 + m) === 1;
  if (whole) return start.toLocaleDateString('en-GB', { timeZone: 'UTC', month: 'short', year: 'numeric' });
  const fmt = (x: Date) => x.toLocaleDateString('en-GB', { timeZone: 'UTC', day: '2-digit', month: 'short', year: 'numeric' });
  return `${fmt(start)} – ${fmt(last)}`;
}

function money(m: OrderMoney): string {
  const n = Number(m.amount);
  return `${m.currency} ${Number.isFinite(n) ? n.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 }) : m.amount}`;
}

function problemText(r: Extract<OrderPerformanceResponse, { ok: false }>): string {
  switch (r.status) {
    case 0:   return 'Could not reach the server. Check your connection and try again.';
    case 400: return r.problem?.message ?? 'The request was not accepted.';
    case 401: return 'Your session has expired. Please sign in again.';
    case 403: return 'You do not have permission to use the order performance check.';
    case 404: return 'The order performance check is not available for this order.';
    case 409: return 'This rental order has changed since the page was opened. Reload the page and try again.';
    case 429: return 'Too many checks in a short time. Please wait a moment and try again.';
    default:  return 'The order performance check is temporarily unavailable, so no result is shown. Please try again later.';
  }
}

interface Props { orderId: string; }

export function OrderPerformancePanel({ orderId }: Props) {
  const [loading, setLoading] = useState(false);
  const [result, setResult] = useState<OrderPerformanceResult | null>(null);
  const [failure, setFailure] = useState<{ text: string; reference?: string; reload?: boolean } | null>(null);
  const abortRef = useRef<AbortController | null>(null);
  const requestSeq = useRef(0);   // only the latest request may show a result

  useEffect(() => {
    setResult(null);
    setFailure(null);
    requestSeq.current++;
    abortRef.current?.abort();
  }, [orderId]);
  useEffect(() => () => abortRef.current?.abort(), []);

  if (!canSeeOrderPerformance()) return null;

  async function check() {
    setFailure(null);
    setResult(null);
    abortRef.current?.abort();
    const controller = new AbortController();
    abortRef.current = controller;
    const seq = ++requestSeq.current;
    setLoading(true);
    try {
      const r = await previewOrderPerformance(orderId, null, controller.signal);
      if (controller.signal.aborted || seq !== requestSeq.current) return;
      if (r.ok) {
        if (r.result.order.orderId.toLowerCase() !== orderId.toLowerCase()) {
          setFailure({ text: 'The answer did not match this order, so it is not shown. Reload the page and try again.' });
        } else {
          setResult(r.result);
        }
      } else {
        setFailure({ text: problemText(r), reference: r.problem?.correlationId, reload: r.status === 409 });
      }
    } catch {
      // cancelled: nothing to show
    } finally {
      if (abortRef.current === controller) setLoading(false);
    }
  }

  return (
    <div className="el-card" style={{ marginBottom: 16 }} data-testid="order-performance-panel" aria-busy={loading}>
      <h3 style={{ marginTop: 0, marginBottom: 4 }}>Order Performance</h3>
      <div style={{ fontSize: 13, color: '#57606a', marginBottom: 12 }}>
        Checks, for each unit on this order and each calendar month, whether the month is covered by billing. Advisory
        and read-only: nothing is saved and nothing is changed. Where the records do not prove the answer, the month is
        shown as &ldquo;Needs review&rdquo; with the next step.
      </div>
      <button type="button" className="el-btn" onClick={check} disabled={loading}>
        {loading ? 'Checking…' : 'Check billing coverage'}
      </button>
      <div role="status" aria-live="polite" style={{ fontSize: 13, color: '#57606a', minHeight: loading ? 18 : 0, marginTop: 8 }}>
        {loading ? 'Checking billing coverage for this order…' : ''}
      </div>
      {failure && (
        <div className="el-error" role="alert">
          {failure.text}
          {failure.reload && (
            <div style={{ marginTop: 6 }}>
              <button type="button" className="el-btn" onClick={() => window.location.reload()}>Reload order</button>
            </div>
          )}
          {failure.reference && <div style={{ fontSize: 11, color: '#6b7785', marginTop: 4 }}>Reference: {failure.reference}</div>}
        </div>
      )}
      {result && <ResultView result={result} />}
    </div>
  );
}

function ResultView({ result }: { result: OrderPerformanceResult }) {
  const evidence = new Map(result.evidence.map((e) => [e.id, e]));
  const refs = (ids: string[]) =>
    ids.map((id) => evidence.get(id)).filter((e): e is OrderEvidence => !!e && e.kind !== 'order' && e.kind !== 'order_line')
      .map((e) => (e.href && SAFE_HREF.test(e.href)
        ? <Link key={e.id} to={e.href} style={{ marginRight: 8 }}>{KIND[e.kind] ?? e.kind} {e.id}</Link>
        : <span key={e.id} style={{ marginRight: 8, color: '#57606a' }}>{KIND[e.kind] ?? e.kind} {e.id}</span>));
  const counts = result.billingSummary.counts;
  const assessed = new Date(result.order.assessedAt).toLocaleString('en-GB', { timeZone: 'Asia/Dubai', day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' });

  return (
    <div style={{ marginTop: 12 }} data-testid="order-performance-result">
      <div style={{ fontSize: 12, color: '#6b7785', marginBottom: 8 }}>
        Order {result.order.orderNumber} · checked {assessed} (UAE time) · period {monthLabel(result.order.window.startDate, result.order.window.endDateExclusive)}
        {' '}· current known terms
      </div>

      <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginBottom: 12 }} aria-label="Summary by status">
        {(Object.keys(STATE) as SegmentState[]).filter((s) => counts[s] > 0).map((s) => (
          <span key={s} style={{ background: STATE[s].bg, color: STATE[s].color, padding: '2px 8px', borderRadius: 12, fontSize: 12, fontWeight: 600 }}>
            {STATE[s].label}: {counts[s]}
          </span>
        ))}
      </div>

      {/* P07 §3.3 / VA-04, VA-06: the sentence appears only when EVERY period of EVERY line is confirmed as billed or is
          still open. Any not-assessed, needs-review, draft, alternate-coverage or unbilled period suppresses it. */}
      {result.obligations.length > 0
        && result.obligations.every((o) => o.segments.length > 0
          && o.segments.every((s) => s.state === 'covered_confirmed' || s.state === 'period_open')) && (
        <div style={{ fontSize: 13, color: '#57606a', marginBottom: 12 }} data-testid="insight-empty">
          No actionable insights identified for this order based on the currently available evidence.
        </div>
      )}

      {result.obligations.map((o) => (
        <div key={o.obligationId} style={{ marginBottom: 12 }}>
          <div style={{ fontWeight: 600, fontSize: 14, marginBottom: 4 }}>
            {o.label}{o.unitRate ? ` · ${money(o.unitRate)}` : ''}
          </div>
          <div role="region" aria-label={`Billing coverage for ${o.label}`} tabIndex={0} style={{ overflowX: 'auto' }}>
            <table className="el-table" style={{ minWidth: 560 }}>
              <thead>
                <tr><th>Period</th><th>Status</th><th>Why</th><th>Next step</th><th>Evidence</th></tr>
              </thead>
              <tbody>
                {o.segments.map((s) => (
                  <tr key={s.period.startDate}>
                    <td>{monthLabel(s.period.startDate, s.period.endDateExclusive)}</td>
                    <td>
                      <span style={{ background: STATE[s.state].bg, color: STATE[s.state].color, padding: '2px 8px', borderRadius: 12, fontSize: 12, fontWeight: 600 }}>
                        {STATE[s.state].label}
                      </span>
                    </td>
                    <td style={{ fontSize: 13 }}>{s.reasons.map((r) => REASON[r] ?? r).join(' ')}</td>
                    <td style={{ fontSize: 13 }}>{NEXT[s.nextCheck] ?? s.nextCheck}</td>
                    <td style={{ fontSize: 12 }}>{refs(s.evidenceIds)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      ))}

      {(result.billingSummary.overlappingInvoiceIds.length > 0 || result.billingSummary.unlinkedInvoiceIds.length > 0) && (
        <div style={{ fontSize: 13, marginBottom: 12 }}>
          {result.billingSummary.overlappingInvoiceIds.length > 0 && <div>Overlapping invoices: {refs(result.billingSummary.overlappingInvoiceIds)}</div>}
          {result.billingSummary.unlinkedInvoiceIds.length > 0 && <div>Invoices of this customer not linked to this order: {refs(result.billingSummary.unlinkedInvoiceIds)}</div>}
        </div>
      )}

      {result.collections && (
        <div style={{ marginBottom: 12 }}>
          <div style={{ fontSize: 12, color: '#6b7785', fontWeight: 600, marginBottom: 4 }}>COLLECTIONS (CONFIRMED INVOICES OF THIS ORDER)</div>
          {result.collections.length === 0 ? <div style={{ fontSize: 13 }}>No confirmed invoice of this order.</div> : (
            <table className="el-table">
              <thead><tr><th>Invoice</th><th>Invoiced</th><th>Received</th><th>Credits applied</th></tr></thead>
              <tbody>
                {result.collections.map((c) => (
                  <tr key={c.invoiceId}><td>{refs([c.invoiceId])}</td><td>{money(c.invoiced)}</td><td>{money(c.paid)}</td><td>{money(c.creditsApplied)}</td></tr>
                ))}
              </tbody>
            </table>
          )}
        </div>
      )}

      {result.costs && (
        <div style={{ marginBottom: 12 }}>
          <div style={{ fontSize: 12, color: '#6b7785', fontWeight: 600, marginBottom: 4 }}>KNOWN COSTS (NOT A PROFIT FIGURE)</div>
          {result.costs.knownAttributable.length === 0
            ? <div style={{ fontSize: 13 }}>No confirmed vendor bill is linked to this order.</div>
            : result.costs.knownAttributable.map((k) => (
              <div key={k.evidenceId} style={{ fontSize: 13 }}>Vendor bill {k.evidenceId}: {money(k.amount)} ({k.status.replace('_', ' ')})</div>
            ))}
          {result.costs.missingComponents.length > 0 && (
            <div style={{ fontSize: 13, marginTop: 4 }}>
              Not included: {result.costs.missingComponents.map((m) => COMPONENT[m.component] ?? m.component).join('; ')}.
            </div>
          )}
        </div>
      )}

      <ul style={{ fontSize: 12, color: '#57606a', margin: 0, paddingLeft: 18 }} aria-label="Limitations">
        {result.limitations.map((l) => <li key={l}>{LIMITATION[l] ?? l}</li>)}
      </ul>
    </div>
  );
}
