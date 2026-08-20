import { apiFetch } from '@/lib/api/client';
import type {
  AuthResponse,
  BusinessProfileResponse,
  LoginRequest,
  RegisterRequest,
  UpdateDmAutoReplySettingsRequest,
  UpdatePreferredLanguageRequest,
} from '@/types/api';

export function register(request: RegisterRequest): Promise<AuthResponse> {
  return apiFetch<AuthResponse>('/api/auth/register', { method: 'POST', body: request });
}

export function login(request: LoginRequest): Promise<AuthResponse> {
  return apiFetch<AuthResponse>('/api/auth/login', { method: 'POST', body: request });
}

export function me(): Promise<BusinessProfileResponse> {
  return apiFetch<BusinessProfileResponse>('/api/auth/me');
}

export function updatePreferences(request: UpdatePreferredLanguageRequest): Promise<BusinessProfileResponse> {
  return apiFetch<BusinessProfileResponse>('/api/auth/preferences', { method: 'PATCH', body: request });
}

export function updateDmAutoReplySettings(
  request: UpdateDmAutoReplySettingsRequest,
): Promise<BusinessProfileResponse> {
  return apiFetch<BusinessProfileResponse>('/api/auth/dm-auto-reply', { method: 'PATCH', body: request });
}
