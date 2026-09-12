'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useState } from 'react';
import { ArrowRight, Check, CircleAlert } from 'lucide-react';
import { GoogleSignInButton } from '@/components/GoogleSignInButton';
import { ApiError } from '@/lib/api/client';
import { useAuth } from '@/lib/auth/AuthProvider';

// The same three promises the landing page's calls to action make, restated at
// the one moment they actually cost something to believe.
const ASSURANCES = ['No card', 'Connect your Page in two clicks', 'Nothing sends without your tap'];

export default function Register() {
  const { register } = useAuth();
  const router = useRouter();
  const [ownerName, setOwnerName] = useState('');
  const [businessName, setBusinessName] = useState('');
  const [email, setEmail] = useState('');
  const [phoneNumber, setPhoneNumber] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  async function handleSubmit(event: React.FormEvent) {
    event.preventDefault();
    setError(null);
    setIsSubmitting(true);

    try {
      await register({
        email,
        password,
        ownerName,
        businessName,
        phoneNumber: phoneNumber || null,
      });
      router.push('/connect-facebook');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Could not create your account. Try again.');
    } finally {
      setIsSubmitting(false);
    }
  }

  function handleGoogleSuccess() {
    router.push('/connect-facebook');
  }

  return (
    <div className="w-full max-w-[29rem]">
      <div className="sp-card p-7 sm:p-9">
        <span className="sp-eyebrow hue-green">Free to start</span>
        <h1 className="sp-display mt-4 text-[31px] leading-tight font-semibold text-ink sm:text-[35px]">
          Create your account
        </h1>
        <p className="mt-3 text-[15.5px] leading-relaxed text-ink/70">
          Takes a minute — you connect your Facebook Page right after.
        </p>

        <form onSubmit={handleSubmit} className="mt-8">
          {/* Two across from sm: the pair identifies the person and the shop, so
              they read as one question rather than two. */}
          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label htmlFor="ownerName" className="sp-label">
                Your name
              </label>
              <input
                id="ownerName"
                className="sp-input"
                autoComplete="name"
                placeholder="Samira Akter"
                value={ownerName}
                onChange={(e) => setOwnerName(e.target.value)}
                required
              />
            </div>

            <div>
              <label htmlFor="businessName" className="sp-label">
                Business name
              </label>
              <input
                id="businessName"
                className="sp-input"
                autoComplete="organization"
                placeholder="Urban Loom"
                value={businessName}
                onChange={(e) => setBusinessName(e.target.value)}
                required
              />
            </div>
          </div>

          <div className="mt-5">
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

          <div className="mt-5 grid gap-4 sm:grid-cols-2">
            <div>
              <label htmlFor="phoneNumber" className="sp-label">
                Phone <span className="font-normal text-ink/60">(optional)</span>
              </label>
              <input
                id="phoneNumber"
                className="sp-input"
                type="tel"
                autoComplete="tel"
                placeholder="+8801XXXXXXXXX"
                value={phoneNumber}
                onChange={(e) => setPhoneNumber(e.target.value)}
              />
            </div>

            <div>
              <label htmlFor="password" className="sp-label">
                Password
              </label>
              <input
                id="password"
                className="sp-input"
                type="password"
                autoComplete="new-password"
                placeholder="8+ characters"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                minLength={8}
                required
              />
            </div>
          </div>

          {/* The rule the field enforces, said before it is broken rather than
              after — minLength alone only speaks once you have already failed.
              It sits under the row rather than under the field so the two halves
              of that row stay the same height. */}
          <p className="mt-2 text-[12.5px] text-ink/70">Password: minimum 8 characters.</p>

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
            {isSubmitting ? 'Creating account…' : 'Create account'}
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
          <GoogleSignInButton onSuccess={handleGoogleSuccess} onError={setError} />
        </div>

        <ul className="sp-rule-top mt-6 flex list-none flex-wrap items-center gap-x-5 gap-y-2 pt-5">
          {ASSURANCES.map((line) => (
            <li key={line} className="inline-flex items-center gap-1.5 text-[13px] text-ink/70">
              <Check aria-hidden="true" className="size-3.5 shrink-0 text-approve" />
              {line}
            </li>
          ))}
        </ul>
      </div>

      <p className="mt-6 text-center text-[14.5px] text-ink/70">
        Already have an account?{' '}
        <Link href="/login" className="font-semibold text-primary-deep hover:underline">
          Sign in
        </Link>
      </p>
    </div>
  );
}
