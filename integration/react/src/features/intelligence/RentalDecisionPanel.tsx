// P01 — Rental Decision panel (owned-fleet quotation preview) on the quotation detail page.
// Read-only: the From/Return dates are used only for this check and are never saved. No ERP record changes.
// Shown only when the feature is switched on for this build AND the user's role has the permissions.
// The server checks everything again on every request (feature flag, permissions, revision).
import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { can } from '../../utils/permissions';
import { previewQuotationAssessment, PreviewResponse } from './intelligenceApi';
import type { AssessmentResult, Coverage, Money, PlanState, PublicEvidence, PublicReason } from './intelligenceTypes';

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
  const [failure, setFailure] = useState<{ text: string; reference?: string } | null>(null);
  const abortRef = useRef<AbortController | null>(null);

  // A result belongs to one quotation revision: clear it when the page shows another one.
  useEffect(() => {
    setResult(null);
    setFailure(null);
    abortRef.current?.abort();
  }, [quotationId, revisionNumber]);

  useEffect(() => () => abortRef.current?.abort(), []);

  // A result belongs to the dates it was checked with: editing a date clears it at once (review item A).
  function changeDate(setter: (v: string) => void, value: string) {
    setter(value);
    setResult(null);
    setFailure(null);
    setInputError(null);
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
    setLoading(true);
    try {
      // The contract uses an exclusive end: the day after the last rental day (unit free again).
      const scenario = firstDay ? { startDate: firstDay, endDateExclusive: addDay(lastDay) } : null;
      const r = await previewQuotationAssessment(quotationId, revisionNumber, scenario, controller.signal);
      if (controller.signal.aborted) return;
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
        setFailure({ text: problemText(r), reference: r.problem?.correlationId });
      }
    } catch {
      // cancelled (page changed or closed): nothing to show
    } finally {
      if (abortRef.current === controller) setLoading(false);
    }
  }

  return (
    <div className="el-card" style={{ marginBottom: 16 }} data-testid="rental-decision-panel">
      <h3 style={{ marginTop: 0, marginBottom: 4 }}>Rental Decision</h3>
      <div style={{ fontSize: 13, color: '#57606a', marginBottom: 12 }}>
        Equipment coverage only — driver, site and commercial readiness are not assessed in P01.
        Owned fleet only. Advisory preview: the dates are used for this check and nothing is saved.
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
          {loading ? 'Checking…' : 'Check owned fleet'}
        </button>
      </div>
      <div style={{ fontSize: 12, color: '#6b7785', marginBottom: 12 }}>
        Both days are included; the unit is free again the day after the last rental day. Without dates the check cannot
        confirm availability; the quotation's "Valid Until" date is never used as a rental period.
      </div>

      {inputError && <div className="el-error">{inputError}</div>}
      {failure && (
        <div className="el-error" role="alert">
          {failure.text}
          {failure.reference && <div style={{ fontSize: 11, color: '#6b7785', marginTop: 4 }}>Reference: {failure.reference}</div>}
        </div>
      )}
      {result && <AssessmentView result={result} />}
    </div>
  );
}

// P02: one title per plan type (the full side-by-side comparison comes in EL-W02-05).
const PLAN_TITLE: Record<string, string> = {
  owned: 'OWNED FLEET',
  mixed: 'COMBINED (OWNED + OTHER SOURCES)',
  investor_owned: 'INVESTOR-OWNED',
  supplier_sub_rental: 'SUPPLIER SUB-RENTAL',
};

function AssessmentView({ result }: { result: AssessmentResult }) {
  const refNo = new Map(result.evidence.map((e, i) => [e.evidenceId, i + 1]));
  const refs = (ids: string[]) =>
    ids.filter((id) => refNo.has(id)).map((id) => (
      <sup key={id} style={{ marginLeft: 2, color: '#0969da' }}>[{refNo.get(id)}]</sup>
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

      {result.plans.map((p) => {
        const s = STATE_STYLE[p.state] ?? STATE_STYLE.insufficient_evidence;
        return (
          <div key={p.planKey} style={{ marginTop: 12 }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
              <span style={{ fontSize: 12, fontWeight: 600, color: '#6b7785' }}>{PLAN_TITLE[p.planType] ?? 'PLAN'}</span>
              <span data-testid="rental-decision-state"
                style={{ background: s.bg, color: s.color, borderRadius: 4, padding: '2px 8px', fontSize: 12, fontWeight: 600 }}>
                {s.label}
              </span>
            </div>
            {p.coverage.length > 0 && (
              <table className="el-table" style={{ marginTop: 8 }}>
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
            )}
            <ReasonList title="WHY" reasons={p.reasons} refs={refs} />
          </div>
        );
      })}

      <ReasonList title="LIMITATIONS" reasons={otherLimitations} refs={refs} />

      {result.economics.state !== 'unavailable' && (
        <div data-testid="rental-decision-costs">
          <div style={{ fontSize: 12, fontWeight: 600, color: '#6b7785', margin: '12px 0 4px' }}>KNOWN COSTS (NOT A RANKING)</div>
          {result.economics.knownCosts.length === 0
            ? <div style={{ fontSize: 13 }}>No verified cost amount for any plan.</div>
            : (
              <ul style={{ margin: 0, paddingLeft: 18, fontSize: 13 }}>
                {result.economics.knownCosts.map((k) => (
                  <li key={k.planKey}>
                    {PLAN_TITLE[result.plans.find((p) => p.planKey === k.planKey)?.planType ?? ''] ?? k.planKey}:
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

function EvidenceItem({ e }: { e: PublicEvidence }) {
  const kind = e.kind === 'observed' ? '' : ` (${e.kind.replace('_', ' ')})`;
  return (
    <li style={{ marginBottom: 2 }}>
      {e.href && SAFE_HREF.test(e.href)
        ? <Link to={e.href} style={{ color: '#0969da', textDecoration: 'none' }}>{e.label}</Link>
        : <span>{e.label}</span>}
      <span style={{ color: '#6b7785' }}>{kind}</span>
    </li>
  );
}
