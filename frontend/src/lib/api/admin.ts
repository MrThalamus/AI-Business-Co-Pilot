import { apiFetch } from '@/lib/api/client';
import type {
  AdminBusinessDetailResponse,
  AdminBusinessSummaryResponse,
  AdminPlatformStatsResponse,
  PagedResult,
  SetPlanTierRequest,
} from '@/types/api';

const BASE = '/api/admin';

export function getStats(): Promise<AdminPlatformStatsResponse> {
  return apiFetch<AdminPlatformStatsResponse>(`${BASE}/stats`);
}

export function listBusinesses(params: {
  page?: number;
  pageSize?: number;
} = {}): Promise<PagedResult<AdminBusinessSummaryResponse>> {
  return apiFetch<PagedResult<AdminBusinessSummaryResponse>>(`${BASE}/businesses`, { query: params });
}

export function getBusiness(id: string): Promise<AdminBusinessDetailResponse> {
  return apiFetch<AdminBusinessDetailResponse>(`${BASE}/businesses/${id}`);
}

/** Stage 0 of billing — grants or revokes Pro by hand, after verifying payment out of band. */
export function setPlanTier(id: string, request: SetPlanTierRequest): Promise<AdminBusinessDetailResponse> {
  return apiFetch<AdminBusinessDetailResponse>(`${BASE}/businesses/${id}/plan`, {
    method: 'PATCH',
    body: request,
  });
}
