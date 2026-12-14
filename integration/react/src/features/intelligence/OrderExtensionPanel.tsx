// P05 — Extension check panel on the rental order detail page (EL-W05-05).
// The user picks a proposed new last rental day; the panel shows, per order line, whether the extra days conflict with
// other commitments of the unit, what is still uncertain, the next EasyLift action, evidence-backed alternatives and the
// order's billing history from the order performance check. Read-only: the proposed day is NOT saved, the order is NOT
// extended and nothing is reserved or repriced. Shown only with the feature switched on for this build AND both
// permissions; the server checks everything again on every request (feature flag, permissions, scope, stamp).
import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { can } from '../../utils/permissions';
import { isIntelligenceUiEnabled } from './RentalDecisionPanel';
import { previewOrderExtension, OrderExtensionResponse } from './orderExtensionApi';
import type { ExtensionEvidence, ExtensionHold, ExtensionState, OrderExtensionResult, StateCounts } from './orderExtensionTypes';
import type { OrderMoney } from './orderPerformanceTypes';

export const ORDER_EXTENSION_PERMISSION = 'Intelligence.OrderExtension.View';
const ORDER_VIEW = 'Sales.RentalOrders.View';

export function canSeeOrderExtension(): boolean {
  return isIntelligenceUiEnabled() && can(ORDER_EXTENSION_PERMISSION) && can(ORDER_VIEW);
}

const STATE: Record<ExtensionState, { label: string; bg: string; color: string }> = {
  conflict_confirmed: { label: 'Conflict found',                     bg: '#ffebe9', color: '#b3261e' },
  conditional:        { label: 'Possible — checks needed',           bg: '#fff8c5', color: '#9a6700' },
  no_conflict_found:  { label: 'No conflict found (not a confirmation)', bg: '#dafbe1', color: '#1a7f37' },
  not_assessable:     { label: 'Cannot be assessed',                 bg: '#f6f8fa', color: '#57606a' },
};

const REASON: Record<string, string> = {
  order_is_draft: 'This order is still a draft. Change its dates on the order itself.',
  order_ended: 'This rental has ended, so it cannot be extended.',
  order_cancelled: 'This order is cancelled.',
  current_end_unknown: 'The order has no end date, so there is no current last day to extend from.',
  proposed_not_after_current_end: 'The proposed day is not after the current last rental day.',
  extension_too_long: 'The extension is longer than 366 days.',
  unit_not_selected: 'No unit is selected on this order line.',
  line_not_assessable: 'At least one line could not be checked.',
  confirmed_commitment_overlaps: 'The unit is already booked on a confirmed commitment during the extra days.',
  provisional_hold_overlaps: 'A draft booking of the unit falls in the extra days (not confirmed).',
  release_not_evidenced: 'The unit’s return from another commitment is not recorded yet.',
  supplier_cover_unconfirmed: 'The supplier has not confirmed the unit for the extra days (no linked sub-rental covers them).',
};

const CONDITION: Record<string, string> = {
  readiness_unverified: 'readiness for the extra days is not verified',
  unit_status_needs_check: 'the unit is currently not ready (maintenance, service or damage)',
  adjacent_commitment: 'the unit is booked from the next day — no turnaround buffer',
  provisional_hold_in_window: 'a draft booking falls in these days',
  release_not_evidenced: 'a return is not recorded yet',
  supplier_cover_unconfirmed: 'supplier cover is not confirmed',
  fit_unverified: 'suitability for this job is not verified',
  unit_swap_required: 'the unit on site would have to be swapped',
};

const NEXT: Record<string, string> = {
  none: '',
  edit_draft_order: 'Edit the draft order’s dates.',
  review_order_status: 'Check the order status.',
  select_unit_on_order: 'Select a unit on the order line.',
  review_conflicting_commitment: 'Review the other booking, or use a shorter extension or another unit.',
  confirm_provisional_hold: 'Confirm whether the draft booking will go ahead.',
  confirm_unit_return: 'Confirm the unit’s return from the other commitment.',
  confirm_supplier_extension: 'Ask the supplier to extend the sub-rental.',
  confirm_unit_readiness: 'Confirm the unit is ready for the extra days.',
};

const LIMITATION: Record<string, string> = {
  historical_terms_unavailable: 'Based on the order’s current terms; earlier versions of the terms are not kept.',
  rules_unconfirmed: 'Date and booking rules are engineering defaults awaiting business confirmation.',
  term_end_from_planned_return: 'The current last day is taken from the planned return date (the order has no end date).',
  additional_window_starts_before_assessment_date: 'Some of the extra days are already in the past.',
  other_order_identity_withheld: 'Other bookings are shown without their order or customer.',
  history_not_in_scope: 'Billing history is not shown (order performance permission needed).',
  history_unavailable: 'Billing history could not be loaded; the extension result above is still valid.',
  customer_exposure_not_shown: 'Customer balance is not part of this check.',
};

