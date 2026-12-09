// P04 — Order performance: API call. Uses the existing EasyLift apiClient (same base URL and sign-in token).
// The server decides everything (feature flag, permissions, scope, stamp); this file only sends and reads.
import axios from 'axios';
import { apiClient } from '../../api/apiClient';
import type { Problem } from './intelligenceTypes';
import type { OrderPerformanceRequest, OrderPerformanceResult } from './orderPerformanceTypes';

export type OrderPerformanceResponse =
  | { ok: true; result: OrderPerformanceResult }
  | { ok: false; status: number; problem: Problem | null };

export async function previewOrderPerformance(
  orderId: string,
  expectedStamp: string | null,
  signal?: AbortSignal,
): Promise<OrderPerformanceResponse> {
  const body: OrderPerformanceRequest = { kind: 'order_performance_request', schemaVersion: '1.0', expectedStamp };
  try {
    const res = await apiClient.post<OrderPerformanceResult>(
      `/intelligence/v1/rental-orders/${encodeURIComponent(orderId)}/performance:preview`,
      body,
      { signal },
    );
    if (res.data?.kind !== 'order_performance_result') return { ok: false, status: 502, problem: null };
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
