'use client';

import Link from 'next/link';
import { useSearchParams } from 'next/navigation';
import { Suspense, useEffect, useState } from 'react';
import { CircleAlert, MailCheck } from 'lucide-react';
import { ApiError } from '@/lib/api/client';
import * as authApi from '@/lib/api/auth';
import { useAuth } from '@/lib/auth/AuthProvider';

type Status = 'checking' | 'success' | 'error';

// useSearchParams needs a Suspense boundary above it during static generation — this wrapper is
// that boundary; the fallback matches the "checking" card below closely enough that the swap is
// not noticeable.
export default function VerifyEmail() {
  return (
    <Suspense fallback={<VerifyEmailCard status="checking" email={null} error={null} business={null} />}>
      <VerifyEmailContent />
    </Suspense>
  );
}

function VerifyEmailContent() {
  const searchParams = useSearchParams();
  const token = searchParams.get('token');
  const { business, refreshBusiness } = useAuth();

  const [status, setStatus] = useState<Status>(token ? 'checking' : 'error');
  const [email, setEmail] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(
    token ? null : 'This link is missing its verification code.',
  );

  useEffect(() => {
    // No token: the state above already reflects that on the very first render — nothing for
    // this effect to do.
    if (!token) {
      return;
    }

    authApi
      .verifyEmail({ token })
      .then((result) => {
        setEmail(result.email);
        setStatus('success');

        // If this link happens to be opened in the same browser that is already signed in,
        // refresh its cached profile so the "verify your email" reminder disappears immediately
        // instead of waiting for the next full page load.
        if (business) {
          void refreshBusiness();
        }
      })
      .catch((err) => {
        setStatus('error');
        setError(
          err instanceof ApiError
            ? err.message
            : 'Could not verify this email right now. Try again.',
        );
      });
    // Only ever re-run if the token itself changes — refreshBusiness/business would otherwise
    // re-fire this on every auth state change.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [token]);

  return (
    <VerifyEmailCard status={status} email={email} error={error} business={business} />
  );
}

function VerifyEmailCard({
  status,
  email,
  error,
  business,
}: {
  status: Status;
  email: string | null;
  error: string | null;
  business: unknown;
}) {
  return (
    <div className="w-full max-w-[29rem]">
      <div className="sp-card p-7 text-center sm:p-9">
        <span
          aria-hidden="true"
          className={`sp-tile mx-auto grid size-14 place-items-center rounded-2xl ${status === 'error' ? 'hue-rose' : 'hue-green'}`}
        >
          {status === 'error' ? (
            <CircleAlert className="size-6" strokeWidth={1.7} />
          ) : (
            <MailCheck className="size-6" strokeWidth={1.7} />
          )}
        </span>

        {status === 'checking' && (
          <>
            <h1 className="sp-display mt-5 text-[27px] leading-tight font-semibold text-ink">
              Verifying your email…
            </h1>
            <p className="mt-3 text-[15px] leading-relaxed text-ink/70">One moment.</p>
          </>
        )}

        {status === 'success' && (
          <>
            <h1 className="sp-display mt-5 text-[27px] leading-tight font-semibold text-ink">
              Email verified
            </h1>
            <p className="mt-3 text-[15px] leading-relaxed text-ink/70">
              {email ? `${email} is now confirmed.` : 'Your email is now confirmed.'}
            </p>
            <Link
              href={business ? '/overview' : '/login'}
              className="sp-cta mt-7 inline-flex w-full items-center justify-center gap-2 rounded-xl px-5 py-3.5 text-[15.5px] font-semibold text-canvas motion-safe:hover:-translate-y-0.5"
            >
              {business ? 'Go to your dashboard' : 'Sign in'}
            </Link>
          </>
        )}

        {status === 'error' && (
          <>
            <h1 className="sp-display mt-5 text-[27px] leading-tight font-semibold text-ink">
              This link no longer works
            </h1>
            <p className="sp-notice mt-4 text-left">
              <CircleAlert aria-hidden="true" className="mt-px size-4 shrink-0 text-over" />
              {error}
            </p>
            <p className="mt-5 text-[13.5px] leading-relaxed text-ink/70">
              Verification links expire after a while, and each one only works once. Ask for a new
              one from your account, or sign in below.
            </p>
            <Link
              href="/login"
              className="sp-cta-ghost mt-6 inline-flex w-full items-center justify-center rounded-xl px-5 py-3.5 text-[15.5px] font-semibold text-ink motion-safe:hover:-translate-y-0.5"
            >
              Back to sign in
            </Link>
          </>
        )}
      </div>
    </div>
  );
}
