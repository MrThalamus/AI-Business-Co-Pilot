import { apiFetch } from '@/lib/api/client';
import type {
  ConversationDetailResponse,
  ConversationResponse,
  ConversationStatus,
  GenerateDraftRequest,
  PagedResult,
  SendReplyRequest,
  SetCustomerNameRequest,
} from '@/types/api';

const BASE = '/api/inbox';

export function listConversations(params: {
  page?: number;
  pageSize?: number;
  status?: ConversationStatus;
  requiresAttention?: boolean;
}): Promise<PagedResult<ConversationResponse>> {
  return apiFetch<PagedResult<ConversationResponse>>(`${BASE}/conversations`, { query: params });
}

export function getConversation(id: string): Promise<ConversationDetailResponse> {
  return apiFetch<ConversationDetailResponse>(`${BASE}/conversations/${id}`);
}

export function draftReply(id: string, request: GenerateDraftRequest = {}): Promise<ConversationResponse> {
  return apiFetch<ConversationResponse>(`${BASE}/conversations/${id}/draft`, { method: 'POST', body: request });
}

export function sendReply(id: string, request: SendReplyRequest): Promise<ConversationResponse> {
  return apiFetch<ConversationResponse>(`${BASE}/conversations/${id}/reply`, {
    method: 'POST',
    body: request,
  });
}

export function closeConversation(id: string): Promise<ConversationResponse> {
  return apiFetch<ConversationResponse>(`${BASE}/conversations/${id}/close`, { method: 'POST' });
}

/** Permanent — removes the conversation and its messages. Distinct from closeConversation, which just hides it. */
export function deleteConversation(id: string): Promise<void> {
  return apiFetch<void>(`${BASE}/conversations/${id}`, { method: 'DELETE' });
}

export function setCustomerName(id: string, request: SetCustomerNameRequest): Promise<ConversationResponse> {
  return apiFetch<ConversationResponse>(`${BASE}/conversations/${id}/customer-name`, {
    method: 'PATCH',
    body: request,
  });
}
