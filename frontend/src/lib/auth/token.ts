import type { BusinessProfileResponse } from '@/types/api';

const STORAGE_KEY = 'dordam.auth';

export interface StoredAuth {
  accessToken: string;
  business: BusinessProfileResponse;
}

type Listener = () => void;

// A minimal external store so AuthProvider can read this with useSyncExternalStore instead of
// useEffect+setState — the latter trips react-hooks/set-state-in-effect (cascading-render lint
// rule) for what is otherwise the textbook "hydrate from a browser-only API safely" case.
let listeners: Listener[] = [];

function notify(): void {
  for (const listener of listeners) {
    listener();
  }
}

export function subscribeAuth(listener: Listener): () => void {
  listeners.push(listener);
  return () => {
    listeners = listeners.filter((l) => l !== listener);
  };
}

// useSyncExternalStore requires getSnapshot to return a referentially STABLE value when nothing
// has changed — readStoredAuth() used to JSON.parse() a fresh object on every call, so React saw
// a "new" value on every render and looped forever ("Maximum update depth exceeded"). This cache
// is populated once (lazily, on first read) and only ever replaced by writeStoredAuth, so repeat
// calls in between return the exact same object reference.
let cache: StoredAuth | null | undefined;

function loadFromStorage(): StoredAuth | null {
  if (typeof window === 'undefined') {
    return null;
  }

  const raw = window.localStorage.getItem(STORAGE_KEY);

  if (!raw) {
    return null;
  }

  try {
    return JSON.parse(raw) as StoredAuth;
  } catch {
    return null;
  }
}

// JWT is bearer-only from this backend (no httpOnly cookie), so localStorage is the pragmatic
// choice for a client-rendered SPA-style dashboard — see the frontend build plan's auth section
// for the trade-off this accepts (no protection from XSS reading the token).
export function readStoredAuth(): StoredAuth | null {
  if (cache === undefined) {
    cache = loadFromStorage();
  }

  return cache;
}

export function writeStoredAuth(auth: StoredAuth | null): void {
  if (typeof window === 'undefined') {
    return;
  }

  if (auth) {
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(auth));
  } else {
    window.localStorage.removeItem(STORAGE_KEY);
  }

  cache = auth;
  notify();
}
