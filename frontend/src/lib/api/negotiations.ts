import { apiFetch } from '@/lib/api/client';
import type {
  ApproveNegotiationRequest,
  NegotiationResponse,
  NegotiationStatus,
  PagedResult,
  RejectNegotiationRequest,
} from '@/types/api';

const BASE = '/api/negotiations';

export function listNegotiations(params: {
  page?: number;
  pageSize?: number;
  status?: NegotiationStatus;
}): Promise<PagedResult<NegotiationResponse>> {
  return apiFetch<PagedResult<NegotiationResponse>>(BASE, { query: params });
}

export function getNegotiation(id: string): Promise<NegotiationResponse> {
  return apiFetch<NegotiationResponse>(`${BASE}/${id}`);
}

export function approveNegotiation(id: string, request: ApproveNegotiationRequest = {}): Promise<NegotiationResponse> {
  return apiFetch<NegotiationResponse>(`${BASE}/${id}/approve`, { method: 'POST', body: request });
}

export function rejectNegotiation(id: string, request: RejectNegotiationRequest = {}): Promise<NegotiationResponse> {
  return apiFetch<NegotiationResponse>(`${BASE}/${id}/reject`, { method: 'POST', body: request });
}
