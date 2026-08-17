import { apiFetch } from '@/lib/api/client';
import type {
  ConnectUrlResponse,
  FacebookConnectionStatusResponse,
  FacebookPagesResponse,
} from '@/types/api';

const BASE = '/api/integrations/facebook';

export function getConnectionStatus(): Promise<FacebookConnectionStatusResponse> {
  return apiFetch<FacebookConnectionStatusResponse>(BASE);
}

/** Sets the OAuth binding cookie — the browser is navigated to the returned authorizationUrl. */
export function getConnectUrl(force = false): Promise<ConnectUrlResponse> {
  return apiFetch<ConnectUrlResponse>(`${BASE}/connect-url`, {
    method: 'POST',
    query: { force },
    withCredentials: true,
  });
}

export function listPages(): Promise<FacebookPagesResponse> {
  return apiFetch<FacebookPagesResponse>(`${BASE}/pages`, { withCredentials: true });
}

export function connectPage(pageId: string): Promise<FacebookConnectionStatusResponse> {
  return apiFetch<FacebookConnectionStatusResponse>(
    `${BASE}/pages/${encodeURIComponent(pageId)}/connect`,
    { method: 'POST', withCredentials: true },
  );
}

export function cancelPendingConnection(): Promise<void> {
  return apiFetch<void>(`${BASE}/cancel`, { method: 'POST' });
}

export function disconnect(): Promise<void> {
  return apiFetch<void>(BASE, { method: 'DELETE' });
}
