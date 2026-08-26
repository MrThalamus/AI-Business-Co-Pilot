'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useState } from 'react';
import { Logo } from '@/components/Logo';
import { ApiError } from '@/lib/api/client';
import { useAuth } from '@/lib/auth/AuthProvider';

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

  return (
    <div className="card" style={{ width: '100%', maxWidth: 440, padding: 28 }}>
      <Link href="/" className="brand" style={{ padding: 0, marginBottom: 25, textDecoration: 'none', color: 'inherit' }}>
        <Logo className="brand-mark" />
        <div><div className="brand-title">SalesPilot</div><div className="brand-sub">AI Business Operations</div></div>
      </Link>
      <h1 style={{ fontSize: 22, margin: '0 0 6px' }}>Create your account</h1>
      <p className="muted" style={{ fontSize: 11 }}>
        Takes a minute — connect your Facebook Page right after.
      </p>

      <form onSubmit={handleSubmit}>
        <div className="field" style={{ marginTop: 20 }}>
          <label>Your name</label>
          <input
            placeholder="Samira Akter"
            value={ownerName}
            onChange={(e) => setOwnerName(e.target.value)}
            required
          />
        </div>
        <div className="field" style={{ marginTop: 12 }}>
          <label>Business name</label>
          <input
            placeholder="Urban Loom"
            value={businessName}
            onChange={(e) => setBusinessName(e.target.value)}
            required
          />
        </div>
        <div className="field" style={{ marginTop: 12 }}>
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
          <label>Phone number (optional)</label>
          <input
            type="tel"
            placeholder="+8801XXXXXXXXX"
            value={phoneNumber}
            onChange={(e) => setPhoneNumber(e.target.value)}
          />
        </div>
        <div className="field" style={{ marginTop: 12 }}>
          <label>Password</label>
          <input
            type="password"
            placeholder="At least 8 characters"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            minLength={8}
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
          {isSubmitting ? 'Creating account…' : 'Create account'}
        </button>
      </form>

      <div style={{ textAlign: 'center', marginTop: 14 }}>
        <span className="muted" style={{ fontSize: 10 }}>Already have an account? </span>
        <Link href="/login" style={{ fontSize: 10, color: '#5149db' }}>Sign in</Link>
      </div>
    </div>
  );
}