const COUNT_LABEL: Record<keyof StateCounts, string> = {
  covered_confirmed: 'Billed (timesheet invoice)', covered_alternate: 'Billed (order invoice)', pending_draft: 'Draft invoice only',
  reconciliation_required: 'Needs review', verified_gap: 'Not billed (verified)', period_open: 'Period still running',
  not_assessable: 'Not assessed',
};

const COMPONENT: Record<string, string> = {
  sub_rental_without_bill: 'sub-rental without a confirmed vendor bill',
  owned_unit_cost_unattributed: 'owned unit cost (not recorded per order)',
  expense_not_allocated: 'operating expenses (not allocated to orders)',
};

const SAFE_HREF = /^\/(rental-orders|equipment|sub-rental-orders)\/[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$/;
const KIND: Record<string, string> = {
  order: 'Order', order_line: 'Order line', unit: 'Unit', other_order_line: 'Other booking', mobilization: 'Mobilization', sub_rental: 'Sub-rental',
};
const ISO_DAY = /^\d{4}-\d{2}-\d{2}$/;

function day(iso: string): string {
  const [y, m, d] = iso.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d)).toLocaleDateString('en-GB', { timeZone: 'UTC', day: '2-digit', month: 'short', year: 'numeric' });
}

/** Half-open window -> "10 Feb 2027 – 15 Feb 2027" (last day = end − 1). */
function span(startIso: string, endExclusiveIso: string): string {
  const [y, m, d] = endExclusiveIso.split('-').map(Number);
  const last = new Date(Date.UTC(y, m - 1, d - 1)).toISOString().slice(0, 10);
  return startIso === last ? day(startIso) : `${day(startIso)} – ${day(last)}`;
}

function money(m: OrderMoney): string {
  const n = Number(m.amount);
  return `${m.currency} ${Number.isFinite(n) ? n.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 }) : m.amount}`;
}

function problemText(r: Extract<OrderExtensionResponse, { ok: false }>): string {
  switch (r.status) {
    case 0:   return 'Could not reach the server. Check your connection and try again.';
    case 400: return r.problem?.message ?? 'The request was not accepted.';
    case 401: return 'Your session has expired. Please sign in again.';
    case 403: return 'You do not have permission to use the extension check.';
    case 404: return 'The extension check is not available for this order.';
    case 409: return 'This rental order has changed since the page was opened. Reload the page and try again.';
    case 429: return 'Too many checks in a short time. Please wait a moment and try again.';
    default:  return 'The extension check is temporarily unavailable, so no result is shown. Please try again later.';
  }
}

interface Props { orderId: string; }

