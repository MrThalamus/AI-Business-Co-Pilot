'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useState } from 'react';
import { ArrowRight, CircleAlert } from 'lucide-react';
import { GoogleSignInButton } from '@/components/GoogleSignInButton';
import { ApiError } from '@/lib/api/client';
import { useAuth } from '@/lib/auth/AuthProvider';
import { readStoredAuth } from '@/lib/auth/token';

export default function Login() {
  const { login } = useAuth();
  const router = useRouter();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  function redirectAfterSignIn() {
    // Platform admins have no products/inbox/etc. of their own — send them straight to their own
    // control panel instead of the empty seller dashboard.
    const business = readStoredAuth()?.business;
    router.push(business?.role === 'Admin' ? '/admin' : '/overview');
  }

  async function handleSubmit(event: React.FormEvent) {
    event.preventDefault();
    setError(null);
    setIsSubmitting(true);

    try {
      await login({ email, password });
      redirectAfterSignIn();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Could not sign in. Try again.');
    } finally {
      setIsSubmitting(false);
    }
  }

  return (
    <div className="w-full max-w-[29rem]">
      <div className="sp-card p-7 sm:p-9">
        <span className="sp-eyebrow hue-blue">Sign in</span>
        <h1 className="sp-display mt-4 text-[31px] leading-tight font-semibold text-ink sm:text-[35px]">
          Welcome back
        </h1>
        <p className="mt-3 text-[15.5px] leading-relaxed text-ink/70">
          Your drafts are where you left them.
        </p>

        <form onSubmit={handleSubmit} className="mt-8">
          <div>
            <label htmlFor="email" className="sp-label">
              Email
            </label>
            <input
              id="email"
              className="sp-input"
              type="email"
              autoComplete="email"
              placeholder="you@example.com"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              required
            />
          </div>

          <div className="mt-5">
            <label htmlFor="password" className="sp-label">
              Password
            </label>
            <input
              id="password"
              className="sp-input"
              type="password"
              autoComplete="current-password"
              placeholder="••••••••"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              required
            />
          </div>

          {/* Announced rather than only shown: a submit that fails silently for
              a screen reader is a form that appears to do nothing at all. */}
          <div aria-live="polite">
            {error ? (
              <p className="sp-notice mt-4">
                <CircleAlert aria-hidden="true" className="mt-px size-4 shrink-0 text-over" />
                {error}
              </p>
            ) : null}
          </div>

          <button
            type="submit"
            className="sp-cta group mt-7 inline-flex w-full items-center justify-center gap-2 rounded-xl px-5 py-3.5 text-[15.5px] font-semibold text-canvas disabled:pointer-events-none disabled:opacity-60 motion-safe:hover:-translate-y-0.5"
            disabled={isSubmitting}
          >
            {isSubmitting ? 'Signing in…' : 'Sign in'}
            {isSubmitting ? null : (
              <ArrowRight
                aria-hidden="true"
                className="size-4 transition-transform motion-safe:group-hover:translate-x-0.5"
              />
            )}
          </button>
        </form>

        <div className="mt-6 flex items-center gap-3 text-[12.5px] text-ink/50">
          <span className="h-px flex-1 bg-rule" />
          or
          <span className="h-px flex-1 bg-rule" />
        </div>

        <div className="mt-5">
          <GoogleSignInButton onSuccess={redirectAfterSignIn} onError={setError} />
        </div>
      </div>

      <p className="mt-6 text-center text-[14.5px] text-ink/70">
        New seller?{' '}
        <Link href="/register" className="font-semibold text-primary-deep hover:underline">
          Create an account
        </Link>
      </p>
    </div>
  );
}
