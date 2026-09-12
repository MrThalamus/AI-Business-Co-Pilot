import { apiFetch } from '@/lib/api/client';
import type {
  AuthResponse,
  BusinessProfileResponse,
  GoogleSignInRequest,
  LoginRequest,
  RegisterRequest,
  ResendVerificationEmailRequest,
  ResendVerificationEmailResponse,
  UpdateDmAutoReplySettingsRequest,
  UpdatePreferredLanguageRequest,
  VerifyEmailRequest,
  VerifyEmailResponse,
} from '@/types/api';

export function register(request: RegisterRequest): Promise<AuthResponse> {
  return apiFetch<AuthResponse>('/api/auth/register', { method: 'POST', body: request });
}

export function login(request: LoginRequest): Promise<AuthResponse> {
  return apiFetch<AuthResponse>('/api/auth/login', { method: 'POST', body: request });
}

/** Signs in (or signs up, on first use) with the ID token Google Identity Services returned. */
export function googleSignIn(request: GoogleSignInRequest): Promise<AuthResponse> {
  return apiFetch<AuthResponse>('/api/auth/google', { method: 'POST', body: request });
}

/** Consumes the token from a verification email's link. */
export function verifyEmail(request: VerifyEmailRequest): Promise<VerifyEmailResponse> {
  return apiFetch<VerifyEmailResponse>('/api/auth/verify-email', { method: 'POST', body: request });
}

/** Asks for a fresh verification link. Always resolves — see the backend's own doc for why. */
export function resendVerificationEmail(
  request: ResendVerificationEmailRequest,
): Promise<ResendVerificationEmailResponse> {
  return apiFetch<ResendVerificationEmailResponse>('/api/auth/resend-verification', {
    method: 'POST',
    body: request,
  });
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
