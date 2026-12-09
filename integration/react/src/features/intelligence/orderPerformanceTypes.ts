// P04 — Order performance: public contract types (contracts/order-performance-v1, order_performance_result and problem).
// Read-only: nothing here is saved.
import type { DateWindow, Problem } from './intelligenceTypes';

export type SegmentState =
  | 'not_assessable' | 'period_open' | 'reconciliation_required' | 'covered_confirmed'
  | 'covered_alternate' | 'pending_draft' | 'verified_gap';

export interface OrderMoney { amount: string; currency: string; taxBasis: 'exclusive' | 'inclusive'; }

export interface OrderPerformanceRequest {
  kind: 'order_performance_request';
  schemaVersion: '1.0';
  expectedStamp?: string | null;
  window?: DateWindow | null;
}

export interface OrderSegment {
  period: DateWindow;
  state: SegmentState;
  reasons: string[];
  nextCheck: string;
  evidenceIds: string[];
}

export interface OrderObligation {
  obligationId: string;
  label: string;
  unitId: string | null;
  unitRate: OrderMoney | null;
  segments: OrderSegment[];
}

export interface OrderEvidence { id: string; kind: string; observedAt: string; href: string | null; }

export interface OrderPerformanceResult {
  kind: 'order_performance_result';
  schemaVersion: '1.0';
  ruleVersion: string;
  correlationId: string;
  order: {
    orderId: string;
    orderNumber: string;
    stamp: string;
    assessedAt: string;
    window: DateWindow;
    windowSource: 'request' | 'order_period';
    timezone: 'Asia/Dubai';
    termsBasis: 'current_known_terms';
    rateBasis: string;
  };
  obligations: OrderObligation[];
  billingSummary: {
    counts: Record<SegmentState, number>;
    unlinkedInvoiceIds: string[];
    overlappingInvoiceIds: string[];
  };
  collections: { invoiceId: string; invoiced: OrderMoney; paid: OrderMoney; creditsApplied: OrderMoney }[] | null;
  costs: {
    knownAttributable: { evidenceId: string; amount: OrderMoney; status: string }[];
    missingComponents: { component: string; evidenceIds: string[] }[];
  } | null;
  limitations: string[];
  evidence: OrderEvidence[];
}

export type { Problem };
