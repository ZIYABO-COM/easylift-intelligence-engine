// P01/P02 — Rental Decision panel on the quotation detail page: compares the supported fulfilment options
// (owned, investor-owned, supplier, combined) for the opened revision. EL-W02-05: comparison, accessibility, races.
// Read-only: the From/Return dates are used only for this check and are never saved. No ERP record changes.
// Shown only when the feature is switched on for this build AND the user's role has the permissions.
// The server checks everything again on every request (feature flag, permissions, revision).
import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { can } from '../../utils/permissions';
import { previewQuotationAssessment, PreviewResponse } from './intelligenceApi';
import type { AssessmentResult, Coverage, Money, PlanState, PublicEvidence, PublicPlan, PublicReason } from './intelligenceTypes';

export const INTELLIGENCE_PERMISSION = 'Intelligence.QuotationPreview.View';
const QUOTATION_VIEW = 'Sales.Quotations.View';

/** Build-time switch (VITE_INTELLIGENCE_ENABLED=true). Off by default. */
export function isIntelligenceUiEnabled(): boolean {
  return import.meta.env.VITE_INTELLIGENCE_ENABLED === 'true';
}

/** The panel is shown only with the feature on and both permissions (P00 rule 12: hidden in the UI, rejected by the API). */
export function canSeeRentalDecision(): boolean {
  return isIntelligenceUiEnabled() && can(INTELLIGENCE_PERMISSION) && can(QUOTATION_VIEW);
}

const STATE_STYLE: Record<PlanState, { label: string; bg: string; color: string }> = {
  feasible:              { label: 'Verified',              bg: '#dafbe1', color: '#1a7f37' },
  conditional:           { label: 'Conditional',           bg: '#fff8c5', color: '#9a6700' },
  infeasible:            { label: 'Infeasible',            bg: '#ffebe9', color: '#b3261e' },
  insufficient_evidence: { label: 'Insufficient Evidence', bg: '#f6f8fa', color: '#57606a' },
};

// Links are only followed when they point to an approved EasyLift screen (defence in depth: the server builds them).
const SAFE_HREF = /^\/(quotations|rental-orders|equipment)\/[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$/;

function formatDubai(utc: string): string {
  const d = new Date(utc);
  if (Number.isNaN(d.getTime())) return utc;
  const date = d.toLocaleDateString('en-GB', { timeZone: 'Asia/Dubai', day: '2-digit', month: 'short', year: 'numeric' });
  const time = d.toLocaleTimeString('en-GB', { timeZone: 'Asia/Dubai', hour: '2-digit', minute: '2-digit', hour12: false });
  return time === '00:00' ? date : `${date} ${time}`;
}

/** "2027-01-19" + 1 day = "2027-01-20" (date-only arithmetic, no time zone). */
function addDay(iso: string): string {
  const [y, m, d] = iso.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d + 1)).toISOString().slice(0, 10);
}

/** A period as UAE days: "10 Jan 2027 – 14 Jan 2027" when it runs from midnight to midnight (end = unit free again). */
function formatPeriod(startUtc: string, endUtcExclusive: string): string {
  const s = formatDubai(startUtc);
  const e = formatDubai(endUtcExclusive);
  const end = new Date(endUtcExclusive);
  if (s.length === 11 && e.length === 11 && !Number.isNaN(end.getTime())) {
    const lastDay = new Date(end.getTime() - 1).toLocaleDateString('en-GB', { timeZone: 'Asia/Dubai', day: '2-digit', month: 'short', year: 'numeric' });
    return `${s} – ${lastDay}`;
  }
  return `${s} until ${e}`;
}

function formatDateOnly(iso: string): string {
  const [y, m, d] = iso.split('-').map(Number);
  if (!y || !m || !d) return iso;
  return new Date(Date.UTC(y, m - 1, d)).toLocaleDateString('en-GB', { timeZone: 'UTC', day: '2-digit', month: 'short', year: 'numeric' });
}

/** "2027-01-20" (exclusive end) - 1 day = "2027-01-19" (last included day). */
function lastIncludedDay(isoExclusive: string): string {
  const [y, m, d] = isoExclusive.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d - 1)).toISOString().slice(0, 10);
}

