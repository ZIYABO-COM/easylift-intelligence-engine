// P07 EL-W07-02 — contextual insight entry point (lightbulb) and side drawer.
// Presentation only: it hosts the existing, accepted P01 / P02 / P04 / P05 panels unchanged. It loads nothing by itself,
// shows no colour, badge or count (so it reveals nothing about the record), and is not rendered at all when the
// feature switch is off or the user has none of the relevant permissions (P07-VA-01, VA-04, VA-05).
import { useEffect, useRef, useState, type ReactNode } from 'react';

interface Props {
  /** Shown to screen readers and as the drawer title, e.g. "Insights for this quotation". */
  title: string;
  /** Feature switch AND at least one permission for the panels inside; false -> nothing is rendered. */
  visible: boolean;
  /** Identity of the current record (id + revision). A change closes the drawer and clears earlier results (VA-07). */
  contextKey: string;
  children: ReactNode;
}

export function InsightBulb({ title, visible, contextKey, children }: Props) {
  const [open, setOpen] = useState(false);
  const [mounted, setMounted] = useState(false);      // panels mount on first open only, then keep their state
  const buttonRef = useRef<HTMLButtonElement>(null);
  const headingRef = useRef<HTMLHeadingElement>(null);

  // A different record or revision: close and drop the panels, so no earlier result can look current.
  useEffect(() => { setOpen(false); setMounted(false); }, [contextKey]);

  useEffect(() => {
    if (!open) return;
    headingRef.current?.focus();
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') close(); };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [open]);

  if (!visible) return null;

  function toggle() {
    if (open) { close(); return; }
    setMounted(true);
    setOpen(true);
  }

  function close() {
    setOpen(false);
    buttonRef.current?.focus();
  }

  return (
    <>
      <button
        ref={buttonRef}
        type="button"
        className="el-btn"
        onClick={toggle}
        aria-label={title}
        aria-expanded={open}
        aria-controls="el-insight-drawer"
        title="Insights"
        data-testid="insight-bulb"
        style={{ background: '#ffffff', color: '#24292f', border: '1px solid #d0d7de', display: 'inline-flex', alignItems: 'center', gap: 6 }}
      >
        <BulbIcon />
        <span>Insights</span>
      </button>

      {mounted && (
        <aside
          id="el-insight-drawer"
          role="complementary"
          aria-label={title}
          data-testid="insight-drawer"
          hidden={!open}
          style={{
            position: 'fixed', top: 0, right: 0, bottom: 0, width: 'min(560px, 100vw)', zIndex: 1000,
            background: '#f6f8fa', borderLeft: '1px solid #d0d7de', boxShadow: '-4px 0 16px rgba(0,0,0,0.12)',
            display: open ? 'flex' : 'none', flexDirection: 'column',
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 8,
                        padding: '12px 16px', borderBottom: '1px solid #d0d7de', background: '#ffffff' }}>
            <h3 ref={headingRef} tabIndex={-1} style={{ margin: 0, fontSize: 16, display: 'flex', alignItems: 'center', gap: 8, outline: 'none' }}>
              <BulbIcon /> {title}
            </h3>
            <button type="button" className="el-btn" onClick={close} aria-label="Close insights"
                    style={{ background: '#57606a' }} data-testid="insight-close">Close</button>
          </div>
          <div style={{ padding: 16, overflowY: 'auto', flex: 1 }}>
            <div style={{ fontSize: 12, color: '#57606a', marginBottom: 12 }}>
              Advisory and read-only: nothing is saved and nothing changes in EasyLift. Act on the record in its normal screens.
            </div>
            {children}
          </div>
        </aside>
      )}
    </>
  );
}

/** Neutral outline lightbulb (no colour state). */
function BulbIcon() {
  return (
    <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
         strokeLinecap="round" strokeLinejoin="round" aria-hidden="true" focusable="false">
      <path d="M9 18h6" />
      <path d="M10 22h4" />
      <path d="M12 2a7 7 0 0 0-4 12.7c.6.5 1 1.3 1 2.1V18h6v-1.2c0-.8.4-1.6 1-2.1A7 7 0 0 0 12 2z" />
    </svg>
  );
}

export default InsightBulb;
