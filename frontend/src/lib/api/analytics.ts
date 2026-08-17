import { apiFetch } from '@/lib/api/client';
import type { GrowthSummaryResponse, PagedResult, ProductGrowthResponse } from '@/types/api';

const BASE = '/api/analytics';

export function getSummary(): Promise<GrowthSummaryResponse> {
  return apiFetch<GrowthSummaryResponse>(`${BASE}/summary`);
}

export function listProductGrowth(params: {
  page?: number;
  pageSize?: number;
  staleOnly?: boolean;
}): Promise<PagedResult<ProductGrowthResponse>> {
  return apiFetch<PagedResult<ProductGrowthResponse>>(`${BASE}/products`, { query: params });
}

export function getProductGrowth(id: string): Promise<ProductGrowthResponse> {
  return apiFetch<ProductGrowthResponse>(`${BASE}/products/${id}`);
}
