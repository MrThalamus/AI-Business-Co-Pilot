'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useState } from 'react';
import { Logo } from '@/components/Logo';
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

  async function handleSubmit(event: React.FormEvent) {
    event.preventDefault();
    setError(null);
    setIsSubmitting(true);

    try {
      await login({ email, password });

      // Platform admins have no products/inbox/etc. of their own — send them straight to their
      // own control panel instead of the empty seller dashboard.
      const business = readStoredAuth()?.business;
      router.push(business?.role === 'Admin' ? '/admin' : '/overview');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Could not sign in. Try again.');
    } finally {
      setIsSubmitting(false);
    }
  }

  return (
    <div className="card" style={{ width: '100%', maxWidth: 420, padding: 28 }}>
      <Link href="/" className="brand" style={{ padding: 0, marginBottom: 25, textDecoration: 'none', color: 'inherit' }}>
        <Logo className="brand-mark" />
        <div><div className="brand-title">SalesPilot</div><div className="brand-sub">AI Business Operations</div></div>
      </Link>
      <h1 style={{ fontSize: 22, margin: '0 0 6px' }}>Welcome back</h1>
      <p className="muted" style={{ fontSize: 11 }}>Run your business operations from one place.</p>

      <form onSubmit={handleSubmit}>
        <div className="field" style={{ marginTop: 20 }}>
          <label>Email</label>
          <input
            type="email"
            placeholder="you@example.com"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            required
          />
        </div>
        <div className="field" style={{ marginTop: 12 }}>
          <label>Password</label>
          <input
            type="password"
            placeholder="••••••••"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            required
          />
        </div>

        {error && (
          <div className="alert" style={{ marginTop: 12, color: '#b91c1c' }}>
            {error}
          </div>
        )}

        <button
          type="submit"
          className="btn btn-primary"
          style={{ display: 'block', width: '100%', textAlign: 'center', marginTop: 16 }}
          disabled={isSubmitting}
        >
          {isSubmitting ? 'Signing in…' : 'Sign in'}
        </button>
      </form>

      <div style={{ textAlign: 'center', marginTop: 14 }}>
        <span className="muted" style={{ fontSize: 10 }}>New seller? </span>
        <Link href="/register" style={{ fontSize: 10, color: '#5149db' }}>Create an account</Link>
      </div>
    </div>
  );
}
