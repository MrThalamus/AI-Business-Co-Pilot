import { apiFetch, apiFetchBlob } from '@/lib/api/client';
import type {
  ApprovePostRequest,
  GenerateCaptionRequest,
  PagedResult,
  PostResponse,
  PostStatus,
  RejectPostRequest,
  SetCommentAutoReplyRequest,
} from '@/types/api';

const BASE = '/api/posts';

export function listPosts(params: {
  page?: number;
  pageSize?: number;
  status?: PostStatus;
}): Promise<PagedResult<PostResponse>> {
  return apiFetch<PagedResult<PostResponse>>(BASE, { query: params });
}

export function getPost(id: string): Promise<PostResponse> {
  return apiFetch<PostResponse>(`${BASE}/${id}`);
}

export function uploadPost(photo: File, productId?: string): Promise<PostResponse> {
  const form = new FormData();
  form.set('photo', photo);

  if (productId) {
    form.set('productId', productId);
  }

  return apiFetch<PostResponse>(BASE, { method: 'POST', body: form });
}

export function getPostImage(id: string, variant: 'raw' | 'refined' = 'refined'): Promise<Blob> {
  return apiFetchBlob(`${BASE}/${id}/image`, { query: { variant } });
}

export function generateCaption(id: string, request: GenerateCaptionRequest = {}): Promise<PostResponse> {
  return apiFetch<PostResponse>(`${BASE}/${id}/generate`, { method: 'POST', body: request });
}

export function approvePost(id: string, request: ApprovePostRequest = {}): Promise<PostResponse> {
  return apiFetch<PostResponse>(`${BASE}/${id}/approve`, { method: 'POST', body: request });
}

export function rejectPost(id: string, request: RejectPostRequest = {}): Promise<PostResponse> {
  return apiFetch<PostResponse>(`${BASE}/${id}/reject`, { method: 'POST', body: request });
}

export function publishPost(id: string): Promise<PostResponse> {
  return apiFetch<PostResponse>(`${BASE}/${id}/publish`, { method: 'POST' });
}

export function deletePost(id: string): Promise<void> {
  return apiFetch<void>(`${BASE}/${id}`, { method: 'DELETE' });
}

export function setCommentAutoReply(id: string, request: SetCommentAutoReplyRequest): Promise<PostResponse> {
  return apiFetch<PostResponse>(`${BASE}/${id}/comment-auto-reply`, { method: 'PATCH', body: request });
}
