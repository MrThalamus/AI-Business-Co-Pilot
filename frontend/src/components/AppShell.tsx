'use client';

import { useQuery } from '@tanstack/react-query';
import { CircleHelp } from 'lucide-react';
import Link from 'next/link';
import { useRouter, usePathname } from 'next/navigation';
import { useEffect, useState } from 'react';
import { Logo } from '@/components/Logo';
import { Wordmark } from '@/components/Wordmark';
import * as authApi from '@/lib/api/auth';
import * as integrationsApi from '@/lib/api/integrations';
import { ApiError } from '@/lib/api/client';
import { useAuth } from '@/lib/auth/AuthProvider';
import { readStoredAuth } from '@/lib/auth/token';

type NavItem = { label: string; href: string; icon: string; proOnly?: boolean };

const ownerNav: NavItem[] = [
  { label: 'Overview', href: '/overview', icon: '⌂' },
  { label: 'Inbox', href: '/inbox', icon: '✉' },
  { label: 'Comments', href: '/comments', icon: '◌' },
  { label: 'Approvals', href: '/approvals', icon: '✓' },
  { label: 'Marketing', href: '/marketing', icon: '✦' },
  { label: 'Negotiations', href: '/negotiations', icon: '৳', proOnly: true },
  { label: 'Analytics', href: '/analytics', icon: '▥' },
  { label: 'Restock', href: '/restock', icon: '□', proOnly: true },
  { label: 'Products', href: '/products', icon: '◇' },
];

// Platform admins are not sellers — they see none of the seller workspace, only their own
// read-only overview across every business.
const adminNav: NavItem[] = [
  { label: 'Overview', href: '/admin', icon: '🛡' },
  { label: 'Businesses', href: '/admin/businesses', icon: '🏬' },
];

