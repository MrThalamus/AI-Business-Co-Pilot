import { apiFetch } from '@/lib/api/client';
import type { UsageSummaryResponse } from '@/types/api';

export function getSummary(): Promise<UsageSummaryResponse> {
  return apiFetch<UsageSummaryResponse>('/api/usage/summary');
}
