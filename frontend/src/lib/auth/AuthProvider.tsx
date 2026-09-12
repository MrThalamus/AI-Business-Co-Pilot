'use client';

import { createContext, useCallback, useContext, useSyncExternalStore } from 'react';
import * as authApi from '@/lib/api/auth';
import { readStoredAuth, subscribeAuth, writeStoredAuth } from '@/lib/auth/token';
import type { BusinessProfileResponse, LoginRequest, RegisterRequest } from '@/types/api';

interface AuthContextValue {
  business: BusinessProfileResponse | null;
  login: (request: LoginRequest) => Promise<void>;
  register: (request: RegisterRequest) => Promise<void>;
  loginWithGoogle: (idToken: string) => Promise<void>;
  logout: () => void;
  refreshBusiness: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | undefined>(undefined);

function getClientSnapshot(): BusinessProfileResponse | null {
  return readStoredAuth()?.business ?? null;
}

function getServerSnapshot(): BusinessProfileResponse | null {
  return null;
}

export function AuthProvider({ children }: { children: React.ReactNode }) {
  // useSyncExternalStore (not useEffect+setState) so localStorage reads and cross-tab/cross-call
  // updates flow through React's render cycle safely — see token.ts's subscribeAuth comment.
  const business = useSyncExternalStore(subscribeAuth, getClientSnapshot, getServerSnapshot);

  const login = useCallback(async (request: LoginRequest) => {
    const result = await authApi.login(request);
    writeStoredAuth({ accessToken: result.accessToken, business: result.business });
  }, []);

  const register = useCallback(async (request: RegisterRequest) => {
    const result = await authApi.register(request);
    writeStoredAuth({ accessToken: result.accessToken, business: result.business });
  }, []);

  const loginWithGoogle = useCallback(async (idToken: string) => {
    const result = await authApi.googleSignIn({ idToken });
    writeStoredAuth({ accessToken: result.accessToken, business: result.business });
  }, []);

  const logout = useCallback(() => {
    writeStoredAuth(null);
  }, []);

  const refreshBusiness = useCallback(async () => {
    const profile = await authApi.me();
    const current = readStoredAuth();

    if (current) {
      writeStoredAuth({ ...current, business: profile });
    }
  }, []);

  return (
    <AuthContext.Provider value={{ business, login, register, loginWithGoogle, logout, refreshBusiness }}>
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);

  if (!context) {
    throw new Error('useAuth must be used within an AuthProvider.');
  }

  return context;
}
