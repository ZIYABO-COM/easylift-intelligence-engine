// P06 — Portfolio review queue: public contract types (contracts/portfolio-queue-v1, portfolio_queue_request / _result).
// Read-only: nothing here is saved; the queue assigns no work and starts no ERP action.

export type AnchorType = 'quotation' | 'rental_order';
export type ReviewerFunction = 'sales' | 'operations' | 'procurement' | 'finance' | 'commercial_review';
export type DecisionDateBasis = 'service_window_start' | 'valid_until' | 'earliest_actionable_period' | 'none';
export type CompletenessState = 'complete' | 'partial' | 'no_sources_in_scope';

export interface QueueFilters { anchorTypes: AnchorType[]; reviewerFunctions: ReviewerFunction[]; }

export interface PortfolioQueueRequest {
  kind: 'portfolio_queue_request';
  schemaVersion: '1.0';
  filters: QueueFilters;
  pageSize: number;
  pageToken: string | null;
}

export interface QueueFinding {
  source: 'quotation_assessment' | 'order_performance';
  code: string;
  nextCheck: string;
  reviewerFunction: ReviewerFunction;
}

export interface QueueAnchor {
  type: AnchorType;
  number: string;
  revision: number | null;
  status: string;
  link: string;
}

export interface QueueGroup {
  position: number;
  anchor: QueueAnchor;
  decisionDate: string | null;
  decisionDateBasis: DecisionDateBasis;
  findings: QueueFinding[];
}

export interface QueueCounts {
  basis: 'assessed_candidate_set';
  groups: number;
  findings: number;
  byReviewerFunction: Record<ReviewerFunction, number>;
}

export interface QueueCompleteness {
  state: CompletenessState;
  candidatesAssessed: number;
  notAssessed: number;
  boundReached: boolean;
  sourcesNotInScope: AnchorType[];
}

export interface PortfolioQueueResult {
  kind: 'portfolio_queue_result';
  schemaVersion: '1.0';
  ruleVersion: 'EL-QUEUE-1.0';
  correlationId: string;
  assessedAt: string;
  assessmentDate: string;
  timezone: 'Asia/Dubai';
  filters: QueueFilters;
  groups: QueueGroup[];
  counts: QueueCounts;
  completeness: QueueCompleteness;
  page: { pageSize: number; returned: number; nextPageToken: string | null };
  limitations: string[];
}