export function OrderExtensionPanel({ orderId }: Props) {
  const [proposed, setProposed] = useState('');
  const [loading, setLoading] = useState(false);
  const [result, setResult] = useState<OrderExtensionResult | null>(null);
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

  if (!canSeeOrderExtension()) return null;

  async function check(dayIso: string) {
    setFailure(null);
    setResult(null);
    if (!ISO_DAY.test(dayIso)) {
      setFailure({ text: 'Choose the proposed new last rental day first.' });
      return;
    }
    abortRef.current?.abort();
    const controller = new AbortController();
    abortRef.current = controller;
    const seq = ++requestSeq.current;
    setLoading(true);
    try {
      const r = await previewOrderExtension(orderId, dayIso, null, controller.signal);
      if (controller.signal.aborted || seq !== requestSeq.current) return;
      if (r.ok) {
        if (r.result.order.orderId.toLowerCase() !== orderId.toLowerCase() || r.result.order.proposedLastDay !== dayIso) {
          setFailure({ text: 'The answer did not match this order and day, so it is not shown. Reload the page and try again.' });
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

  function tryDay(dayIso: string) {
    setProposed(dayIso);
    void check(dayIso);
  }

  return (
    <div className="el-card" style={{ marginBottom: 16 }} data-testid="order-extension-panel" aria-busy={loading}>
      <h3 style={{ marginTop: 0, marginBottom: 4 }}>Extension Check</h3>
      <div style={{ fontSize: 13, color: '#57606a', marginBottom: 12 }}>
        Checks whether keeping this order&rsquo;s units until a later last day would clash with other bookings of the same
        units. Advisory and read-only: the order is not extended, nothing is reserved and the proposed day is not saved.
      </div>
      <div style={{ display: 'flex', gap: 8, alignItems: 'flex-end', flexWrap: 'wrap' }}>
        <label style={{ fontSize: 13 }}>
          Proposed new last rental day
          <br />
          <input type="date" className="el-input" value={proposed} onChange={(e) => setProposed(e.target.value)}
            disabled={loading} aria-label="Proposed new last rental day" />
        </label>
        <button type="button" className="el-btn" onClick={() => check(proposed)} disabled={loading || !proposed}>
          {loading ? 'Checking…' : 'Check extension'}
        </button>
      </div>
      <div role="status" aria-live="polite" style={{ fontSize: 13, color: '#57606a', minHeight: loading ? 18 : 0, marginTop: 8 }}>
        {loading ? 'Checking other bookings of the units on this order…' : ''}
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
      {result && <ResultView result={result} onTryDay={tryDay} disabled={loading} />}
    </div>
  );
}

function Badge({ state }: { state: ExtensionState }) {
  return (
    <span style={{ background: STATE[state].bg, color: STATE[state].color, padding: '2px 8px', borderRadius: 12, fontSize: 12, fontWeight: 600 }}>
      {STATE[state].label}
    </span>
  );
}

function ResultView({ result, onTryDay, disabled }: { result: OrderExtensionResult; onTryDay: (d: string) => void; disabled: boolean }) {
  const evidence = new Map(result.evidence.map((e) => [e.id, e]));
  const lineLabel = new Map(result.lines.map((l) => [l.lineId, l.label]));
  const link = (e: ExtensionEvidence | undefined, text?: string) => {
    if (!e) return null;
    const label = text ?? `${KIND[e.kind] ?? e.kind} ${e.id}`;
    return e.href && SAFE_HREF.test(e.href)
      ? <Link key={e.id} to={e.href} style={{ marginRight: 8 }}>{label}</Link>
      : <span key={e.id} style={{ marginRight: 8, color: '#57606a' }}>{label}</span>;
  };
  const refs = (ids: string[]) =>
    ids.map((id) => evidence.get(id)).filter((e): e is ExtensionEvidence => !!e && e.kind !== 'order' && e.kind !== 'order_line').map((e) => link(e));
  const hold = (h: ExtensionHold) => {
    const what = h.reference && SAFE_HREF.test(h.reference.href)
      ? <Link to={h.reference.href}>{h.reference.orderNumber}</Link>
      : (h.commitmentKind === 'mobilization' ? 'a mobilization of this unit' : 'another booking of this unit');
    const kind = h.holdClass === 'confirmed' ? 'confirmed' : h.holdClass === 'provisional' ? 'draft' : 'return not recorded';
    return (
      <div key={`${h.evidenceId}-${h.overlap.startDate}`}>
        {span(h.overlap.startDate, h.overlap.endDateExclusive)} ({h.days} {h.days === 1 ? 'day' : 'days'}): {what}, {kind}
      </div>
    );
  };
  const assessed = new Date(result.order.assessedAt).toLocaleString('en-GB', { timeZone: 'Asia/Dubai', day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' });
  const alt = result.alternatives;
  const h = result.history;

  return (
    <div style={{ marginTop: 12 }} data-testid="order-extension-result">
      <div style={{ fontSize: 12, color: '#6b7785', marginBottom: 8 }}>
        Order {result.order.orderNumber} · checked {assessed} (UAE time) · current last day{' '}
        {result.order.currentLastDay ? day(result.order.currentLastDay) : 'unknown'} → proposed {day(result.order.proposedLastDay)}
        {result.order.additionalWindow && <> · extra days {span(result.order.additionalWindow.startDate, result.order.additionalWindow.endDateExclusive)}</>}
        {' '}· not saved
      </div>

      <div style={{ marginBottom: 12 }}>
        <Badge state={result.outcome} />
        {result.outcome === 'not_assessable' && (
          <div style={{ fontSize: 13, marginTop: 6 }}>{result.outcomeReasons.map((r) => REASON[r] ?? r).join(' ')}</div>
        )}
      </div>

      {result.lines.length > 0 && (
        <div role="region" aria-label="Extension result by order line" tabIndex={0} style={{ overflowX: 'auto', marginBottom: 12 }}>
          <table className="el-table" style={{ minWidth: 640 }}>
            <thead>
              <tr><th>Line</th><th>Unit</th><th>Result</th><th>Why</th><th>Next step</th><th>Evidence</th></tr>
            </thead>
            <tbody>
              {result.lines.map((l) => (
                <tr key={l.lineId}>
                  <td style={{ fontSize: 13 }}>{l.label}</td>
                  <td style={{ fontSize: 13 }}>
                    {l.unit ? link({ id: '', kind: 'unit', observedAt: '', href: l.unit.href }, l.unit.code) : '—'}
                    {l.unit && l.unit.ownership !== 'owned' && <div style={{ fontSize: 11, color: '#57606a' }}>{l.unit.ownership === 'supplier' ? 'Supplier unit' : 'Investor unit'}</div>}
                  </td>
                  <td><Badge state={l.state} /></td>
                  <td style={{ fontSize: 13 }}>
                    {l.reasons.map((r) => <div key={r}>{REASON[r] ?? r}</div>)}
                    {l.conflicts.map(hold)}
                    {l.otherHolds.map(hold)}
                    {l.lastFreeDay && <div>Free until {day(l.lastFreeDay)}.</div>}
                    {l.conditions.length > 0 && <div style={{ color: '#57606a' }}>Still to check: {l.conditions.map((c) => CONDITION[c] ?? c).join('; ')}.</div>}
                  </td>
                  <td style={{ fontSize: 13 }}>{NEXT[l.nextCheck] ?? l.nextCheck}</td>
                  <td style={{ fontSize: 12 }}>{refs(l.evidenceIds)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {(alt.shortenedExtension || alt.replacements.length > 0 || alt.shortenedNotOfferedReason === 'conflict_starts_on_first_additional_day') && (
        <div style={{ marginBottom: 12 }}>
          <div style={{ fontSize: 12, color: '#6b7785', fontWeight: 600, marginBottom: 4 }}>OPTIONS (NOT RANKED, NOTHING IS RESERVED)</div>
          {alt.shortenedExtension && (
            <div style={{ fontSize: 13, marginBottom: 6 }}>
              Shorter extension to <strong>{day(alt.shortenedExtension.proposedLastDay)}</strong> ({alt.shortenedExtension.additionalDays} extra days):
              no confirmed conflict, but {alt.shortenedExtension.conditions.map((c) => CONDITION[c] ?? c).join('; ')}.{' '}
              <button type="button" className="el-btn" onClick={() => onTryDay(alt.shortenedExtension!.proposedLastDay)} disabled={disabled}>
                Check this day
              </button>
            </div>
          )}
          {alt.shortenedNotOfferedReason === 'conflict_starts_on_first_additional_day' && (
            <div style={{ fontSize: 13, marginBottom: 6 }}>No shorter extension is possible: the other booking starts on the first extra day.</div>
          )}
          {alt.replacements.map((r) => (
            <div key={r.lineId} style={{ fontSize: 13, marginBottom: 4 }}>
              {lineLabel.get(r.lineId)} — another unit for {span(r.swapWindow.startDate, r.swapWindow.endDateExclusive)}:{' '}
              {r.noneFound
                ? 'no free unit of the same category was found.'
                : <>{r.candidates.map((c) => link({ id: c.evidenceId, kind: 'unit', observedAt: '', href: c.href }, c.code))}
                    <span style={{ color: '#57606a' }}>(possible only: suitability and readiness not verified; the unit on site would have to be swapped)</span></>}
            </div>
          ))}
        </div>
      )}

      {h.availability === 'shown' && h.billingCounts && (
        <div style={{ marginBottom: 12 }}>
          <div style={{ fontSize: 12, color: '#6b7785', fontWeight: 600, marginBottom: 4 }}>
            BILLING HISTORY OF THE CURRENT TERM{h.window ? ` (${span(h.window.startDate, h.window.endDateExclusive)})` : ''} — NOT A FORECAST
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginBottom: 4 }}>
            {(Object.keys(COUNT_LABEL) as (keyof StateCounts)[]).filter((k) => h.billingCounts![k] > 0).map((k) => (
              <span key={k} style={{ background: '#f6f8fa', padding: '2px 8px', borderRadius: 12, fontSize: 12 }}>{COUNT_LABEL[k]}: {h.billingCounts![k]}</span>
            ))}
          </div>
          {h.collectionsTotals && (
            <div style={{ fontSize: 13 }}>
              Invoiced {money(h.collectionsTotals.invoiced)} · received {money(h.collectionsTotals.paid)} · credits applied {money(h.collectionsTotals.creditsApplied)}
            </div>
          )}
          {h.knownCosts && (
            <div style={{ fontSize: 13 }}>
              Known costs {money(h.knownCosts)} (not a profit figure)
              {h.missingCostComponents && h.missingCostComponents.length > 0 && <> · not included: {h.missingCostComponents.map((c) => COMPONENT[c] ?? c).join('; ')}</>}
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
