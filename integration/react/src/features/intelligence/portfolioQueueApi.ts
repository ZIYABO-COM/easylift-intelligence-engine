// P06 — Portfolio review queue: API call. Uses the existing EasyLift apiClient (same base URL and sign-in token).
// The server decides everything (feature flag, permissions, scope, filters, paging); this file only sends and reads.
import axios from 'axios';
import { apiClient } from '../../api/apiClient';
import type { Problem } from './intelligenceTypes';
import type { PortfolioQueueRequest, PortfolioQueueResult, QueueFilters } from './portfolioQueueTypes';

export type PortfolioQueueResponse =
  | { ok: true; result: PortfolioQueueResult }
  | { ok: false; status: number; problem: Problem | null };

export async function queryPortfolioQueue(
  filters: QueueFilters,
  pageSize: number,
  pageToken: string | null,
  signal?: AbortSignal,
): Promise<PortfolioQueueResponse> {
  const body: PortfolioQueueRequest = { kind: 'portfolio_queue_request', schemaVersion: '1.0', filters, pageSize, pageToken };
  try {
    const res = await apiClient.post<PortfolioQueueResult>('/intelligence/v1/portfolio-queue:query', body, { signal });
    if (res.data?.kind !== 'portfolio_queue_result') return { ok: false, status: 502, problem: null };
    return { ok: true, result: res.data };
  } catch (err) {
    if (axios.isCancel(err)) throw err;
    if (axios.isAxiosError(err) && err.response) {
      const data = err.response.data as Partial<Problem> | undefined;
      const problem = data && data.kind === 'problem' && typeof data.code === 'string' ? (data as Problem) : null;
      return { ok: false, status: err.response.status, problem };
    }
    return { ok: false, status: 0, problem: null };
  }
}
