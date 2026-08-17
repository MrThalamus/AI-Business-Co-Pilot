import { apiFetch } from '@/lib/api/client';
import type { NotifyResultResponse, PendingRestockResponse, WaitlistEntryResponse } from '@/types/api';

const BASE = '/api/restock';

export function getWaitlist(productId: string): Promise<WaitlistEntryResponse[]> {
  return apiFetch<WaitlistEntryResponse[]>(`${BASE}/products/${productId}/waitlist`);
}

export function getPending(): Promise<PendingRestockResponse[]> {
  return apiFetch<PendingRestockResponse[]>(`${BASE}/pending`);
}

export function notify(productId: string): Promise<NotifyResultResponse> {
  return apiFetch<NotifyResultResponse>(`${BASE}/products/${productId}/notify`, { method: 'POST' });
}
