import { apiFetch } from '@/lib/api/client';
import type {
  CommentResponse,
  CommentStatus,
  PagedResult,
  PostCommentReplyRequest,
  ReclassifyCommentRequest,
} from '@/types/api';

const BASE = '/api/comments';

export function listComments(params: {
  page?: number;
  pageSize?: number;
  status?: CommentStatus;
  postId?: string;
}): Promise<PagedResult<CommentResponse>> {
  return apiFetch<PagedResult<CommentResponse>>(BASE, { query: params });
}

export function getComment(id: string): Promise<CommentResponse> {
  return apiFetch<CommentResponse>(`${BASE}/${id}`);
}

export function replyToComment(id: string, request: PostCommentReplyRequest): Promise<CommentResponse> {
  return apiFetch<CommentResponse>(`${BASE}/${id}/reply`, { method: 'POST', body: request });
}

export function reclassifyComment(id: string, request: ReclassifyCommentRequest = {}): Promise<CommentResponse> {
  return apiFetch<CommentResponse>(`${BASE}/${id}/reclassify`, { method: 'POST', body: request });
}

export function ignoreComment(id: string): Promise<CommentResponse> {
  return apiFetch<CommentResponse>(`${BASE}/${id}/ignore`, { method: 'POST' });
}