export default function AppShell({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  const router = useRouter();
  const { business, logout } = useAuth();
  const [isMenuOpen, setIsMenuOpen] = useState(false);
  const [resendState, setResendState] = useState<'idle' | 'sending' | 'sent'>('idle');
  const [resendMessage, setResendMessage] = useState<string | null>(null);
  // Products is the only entity the backend can actually filter by name — this box is
  // deliberately not a general "search products, customers…" index there is no service for.
  const [topSearch, setTopSearch] = useState('');

  // Client-side route guard: this backend hands out a bearer token, not an httpOnly cookie, so
  // there is nothing for server-side middleware to check — the guard has to live here instead.
  //
  // Checks readStoredAuth() directly rather than trusting the `business` value the useSyncExternalStore
  // hook closed over: Facebook's OAuth redirect lands here via a hard, full-page navigation (fresh
  // hydration, not a client-side transition), and the hook's SSR snapshot is always null — a stale
  // read from that render pass could fire this redirect even though localStorage already has a
  // valid token, bouncing a genuinely signed-in owner back to /login mid-connect.
  //
  // Also keeps the two areas separate: an admin has no seller data to land on, and a seller has no
  // business browsing /admin/* — either landing in the wrong area gets bounced to their own home.
  useEffect(() => {
    const stored = readStoredAuth();

    if (!stored) {
      router.replace('/login');
      return;
    }

    const isAdminPath = pathname.startsWith('/admin');

    if (stored.business.role === 'Admin' && !isAdminPath) {
      router.replace('/admin');
    } else if (stored.business.role !== 'Admin' && isAdminPath) {
      router.replace('/overview');
    }
  }, [business, pathname, router]);

  const isAdmin = business?.role === 'Admin';
  const isFreeTier = business?.planTier !== 'Pro';

  const connectionQuery = useQuery({
    queryKey: ['facebook-connection'],
    queryFn: integrationsApi.getConnectionStatus,
    enabled: !!business && !isAdmin,
  });

  if (!business) {
    return null;
  }

  const initials = business.ownerName
    .split(' ')
    .map((part) => part[0])
    .slice(0, 2)
    .join('')
    .toUpperCase();

  const connection = connectionQuery.data;

  // Google-linked accounts are always already verified (see BusinessProfileResponse.isEmailVerified's
  // doc) — hasPassword narrows this to the one case where there is actually a link left unclicked.
  const needsEmailVerification = business.hasPassword && !business.isEmailVerified;

  async function handleResendVerification() {
    setResendState('sending');
    setResendMessage(null);

    try {
      // Narrowed by the `if (!business) return null` guard above, but TypeScript does not carry
      // that narrowing into a nested function declaration — safe regardless, since this function
      // is never reachable except from JSX rendered after that same guard.
      const result = await authApi.resendVerificationEmail({ email: business!.email });
      setResendMessage(result.message);
      setResendState('sent');
    } catch (err) {
      setResendMessage(err instanceof ApiError ? err.message : 'Could not send that right now.');
      setResendState('idle');
    }
  }

  return (
    <div className="app-shell">
      {isMenuOpen && <div className="sidebar-backdrop" onClick={() => setIsMenuOpen(false)} />}
      <aside className={`sidebar ${isMenuOpen ? 'open' : ''}`}>
        <div className="brand">
          <Logo className="brand-mark" />
          <div><div className="brand-title"><Wordmark /></div><div className="brand-sub">AI Business Operations</div></div>
          <button
            type="button"
            className="icon-button sidebar-close"
            aria-label="Close menu"
            onClick={() => setIsMenuOpen(false)}
            style={{ marginLeft: 'auto' }}
          >
            ✕
          </button>
        </div>
        <nav className="sidebar-nav">
          <div className="nav-section">{isAdmin ? 'Admin' : 'Workspace'}</div>
          {(isAdmin ? adminNav : ownerNav).map((item) => {
            const active = pathname === item.href || pathname.startsWith(item.href + '/');
            const locked = item.proOnly && isFreeTier;
            return (
              <Link
                className={`nav-item ${active ? 'active' : ''}`}
                href={item.href}
                key={item.href}
                onClick={() => setIsMenuOpen(false)}
                style={locked ? { justifyContent: 'space-between' } : undefined}
              >
                <span style={{ display: 'flex', alignItems: 'center', gap: 11 }}>
                  <span className="nav-icon">{item.icon}</span>{item.label}
                </span>
                {locked && <span className="badge blue">PRO</span>}
              </Link>
            );
          })}
          {!isAdmin && (
            <>
              <div className="nav-section">Account</div>
              <Link
                className={`nav-item ${pathname.startsWith('/settings') ? 'active' : ''}`}
                href="/settings"
                onClick={() => setIsMenuOpen(false)}
              >
                <span className="nav-icon">⚙</span>Settings
              </Link>
            </>
          )}
        </nav>
        <div className="sidebar-bottom">
          {!isAdmin && (
            <div className="connection">
              <div className="connection-row">
                <span className="dot" style={{ background: connection?.connected ? '#22c55e' : '#9ca3af' }} />
                <span>{connection?.connected ? 'Facebook Page connected' : 'No Facebook Page connected'}</span>
              </div>
              <small>{connection?.connected ? connection.pageName : 'Connect a Page in Settings'}</small>
            </div>
          )}
          <div className="user-mini">
            <div className="avatar">{initials || 'SA'}</div>
            <div className="user-info">
              <div className="user-name">{business.ownerName}</div>
              <div className="user-role">{business.businessName}</div>
            </div>
          </div>
          <button className="signout-button" onClick={logout}>
            <span aria-hidden>⎋</span> Sign out
          </button>
        </div>
      </aside>
      <main className="main">
        <header className="topbar">
          <div style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
            <button
              type="button"
              className="icon-button menu-toggle"
              aria-label="Open menu"
              onClick={() => setIsMenuOpen(true)}
            >
              ☰
            </button>
            <div><div className="page-kicker">{business.businessName} · AI Operations</div><h1 className="page-title">{titleFor(pathname, business.ownerName)}</h1></div>
          </div>
          <div className="top-actions">
            <form
              onSubmit={(e) => {
                e.preventDefault();
                const term = topSearch.trim();
                if (term) router.push(`/products?search=${encodeURIComponent(term)}`);
              }}
            >
              <input
                className="search"
                placeholder="Search products…"
                value={topSearch}
                onChange={(e) => setTopSearch(e.target.value)}
              />
            </form>
            <button type="button" className="icon-button" aria-label="Help">
              <CircleHelp size={16} strokeWidth={2} />
            </button>
          </div>
        </header>
        {needsEmailVerification && (
          <div style={{ padding: '14px 30px 0' }}>
            <div className="alert amber" style={{ justifyContent: 'space-between', flexWrap: 'wrap', gap: 10 }}>
              <span>
                {resendState === 'sent'
                  ? resendMessage
                  : `Verify ${business.email} to keep full access to your account.`}
              </span>
              {resendState !== 'sent' && (
                <button
                  type="button"
                  className="btn btn-sm"
                  disabled={resendState === 'sending'}
                  onClick={handleResendVerification}
                >
                  {resendState === 'sending' ? 'Sending…' : 'Resend verification email'}
                </button>
              )}
            </div>
            {resendState === 'idle' && resendMessage && (
              <div className="alert red" style={{ marginTop: 8 }}>{resendMessage}</div>
            )}
          </div>
        )}
        {children}
      </main>
    </div>
  );
}

function titleFor(path: string, ownerName: string) {
  if (path.startsWith('/admin/businesses/')) return 'Business Detail';
  if (path.startsWith('/admin/businesses')) return 'Businesses';
  if (path.startsWith('/admin')) return 'Admin Control Panel';
  if (path.startsWith('/overview')) return `Good to see you, ${ownerName.split(' ')[0]}`;
  if (path.startsWith('/inbox')) return 'Unified Inbox';
  if (path.startsWith('/comments')) return 'Comment Handling';
  if (path.startsWith('/approvals')) return 'Pending Approvals';
  if (path.startsWith('/marketing')) return 'Product Marketing';
  if (path.startsWith('/negotiations')) return 'Price Negotiations';
  if (path.startsWith('/analytics')) return 'Business Growth Analytics';
  if (path.startsWith('/restock')) return 'Restock Suggestions';
  if (path.startsWith('/products')) return 'Products';
  return 'Settings';
}
