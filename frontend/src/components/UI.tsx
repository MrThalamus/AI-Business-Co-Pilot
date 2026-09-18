export function Badge({ children, tone = 'gray' }: { children: React.ReactNode; tone?: 'green'|'amber'|'red'|'blue'|'gray' }) { return <span className={`badge ${tone}`}>{children}</span>; }
export function PageIntro({ title, description, action }: { title: string; description: string; action?: React.ReactNode }) { return <div className="row" style={{marginBottom:18}}><div><h2 className="section-title" style={{fontSize:16}}>{title}</h2><p className="section-sub">{description}</p></div>{action}</div>; }
export function Card({ children, className = '', style }: { children: React.ReactNode; className?: string; style?: React.CSSProperties }) { return <section className={`card ${className}`} style={style}>{children}</section>; }

/**
 * "X of N used this month" for a metered Free-tier feature (Marketing generations, Inbox
 * drafts). Renders nothing on Pro (limit is null) or while the count hasn't loaded yet — the
 * action itself is never blocked from here, this is purely advance notice before the caller
 * would otherwise only find out from a 402 on the next attempt.
 */
export function UsageMeter({ label, used, limit }: { label: string; used: number; limit: number | null }) {
  if (limit === null) return null;

  const ratio = limit === 0 ? 1 : Math.min(used / limit, 1);
  const atCap = used >= limit;
  const barColor = atCap ? 'var(--red)' : ratio > 0.8 ? 'var(--amber)' : 'var(--primary)';

  return (
    <div style={{ fontSize: 10, color: atCap ? 'var(--red)' : '#8d95a5' }}>
      <div className="row" style={{ justifyContent: 'space-between', marginBottom: 4 }}>
        <span>{label}</span>
        <span style={{ fontWeight: 700 }}>{used} / {limit} this month</span>
      </div>
      <div style={{ height: 4, borderRadius: 99, background: '#eef0f5', overflow: 'hidden' }}>
        <div style={{ height: '100%', width: `${ratio * 100}%`, background: barColor, borderRadius: 99 }} />
      </div>
      {atCap && <p style={{ marginTop: 4 }}>Monthly limit reached — upgrade to Pro for unlimited.</p>}
    </div>
  );
}

/**
 * Whole-page paywall for a Pro-only module (Restock, Price Negotiation). The backend refuses
 * these endpoints outright on Free tier (402 PlanRequired) — this is the friendly version of
 * that same refusal, shown before any request is even made.
 */
export function UpgradeGate({ feature, description }: { feature: string; description: string }) {
  return (
    <div className="content">
      <Card style={{ maxWidth: 520, margin: '48px auto', textAlign: 'center', padding: '36px 28px' }}>
        <div style={{ fontSize: 28, marginBottom: 10 }}>🔒</div>
        <h2 className="section-title" style={{ fontSize: 18, marginBottom: 8 }}>{feature} is a Pro feature</h2>
        <p className="section-sub" style={{ marginBottom: 20 }}>{description}</p>
        <button type="button" className="btn btn-primary">Upgrade to Pro</button>
      </Card>
    </div>
  );
}