function problemText(r: Extract<PreviewResponse, { ok: false }>): string {
  switch (r.status) {
    case 0:   return 'Could not reach the server. Check your connection and try again.';
    case 400: return r.problem?.message ?? 'The request was not accepted. Please check the dates.';
    case 401: return 'Your session has expired. Please sign in again.';
    case 403: return 'You do not have permission to use Rental Decision.';
    case 404: return 'Rental Decision is not available for this quotation.';
    case 409: return 'This quotation has changed since the page was opened. Reload the page and try again.';
    case 429: return 'Too many checks in a short time. Please wait a moment and try again.';
    default:  return 'The decision service is temporarily unavailable, so no result is shown. Please try again later.';
  }
}

interface Props {
  quotationId: string;
  revisionNumber: number;
}

export function RentalDecisionPanel({ quotationId, revisionNumber }: Props) {
  const [firstDay, setFirstDay] = useState('');
  const [lastDay, setLastDay] = useState('');
  const [inputError, setInputError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const [result, setResult] = useState<AssessmentResult | null>(null);
  const [failure, setFailure] = useState<{ text: string; reference?: string; reload?: boolean } | null>(null);
  const abortRef = useRef<AbortController | null>(null);
  const requestSeq = useRef(0);   // EL-T23: only the latest request may show a result

  // A result belongs to one quotation revision: clear it when the page shows another one.
  useEffect(() => {
    setResult(null);
    setFailure(null);
    requestSeq.current++;            // any answer still on its way belongs to the old revision
    abortRef.current?.abort();
  }, [quotationId, revisionNumber]);

  useEffect(() => () => abortRef.current?.abort(), []);

  // A result belongs to the dates it was checked with: editing a date clears it at once (review item A).
  function changeDate(setter: (v: string) => void, value: string) {
    setter(value);
    setResult(null);
    setFailure(null);
    setInputError(null);
    requestSeq.current++;            // any answer still on its way belongs to the old dates
    abortRef.current?.abort();
    abortRef.current = null;
    setLoading(false);
  }

  if (!canSeeRentalDecision()) return null;

  async function check() {
    setInputError(null);
    setFailure(null);
    setResult(null);

    if ((firstDay && !lastDay) || (!firstDay && lastDay)) {
      setInputError('Enter both dates, or leave both empty.');
      return;
    }
    if (firstDay && lastDay && lastDay < firstDay) {
      setInputError('The last rental day cannot be before the first rental day.');
      return;
    }

    abortRef.current?.abort();
    const controller = new AbortController();
    abortRef.current = controller;
    const seq = ++requestSeq.current;
    setLoading(true);
    try {
      // The contract uses an exclusive end: the day after the last rental day (unit free again).
      const scenario = firstDay ? { startDate: firstDay, endDateExclusive: addDay(lastDay) } : null;
      const r = await previewQuotationAssessment(quotationId, revisionNumber, scenario, controller.signal);
      if (controller.signal.aborted || seq !== requestSeq.current) return;   // superseded: ignore
      if (r.ok) {
        const dates = r.result.serviceWindow?.dates ?? null;
        const sameScenario = scenario === null
          ? dates === null
          : dates !== null && dates.startDate === scenario.startDate && dates.endDateExclusive === scenario.endDateExclusive;
        if (r.result.quotationId.toLowerCase() !== quotationId.toLowerCase() || r.result.quotationRevision !== revisionNumber) {
          setFailure({ text: 'The answer did not match this quotation revision, so it is not shown. Reload the page and try again.' });
        } else if (!sameScenario) {
          setFailure({ text: 'The answer did not match the dates that were checked, so it is not shown. Please try again.' });
        } else {
          setResult(r.result);
        }
      } else {
        setFailure({ text: problemText(r), reference: r.problem?.correlationId, reload: r.status === 409 });
      }
    } catch {
      // cancelled (page changed or closed): nothing to show
    } finally {
      if (abortRef.current === controller) setLoading(false);
    }
  }

  return (
    <div className="el-card" style={{ marginBottom: 16 }} data-testid="rental-decision-panel" aria-busy={loading}>
      <h3 style={{ marginTop: 0, marginBottom: 4 }}>Rental Decision</h3>
      <div style={{ fontSize: 13, color: '#57606a', marginBottom: 12 }}>
        Compares the fulfilment options this quotation revision can use — owned fleet, investor-owned units, supplier
        sub-rentals and a combination — as far as you are allowed to see them. Advisory preview: the dates are used for
        this check only and nothing is saved. Driver and site readiness are shown as open checks, never as confirmed.
      </div>

      <div style={{ display: 'flex', gap: 12, alignItems: 'flex-end', flexWrap: 'wrap', marginBottom: 8 }}>
        <div className="el-field" style={{ marginBottom: 0 }}>
          <label htmlFor="rd-first">First rental day</label>
          <input id="rd-first" type="date" value={firstDay} onChange={(e) => changeDate(setFirstDay, e.target.value)} disabled={loading} />
        </div>
        <div className="el-field" style={{ marginBottom: 0 }}>
          <label htmlFor="rd-last">Last rental day (included)</label>
          <input id="rd-last" type="date" value={lastDay} onChange={(e) => changeDate(setLastDay, e.target.value)} disabled={loading} />
        </div>
        <button type="button" className="el-btn" onClick={check} disabled={loading}>
          {loading ? 'Checking…' : 'Check rental options'}
        </button>
      </div>
      <div style={{ fontSize: 12, color: '#6b7785', marginBottom: 12 }}>
        Both days are included; the unit is free again the day after the last rental day. Without dates the check cannot
        confirm availability; the quotation's "Valid Until" date is never used as a rental period.
      </div>

      <div role="status" aria-live="polite" style={{ fontSize: 13, color: '#57606a', minHeight: loading ? 18 : 0 }}>
        {loading ? 'Checking the rental options for this revision…' : ''}
      </div>
      {inputError && <div className="el-error" role="alert">{inputError}</div>}
      {failure && (
        <div className="el-error" role="alert">
          {failure.text}
          {failure.reload && (
            <div style={{ marginTop: 6 }}>
              <button type="button" className="el-btn" onClick={() => window.location.reload()}>Reload quotation</button>
            </div>
          )}
          {failure.reference && <div style={{ fontSize: 11, color: '#6b7785', marginTop: 4 }}>Reference: {failure.reference}</div>}
        </div>
      )}
      {result && <AssessmentView result={result} />}
    </div>
  );
}

// P02: one title per plan type.
const PLAN_TITLE: Record<string, string> = {
  owned: 'OWNED FLEET',
  mixed: 'COMBINED (OWNED + OTHER SOURCES)',
  investor_owned: 'INVESTOR-OWNED',
  supplier_sub_rental: 'SUPPLIER SUB-RENTAL',
};

const PLAN_NAME: Record<string, string> = {
  owned: 'Owned fleet',
  mixed: 'Combined',
  investor_owned: 'Investor-owned',
  supplier_sub_rental: 'Supplier sub-rental',
};

/** The point that matters most for this option: for an infeasible option, why it cannot cover; otherwise the first reason. */
function mainPoint(p: PublicPlan): PublicReason | undefined {
  if (p.state === 'infeasible') {
    const blocking = p.reasons.find((r) => r.code === 'incomplete_coverage' || r.code === 'equipment_conflict');
    if (blocking) return blocking;
  }
  return p.reasons[0];
}

/** The weakest moment of a plan: the coverage row with the largest gap (then the fewest verified units). */
function weakestRow(p: PublicPlan): Coverage | null {
  if (p.coverage.length === 0) return null;
  return [...p.coverage].sort((a, b) =>
    (b.requiredUnits - b.verifiedUnits - b.conditionalUnits) - (a.requiredUnits - a.verifiedUnits - a.conditionalUnits)
    || a.verifiedUnits - b.verifiedUnits)[0];
}

/**
 * EL-T22: side-by-side comparison of the options (one row per plan, in the server's order — NOT a ranking).
 * Scrolls sideways on narrow screens; the scroll area can be focused with the keyboard.
 */
function ComparisonTable({ result, refs }: { result: AssessmentResult; refs: (ids: string[]) => JSX.Element[] }) {
  const costs = new Map(result.economics.knownCosts.map((k) => [k.planKey, k]));
  const costsShown = result.economics.state !== 'unavailable';
  return (
    <div role="region" aria-label="Comparison of rental options" tabIndex={0}
      style={{ overflowX: 'auto', marginTop: 8 }} data-testid="rental-decision-comparison">
      <table className="el-table" style={{ minWidth: 560 }}>
        <caption style={{ textAlign: 'left', fontSize: 12, color: '#6b7785', paddingBottom: 4 }}>
          Options are listed, not ranked. Open an option below for its periods and reasons.
        </caption>
        <thead>
          <tr>
            <th scope="col">Option</th>
            <th scope="col">Operational result</th>
            <th scope="col">Weakest period</th>
            {costsShown && <th scope="col">Known amount so far</th>}
            <th scope="col">Main open point</th>
          </tr>
        </thead>
        <tbody>
          {result.plans.map((p) => {
            const s = STATE_STYLE[p.state] ?? STATE_STYLE.insufficient_evidence;
            const w = weakestRow(p);
            const k = costs.get(p.planKey);
            return (
              <tr key={p.planKey} data-testid={`rental-decision-option-${p.planKey}`}>
                <th scope="row" style={{ textAlign: 'left' }}>{PLAN_NAME[p.planType] ?? p.planType}</th>
                <td><span style={{ background: s.bg, color: s.color, borderRadius: 4, padding: '2px 8px', fontSize: 12, fontWeight: 600 }}>{s.label}</span></td>
                <td>
                  {w
                    ? <>{w.verifiedUnits + w.conditionalUnits} of {w.requiredUnits} ({w.verifiedUnits} verified), {formatPeriod(w.interval.startUtc, w.interval.endUtcExclusive)}{refs(w.evidenceIds)}</>
                    : 'Not assessed'}
                </td>
                {costsShown && <td>{k ? <>{formatMoney(k.knownCost)}{refs(k.evidenceIds)}</> : 'No verified amount'}</td>}
                <td>{(() => { const m = mainPoint(p); return m ? <>{m.text}{refs(m.evidenceIds)}</> : '—'; })()}</td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}

function AssessmentView({ result }: { result: AssessmentResult }) {
  const refNo = new Map(result.evidence.map((e, i) => [e.evidenceId, i + 1]));
  const refs = (ids: string[]) =>
    ids.filter((id) => refNo.has(id)).map((id) => (
      <sup key={id} style={{ marginLeft: 2 }}>
        <a href={`#el-ev-${id}`} onClick={(ev) => jumpToEvidence(ev, id)}
          aria-label={`Evidence ${refNo.get(id)}`} style={{ color: '#0969da', textDecoration: 'none' }}>
          [{refNo.get(id)}]
        </a>
      </sup>
    ));
  const requirementLabel = new Map(result.requirements.map((r) => [r.requirementKey, r.label]));
  // A limitation that repeats a plan reason word for word is shown once (under WHY).
  const shown = new Set(result.plans.flatMap((p) => p.reasons.map((r) => `${r.code}|${r.text}`)));
  const otherLimitations = result.limitations.filter((l) => !shown.has(`${l.code}|${l.text}`));

  return (
    <div data-testid="rental-decision-result">
      <div style={{ fontSize: 13, color: '#57606a', marginBottom: 8 }}>
        Quotation revision {result.quotationRevision}
        {result.serviceWindow
          ? <> · rental period {formatDateOnly(result.serviceWindow.dates.startDate)} – {formatDateOnly(lastIncludedDay(result.serviceWindow.dates.endDateExclusive))} (UAE days; unit free again {formatDateOnly(result.serviceWindow.dates.endDateExclusive)})</>
          : <> · no rental period entered</>}
        {' '}· checked {formatDubai(result.assessedAt)}
      </div>

      <div style={{ fontSize: 12, fontWeight: 600, color: '#6b7785', margin: '12px 0 4px' }}>REQUIREMENTS</div>
      {result.requirements.length === 0
        ? <div style={{ fontSize: 13 }}>No equipment requirement could be identified on this quotation.</div>
        : (
          <ul style={{ margin: 0, paddingLeft: 18, fontSize: 13 }}>
            {result.requirements.map((r) => (
              <li key={r.requirementKey}>
                {r.label} — {r.requiredUnits === null ? 'quantity not resolved' : `${r.requiredUnits} unit${r.requiredUnits === 1 ? '' : 's'}`}
                {refs(r.evidenceIds)}
              </li>
            ))}
          </ul>
        )}

      <div style={{ fontSize: 12, fontWeight: 600, color: '#6b7785', margin: '12px 0 4px' }}>OPTIONS</div>
      <ComparisonTable result={result} refs={refs} />

      {result.plans.map((p) => {
        const s = STATE_STYLE[p.state] ?? STATE_STYLE.insufficient_evidence;
        return (
          <details key={p.planKey} style={{ marginTop: 12 }} open={result.plans.length === 1}>
            <summary style={{ display: 'flex', alignItems: 'center', gap: 8, cursor: 'pointer' }}>
              <span style={{ fontSize: 12, fontWeight: 600, color: '#6b7785' }}>{PLAN_TITLE[p.planType] ?? 'PLAN'}</span>
              <span data-testid="rental-decision-state"
                style={{ background: s.bg, color: s.color, borderRadius: 4, padding: '2px 8px', fontSize: 12, fontWeight: 600 }}>
                {s.label}
              </span>
            </summary>
            {p.coverage.length > 0 && (
              <div style={{ overflowX: 'auto' }}>
              <table className="el-table" style={{ marginTop: 8, minWidth: 520 }}>
                <thead>
                  <tr><th>Requirement</th><th>Period (UAE days)</th><th style={{ textAlign: 'right' }}>Required</th>
                    <th style={{ textAlign: 'right' }}>Verified</th><th style={{ textAlign: 'right' }}>Conditional</th>
                    <th style={{ textAlign: 'right' }}>Not covered</th></tr>
                </thead>
                <tbody>
                  {p.coverage.map((c: Coverage, i) => (
                    <tr key={`${c.requirementKey}-${i}`}>
                      <td>{requirementLabel.get(c.requirementKey) ?? c.requirementKey}</td>
                      <td>{formatPeriod(c.interval.startUtc, c.interval.endUtcExclusive)}{refs(c.evidenceIds)}</td>
                      <td style={{ textAlign: 'right' }}>{c.requiredUnits}</td>
                      <td style={{ textAlign: 'right' }}>{c.verifiedUnits}</td>
                      <td style={{ textAlign: 'right' }}>{c.conditionalUnits}</td>
                      <td style={{ textAlign: 'right' }}>{Math.max(0, c.requiredUnits - c.verifiedUnits - c.conditionalUnits)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
              </div>
            )}
            <ReasonList title="WHY" reasons={p.reasons} refs={refs} />
          </details>
        );
      })}

      <ReasonList title="LIMITATIONS" reasons={otherLimitations} refs={refs} />

      {result.economics.state !== 'unavailable' && (
        <div data-testid="rental-decision-costs">
          <div style={{ fontSize: 12, fontWeight: 600, color: '#6b7785', margin: '12px 0 4px' }}>KNOWN AMOUNTS SO FAR (NOT A RANKING)</div>
          <div style={{ fontSize: 12, color: '#6b7785', marginBottom: 4 }}>
            Derived from recorded rates and booked days. Not a complete contractual cost, a confirmed payable or a profit figure.
          </div>
          {result.economics.knownCosts.length === 0
            ? <div style={{ fontSize: 13 }}>No verified cost amount for any plan.</div>
            : (
              <ul style={{ margin: 0, paddingLeft: 18, fontSize: 13 }}>
                {result.economics.knownCosts.map((k) => (
                  <li key={k.planKey}>
                    {PLAN_NAME[result.plans.find((p) => p.planKey === k.planKey)?.planType ?? ''] ?? k.planKey}:
                    {' '}known so far {formatMoney(k.knownCost)}{refs(k.evidenceIds)}
                  </li>
                ))}
              </ul>
            )}
          {result.economics.state !== 'comparable' && (
            <div style={{ fontSize: 12, color: '#6b7785', marginTop: 4 }}>
              Costs are incomplete or not yet comparable, so no option is called cheaper.
            </div>
          )}
          <ReasonList title="WHAT IS MISSING" reasons={result.economics.limitations} refs={refs} />
        </div>
      )}

      {result.customerExposure && (
        <div data-testid="rental-decision-exposure">
          <div style={{ fontSize: 12, fontWeight: 600, color: '#6b7785', margin: '12px 0 4px' }}>CUSTOMER EXPOSURE (FACTS ONLY)</div>
          <div style={{ fontSize: 13 }}>
            Outstanding {formatMoney(result.customerExposure.currentOutstanding)}
            {' '}· overdue {formatMoney(result.customerExposure.overdueOutstanding)}
            {' '}· as of {formatDubai(result.customerExposure.asOfUtc)}
            {refs(result.customerExposure.evidenceIds)}
          </div>
        </div>
      )}

      <ToConfirm result={result} refs={refs} />

      {/* P07 §3.3 / VA-04, VA-06: only a COMPLETE assessment whose next step is "review the supported option" is stated as
          having nothing to act on. An incomplete result or a missing next step never shows this sentence. */}
      {result.assessmentState === 'assessed' && result.nextAction?.code === 'review_supported_plan' && (
        <div style={{ fontSize: 13, color: '#57606a', margin: '12px 0 0' }} data-testid="insight-empty">
          No actionable issue identified for this quotation based on the currently available evidence.
        </div>
      )}

      {result.nextAction && (
        <>
          <div style={{ fontSize: 12, fontWeight: 600, color: '#6b7785', margin: '12px 0 4px' }}>NEXT STEP</div>
          <div style={{ fontSize: 13 }}>{result.nextAction.text}{refs(result.nextAction.evidenceIds)}</div>
        </>
      )}

      <div style={{ fontSize: 12, fontWeight: 600, color: '#6b7785', margin: '12px 0 4px' }}>EVIDENCE</div>
      <ol style={{ margin: 0, paddingLeft: 22, fontSize: 12 }}>
        {result.evidence.map((e) => <EvidenceItem key={e.evidenceId} e={e} />)}
      </ol>
    </div>
  );
}

// Reasons that are decisions or checks someone must confirm (not facts like a booking conflict).
const CONFIRMATION_CODES = new Set([
  'supplier_unconfirmed', 'equipment_fit_unconfirmed', 'maintenance_unconfirmed', 'driver_readiness_unconfirmed',
  'site_clearance_unconfirmed', 'return_unconfirmed', 'commercial_basis_unconfirmed', 'requirement_unresolved', 'dates_unverified',
]);

/** Step 4 review §5: one list of what still needs business / operational confirmation, across all options. */
function ToConfirm({ result, refs }: { result: AssessmentResult; refs: (ids: string[]) => JSX.Element[] }) {
  const items = new Map<string, PublicReason>();
  for (const r of [...result.plans.flatMap((p) => p.reasons), ...result.economics.limitations, ...result.limitations]) {
    if (CONFIRMATION_CODES.has(r.code) && !items.has(r.code)) items.set(r.code, r);
  }
  if (items.size === 0) return null;
  return (
    <div data-testid="rental-decision-to-confirm">
      <ReasonList title="TO CONFIRM BEFORE DECIDING" reasons={[...items.values()]} refs={refs} />
    </div>
  );
}

/** Shows a contract money value exactly as sent (string), with thousands separators; no floating-point maths. */
function formatMoney(m: Money): string {
  const [whole, fraction] = m.amount.replace(/^-/, '').split('.');
  const grouped = whole.replace(/\B(?=(\d{3})+(?!\d))/g, ',');
  const sign = m.amount.startsWith('-') ? '-' : '';
  return `${m.currency} ${sign}${grouped}${fraction !== undefined ? '.' + fraction : ''} (${m.taxBasis === 'inclusive' ? 'incl. tax' : 'excl. tax'})`;
}

function ReasonList({ title, reasons, refs }: { title: string; reasons: PublicReason[]; refs: (ids: string[]) => JSX.Element[] }) {
  if (reasons.length === 0) return null;
  return (
    <>
      <div style={{ fontSize: 12, fontWeight: 600, color: '#6b7785', margin: '12px 0 4px' }}>{title}</div>
      <ul style={{ margin: 0, paddingLeft: 18, fontSize: 13 }}>
        {reasons.map((r, i) => <li key={`${r.code}-${i}`}>{r.text}{refs(r.evidenceIds)}</li>)}
      </ul>
    </>
  );
}

/**
 * A reference number like [7] jumps to evidence line 7 (same page; no route change) and briefly highlights it, so the
 * user can see which EasyLift fact a statement rests on. Keyboard users: Enter on the number moves focus there.
 */
function jumpToEvidence(ev: { preventDefault: () => void }, id: string) {
  ev.preventDefault();
  const el = document.getElementById(`el-ev-${id}`);
  if (!el) return;
  el.scrollIntoView({ behavior: 'smooth', block: 'center' });
  el.focus({ preventScroll: true });
  el.style.background = '#fff8c5';
  window.setTimeout(() => { el.style.background = ''; }, 1500);
}

function EvidenceItem({ e }: { e: PublicEvidence }) {
  const kind = e.kind === 'observed' ? '' : ` (${e.kind.replace('_', ' ')})`;
  return (
    <li id={`el-ev-${e.evidenceId}`} tabIndex={-1} style={{ marginBottom: 2, transition: 'background 0.3s' }}>
      {e.href && SAFE_HREF.test(e.href)
        ? <Link to={e.href} style={{ color: '#0969da', textDecoration: 'none' }}>{e.label}</Link>
        : <span>{e.label}</span>}
      <span style={{ color: '#6b7785' }}>{kind}</span>
    </li>
  );
}
