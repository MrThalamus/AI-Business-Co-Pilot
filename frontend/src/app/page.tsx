'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useEffect } from 'react';
import { Badge, Card } from '@/components/UI';
import { readStoredAuth } from '@/lib/auth/token';

const features = [
  {
    icon: '◌',
    title: 'Comment handling',
    text: 'Every comment on a post is classified and answered automatically — routine questions get an instant reply, anything else waits for you.',
  },
  {
    icon: '✉',
    title: 'Unified inbox',
    text: 'Messenger, Instagram and WhatsApp DMs in one thread view, with an AI-drafted reply ready to send or edit.',
  },
  {
    icon: '৳',
    title: 'Price negotiation',
    text: 'The co-pilot bargains inside the floor and discount bounds you set — it never settles below your line without asking you first.',
  },
  {
    icon: '✦',
    title: 'Product marketing',
    text: 'Upload a photo, get a refined image and a generated caption back. Nothing publishes until you approve it.',
  },
  {
    icon: '▥',
    title: 'Growth analytics',
    text: 'Rule-based signals on what is selling, what is going stale, and where customers are asking the most.',
  },
  {
    icon: '□',
    title: 'Restock alerts',
    text: 'Everyone who asked about a sold-out product gets notified the moment it is back — automatically, only once.',
  },
];

export default function LandingPage() {
  const router = useRouter();

  // Already signed in? Skip the pitch and go straight to the right place.
  useEffect(() => {
    const stored = readStoredAuth();

    if (stored) {
      router.replace(stored.business.role === 'Admin' ? '/admin' : '/overview');
    }
  }, [router]);

  return (
    <div className="landing">
      <nav className="landing-nav">
        <div className="brand" style={{ padding: 0 }}>
          <div className="brand-mark">C</div>
          <div>
            <div className="brand-title">Co-Pilot</div>
            <div className="brand-sub">AI Business Operations</div>
          </div>
        </div>
        <div className="landing-nav-actions">
          <Link href="/login" className="btn">
            Log in
          </Link>
          <Link href="/register" className="btn btn-primary">
            Get started free
          </Link>
        </div>
      </nav>

      <header className="hero">
        <div>
          <span className="hero-eyebrow">Built for sellers in Bangladesh</span>
          <h1 className="hero-title">
            Run your Facebook &amp; Instagram shop with an <span>AI co-pilot</span>, not a spreadsheet
          </h1>
          <p className="hero-sub">
            Comments answered, DMs drafted, prices negotiated within your limits, and stock-outs
            followed up — all suggested by AI, all approved by you before anything goes out.
          </p>
          <div className="hero-actions">
            <Link href="/register" className="btn btn-primary btn-lg">
              Create your free account
            </Link>
            <Link href="/login" className="btn btn-lg">
              I already have an account
            </Link>
          </div>
          <p className="hero-note">No credit card. Connect your Facebook Page in a couple of clicks.</p>
        </div>

        <div className="hero-preview">
          <Card className="card-pad preview-card">
            <div className="row" style={{ marginBottom: 14 }}>
              <div>
                <div className="section-title">Good to see you, Karim</div>
                <div className="section-sub">Here&apos;s what happened today</div>
              </div>
              <Badge tone="green">Page connected</Badge>
            </div>
            <div className="grid-2">
              <div className="stat-card card">
                <div className="stat-label">Comments handled</div>
                <div className="stat-value" style={{ fontSize: 22 }}>
                  38
                </div>
                <div className="stat-meta positive">32 auto-replied</div>
              </div>
              <div className="stat-card card">
                <div className="stat-label">Open negotiations</div>
                <div className="stat-value" style={{ fontSize: 22 }}>
                  5
                </div>
                <div className="stat-meta">Within your bounds</div>
              </div>
            </div>
            <div className="list" style={{ marginTop: 6 }}>
              <div className="list-row">
                <Badge tone="blue">DM</Badge>
                <div className="list-main">
                  <div className="list-title">&ldquo;Is the Jamdani saree still available?&rdquo;</div>
                  <div className="list-text">AI drafted a reply · awaiting your send</div>
                </div>
              </div>
              <div className="list-row">
                <Badge tone="amber">Restock</Badge>
                <div className="list-main">
                  <div className="list-title">12 people waiting on &ldquo;Blue Panjabi, L&rdquo;</div>
                  <div className="list-text">Notify them the moment it&apos;s back</div>
                </div>
              </div>
            </div>
          </Card>
        </div>
      </header>

      <section className="section" id="features">
        <div className="section-head">
          <div className="section-eyebrow">Everything in one place</div>
          <h2 className="section-heading">Six modules, one AI operations layer</h2>
          <p className="section-desc">
            Turn on only what you need — every module fits around how you already run your shop.
          </p>
        </div>
        <div className="feature-grid">
          {features.map((f) => (
            <Card className="feature-card" key={f.title}>
              <div className="feature-icon">{f.icon}</div>
              <div className="feature-title">{f.title}</div>
              <div className="feature-text">{f.text}</div>
            </Card>
          ))}
        </div>
      </section>

      <div className="cta-band">
        <h2>Ready to put your shop on autopilot?</h2>
        <p>Set up takes a few minutes — connect your Page and the co-pilot starts suggesting right away.</p>
        <Link href="/register" className="btn btn-primary btn-lg">
          Create your free account
        </Link>
      </div>

      <footer className="landing-footer">
        <span>© {new Date().getFullYear()} Dordam. All rights reserved.</span>
        <div className="footer-links">
          <Link href="/login">Log in</Link>
          <Link href="/register">Register</Link>
        </div>
      </footer>
    </div>
  );
}
