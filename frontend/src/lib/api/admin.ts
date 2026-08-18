import { apiFetch } from '@/lib/api/client';
import type {
  AdminBusinessDetailResponse,
  AdminBusinessSummaryResponse,
  AdminPlatformStatsResponse,
  PagedResult,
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
