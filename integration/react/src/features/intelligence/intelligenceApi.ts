// P01 — Rental Decision: API call. Uses the existing EasyLift apiClient (same base URL and sign-in token).
// The server decides everything (feature flag, permissions, revision); this file only sends and reads.
import axios from 'axios';
import { apiClient } from '../../api/apiClient';
import type { AssessmentRequest, AssessmentResult, DateWindow, Problem } from './intelligenceTypes';

export type PreviewResponse =
  | { ok: true; result: AssessmentResult }
  | { ok: false; status: number; problem: Problem | null };

export async function previewQuotationAssessment(
  quotationId: string,
  expectedRevision: number,
  scenario: DateWindow | null,
  signal?: AbortSignal,
): Promise<PreviewResponse> {
  const body: AssessmentRequest = {
    kind: 'quotation_assessment_request',
    schemaVersion: '1.0',
    expectedRevision,
    ...(scenario ? { scenario } : {}),
  };
  try {
    const res = await apiClient.post<AssessmentResult>(
      `/intelligence/v1/quotations/${encodeURIComponent(quotationId)}/assessments:preview`,
      body,
      { signal },
    );
    if (res.data?.kind !== 'assessment_result') return { ok: false, status: 502, problem: null };
    return { ok: true, result: res.data };
  } catch (err) {
    if (axios.isCancel(err)) throw err;
    if (axios.isAxiosError(err) && err.response) {
      const data = err.response.data as Partial<Problem> | undefined;
      const problem = data && data.kind === 'problem' && typeof data.code === 'string' ? (data as Problem) : null;
      return { ok: false, status: err.response.status, problem };
    }
    return { ok: false, status: 0, problem: null };   // network error: the API could not be reached
  }
}
