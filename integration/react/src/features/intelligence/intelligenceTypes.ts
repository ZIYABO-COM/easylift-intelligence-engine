// P01 — Rental Decision (owned-fleet quotation preview): public contract v1 types.
// Mirrors contracts/v1/assessment-v1.schema.json (assessment_result and problem). Read-only: nothing here is saved.

export type PlanState = 'feasible' | 'conditional' | 'insufficient_evidence' | 'infeasible';
export type AssessmentState = 'assessed' | 'insufficient_evidence';
export type EvidenceKind = 'observed' | 'derived' | 'scenario_assumption' | 'missing' | 'stale' | 'unavailable';
export type ProblemCode =
  | 'invalid_request' | 'unauthenticated' | 'forbidden' | 'not_found'
  | 'revision_conflict' | 'throttled' | 'temporarily_unavailable';

export interface DateWindow { startDate: string; endDateExclusive: string; }
export interface Interval { startUtc: string; endUtcExclusive: string; }

export interface PublicReason { code: string; text: string; evidenceIds: string[]; }

export interface Coverage {
  requirementKey: string;
  interval: Interval;
  requiredUnits: number;
  verifiedUnits: number;
  conditionalUnits: number;
  evidenceIds: string[];
}

export interface PublicPlan {
  planKey: string;
  planType: string;
  state: PlanState;
  coverage: Coverage[];
  reasons: PublicReason[];
}

export interface PublicRequirement {
  requirementKey: string;
  label: string;
  requiredUnits: number | null;
  evidenceIds: string[];
}

export interface PublicEvidence {
  evidenceId: string;
  kind: EvidenceKind;
  observedAt: string | null;
  label: string;
  effectiveWindow?: Interval;
  href?: string;
}

export interface AssessmentResult {
  kind: 'assessment_result';
  schemaVersion: '1.0';
  correlationId: string;
  assessedAt: string;
  ruleVersion: string;
  quotationId: string;
  quotationRevision: number;
  assessmentState: AssessmentState;
  serviceWindow: { dates: DateWindow; timezone: string; basis: string } | null;
  requirements: PublicRequirement[];
  plans: PublicPlan[];
  economics: Economics;
  limitations: PublicReason[];
  nextAction: { code: string; planKey: string | null; text: string; evidenceIds: string[] } | null;
  evidence: PublicEvidence[];
  /** P02 (EL-W02-04): present only for callers allowed to see it; absent is NOT zero. */
  customerExposure?: CustomerExposure;
}

/** P02 (EL-W02-04): known-cost subtotal of one plan (verified amounts only). Not a ranking. */
export interface PlanCost { planKey: string; knownCost: Money; evidenceIds: string[]; }

export interface Economics {
  state: 'comparable' | 'insufficient_evidence' | 'unavailable';
  knownCosts: PlanCost[];
  limitations: PublicReason[];
}

/** Contract v1 money: decimal string (never a JS number, so nothing is rounded). */
export interface Money { amount: string; currency: string; taxBasis: 'exclusive' | 'inclusive'; }

export interface CustomerExposure {
  asOfUtc: string;
  currentOutstanding: Money;
  overdueOutstanding: Money;
  evidenceIds: string[];
}

export interface Problem {
  kind: 'problem';
  schemaVersion: '1.0';
  correlationId: string;
  code: ProblemCode;
  message: string;
}

export interface AssessmentRequest {
  kind: 'quotation_assessment_request';
  schemaVersion: '1.0';
  expectedRevision: number;
  scenario?: DateWindow;
}
