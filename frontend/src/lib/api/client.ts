import { readStoredAuth, writeStoredAuth } from '@/lib/auth/token';
import type { ProblemDetails } from '@/types/api';

const DEV_API_URL = 'http://localhost:5112';

/**
 * The one place the backend's address is decided.
 *
 * NEXT_PUBLIC_* values are inlined at build time, not read at runtime, so an unset variable here
 * cannot be corrected by fixing the Vercel setting afterwards — the wrong URL is already compiled
 * into the bundle. Throwing therefore fails the build, which is the last moment the mistake is
 * still cheap. A production bundle that silently falls back to localhost instead would deploy
 * green and then fail for every visitor, with a browser console error that points at the user's
 * own machine rather than at the missing setting.
 */
function resolveApiUrl(): string {
  const configured = process.env.NEXT_PUBLIC_API_URL?.trim();

  if (configured) {
    // Trailing slash trimmed so this stays byte-identical to the origin the backend's CORS
    // list is built from — the Vercel and Railway dashboards both hand you a URL with one.
    return configured.replace(/\/+$/, '');
  }

  if (process.env.NODE_ENV === 'development') {
    return DEV_API_URL;
  }

  throw new Error(
    'NEXT_PUBLIC_API_URL is not set. Set it to the deployed backend origin (for example '
      + 'https://dordam-api.up.railway.app) in Vercel under Settings > Environment Variables, '
      + 'or in frontend/.env.local for a local production build. See frontend/.env.example.',
  );
}

const API_URL = resolveApiUrl();

export class ApiError extends Error {
  status: number;
  title?: string;

  constructor(status: number, detail: string, title?: string) {
    super(detail);
    this.name = 'ApiError';
    this.status = status;
    this.title = title;
  }
}

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE';
  body?: unknown;
  query?: Record<string, string | number | boolean | undefined | null>;

  // The three Facebook-connect calls need the OAuth binding cookie the backend sets.
  withCredentials?: boolean;
}

function buildUrl(path: string, query?: RequestOptions['query']): string {
  const url = new URL(path, API_URL);

  if (query) {
    for (const [key, value] of Object.entries(query)) {
      if (value !== undefined && value !== null && value !== '') {
        url.searchParams.set(key, String(value));
      }
    }
  }

  return url.toString();
}

async function handleErrorResponse(response: Response): Promise<never> {
  let detail = response.statusText || 'Request failed.';
  let title: string | undefined;

  try {
    const problem = (await response.json()) as ProblemDetails;
    detail = problem.detail ?? problem.title ?? detail;
    title = problem.title;
  } catch {
    // Body wasn't JSON — fall back to statusText already captured above.
  }

  if (response.status === 401) {
    writeStoredAuth(null);

    // A plain module, not a component — no useRouter() reachable here, and this needs to fire
    // from any fetch call site regardless of what's rendering, so a hard navigation is the
    // pragmatic option rather than threading a router instance through every API call.
    if (typeof window !== 'undefined' && window.location.pathname !== '/login') {
      // eslint-disable-next-line @next/next/no-location-assign-relative-destination
      window.location.href = '/login';
    }
  }

  throw new ApiError(response.status, detail, title);
}

/** JSON request/response — the shape almost every endpoint uses. */
export async function apiFetch<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const auth = readStoredAuth();
  const headers: Record<string, string> = {};

  if (auth?.accessToken) {
    headers.Authorization = `Bearer ${auth.accessToken}`;
  }

  let body: BodyInit | undefined;

  if (options.body instanceof FormData) {
    body = options.body;
    // Content-Type intentionally omitted — the browser sets the multipart boundary itself.
  } else if (options.body !== undefined) {
    headers['Content-Type'] = 'application/json';
    body = JSON.stringify(options.body);
  }

  const response = await fetch(buildUrl(path, options.query), {
    method: options.method ?? 'GET',
    headers,
    body,
    credentials: options.withCredentials ? 'include' : 'same-origin',
  });

  if (!response.ok) {
    await handleErrorResponse(response);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

/** Binary response — used for GET /api/posts/{id}/image. */
export async function apiFetchBlob(
  path: string,
  options: Omit<RequestOptions, 'body'> = {},
): Promise<Blob> {
  const auth = readStoredAuth();
  const headers: Record<string, string> = {};

  if (auth?.accessToken) {
    headers.Authorization = `Bearer ${auth.accessToken}`;
  }

  const response = await fetch(buildUrl(path, options.query), {
    method: options.method ?? 'GET',
    headers,
    credentials: options.withCredentials ? 'include' : 'same-origin',
  });

  if (!response.ok) {
    await handleErrorResponse(response);
  }

  return response.blob();
}
