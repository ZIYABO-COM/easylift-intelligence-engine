// P05 — Order extension: public contract types (contracts/order-extension-v1, order_extension_request / _result).
// Read-only: nothing here is saved. The proposed day is a transient scenario.
import type { DateWindow } from './intelligenceTypes';
import type { OrderMoney } from './orderPerformanceTypes';

export type ExtensionState = 'no_conflict_found' | 'conflict_confirmed' | 'conditional' | 'not_assessable';
export type HoldClass = 'confirmed' | 'provisional' | 'release_unverified';

export interface OrderExtensionRequest {
  kind: 'order_extension_request';
  schemaVersion: '1.0';
  expectedStamp?: string | null;
  proposedLastDay: string;
}

export interface ExtensionUnit { unitId: string; code: string; ownership: 'owned' | 'investor' | 'supplier'; href: string | null; }
export interface OrderReference { orderId: string; orderNumber: string; href: string; }

export interface ExtensionHold {
  overlap: DateWindow;
  days: number;
  holdClass: HoldClass;
  commitmentKind: 'rental_order' | 'mobilization';
  reference: OrderReference | null;
  evidenceId: string;
}

export interface ExtensionLine {
  lineId: string;
  label: string;
  unit: ExtensionUnit | null;
  state: ExtensionState;
  reasons: string[];
  conditions: string[];
  conflicts: ExtensionHold[];
  otherHolds: ExtensionHold[];
  adjacentCommitment: boolean;
  lastFreeDay: string | null;
  nextCheck: string;
  evidenceIds: string[];
}

export interface ShortenedExtension { proposedLastDay: string; additionalDays: number; state: 'conditional'; conditions: string[]; evidenceIds: string[]; }
export interface ReplacementCandidate { unitId: string; code: string; href: string | null; state: 'conditional'; conditions: string[]; evidenceId: string; }
export interface Replacement { lineId: string; swapWindow: DateWindow; candidates: ReplacementCandidate[]; noneFound: boolean; }

export interface StateCounts {
  not_assessable: number; period_open: number; reconciliation_required: number; covered_confirmed: number;
  covered_alternate: number; pending_draft: number; verified_gap: number;
}

export interface ExtensionHistory {
  availability: 'shown' | 'not_in_scope' | 'unavailable';
  basis: 'current_term_only';
  window: DateWindow | null;
  billingCounts: StateCounts | null;
  collectionsTotals: { invoiced: OrderMoney; paid: OrderMoney; creditsApplied: OrderMoney } | null;
  knownCosts: OrderMoney | null;
  missingCostComponents: string[] | null;
  p04Limitations: string[] | null;
}

export interface ExtensionEvidence { id: string; kind: string; observedAt: string; href: string | null; }

export interface OrderExtensionResult {
  kind: 'order_extension_result';
  schemaVersion: '1.0';
  ruleVersion: 'EL-EXT-1.0';
  correlationId: string;
  order: {
    orderId: string; orderNumber: string; stamp: string; assessedAt: string; timezone: 'Asia/Dubai';
    termsBasis: 'current_known_terms'; currentLastDay: string | null;
    currentLastDaySource: 'rental_end_date' | 'planned_return_date' | null;
    proposedLastDay: string; additionalWindow: DateWindow | null; scenario: 'proposed_extension_not_saved';
  };
  outcome: ExtensionState;
  outcomeReasons: string[];
  lines: ExtensionLine[];
  alternatives: {
    shortenedExtension: ShortenedExtension | null;
    shortenedNotOfferedReason: 'no_confirmed_conflict' | 'conflict_starts_on_first_additional_day' | null;
    replacements: Replacement[];
    ranking: 'not_ranked';
  };
  history: ExtensionHistory;
  limitations: string[];
  evidence: ExtensionEvidence[];
}
