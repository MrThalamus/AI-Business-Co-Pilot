'use client';

import { useQuery } from '@tanstack/react-query';
import { Badge, Card, PageIntro } from '@/components/UI';
import * as analyticsApi from '@/lib/api/analytics';
import { useAuth } from '@/lib/auth/AuthProvider';

export default function Analytics() {
  const { business } = useAuth();
  const isPro = business?.planTier === 'Pro';

  const summaryQuery = useQuery({
    queryKey: ['analytics', 'summary'],
    queryFn: () => analyticsApi.getSummary(),
  });

  // Per-product detail is Pro-only on the backend (402 PlanRequired) — the businesswide
  // summary above stays free for everyone, so only this query is gated.
  const productsQuery = useQuery({
    queryKey: ['analytics', 'products', 'all'],
    queryFn: () => analyticsApi.listProductGrowth({ pageSize: 20 }),
    enabled: isPro,
  });

  const summary = summaryQuery.data;
  const products = productsQuery.data?.items ?? [];
  const totalInquiries = summary ? summary.totalDmInquiries + summary.totalCommentInquiries : null;
  const inquiriesLast7Days = summary ? summary.dmInquiriesLast7Days + summary.commentInquiriesLast7Days : null;

  const signals = summary
    ? [
        ...summary.topNegotiatedProducts.slice(0, 2).map((p) => ({
          tone: (p.averageDiscountPercent ?? 0) > 15 ? ('amber' as const) : ('green' as const),
          label: (p.averageDiscountPercent ?? 0) > 15 ? 'Watch' : 'Opportunity',
          title: `${p.productName} gets negotiated often`,
          text:
            p.averageDiscountPercent !== null
              ? `${p.negotiationCount} negotiation${p.negotiationCount === 1 ? '' : 's'} · avg. ${p.averageDiscountPercent.toFixed(1)}% discount given`
              : `${p.negotiationCount} negotiation${p.negotiationCount === 1 ? '' : 's'} so far`,
        })),
        ...summary.staleProducts.slice(0, 2).map((p) => ({
          tone: 'red' as const,
          label: 'Stale',
          title: `${p.productName} is getting no inquiries`,
          text: `Published ${new Date(p.firstPublishedAtUtc).toLocaleDateString()} · ৳${p.price.toLocaleString()}`,
        })),
      ]
    : [];

  return (
    <div className="content">
      <PageIntro
        title="Business growth analytics"
        description="Turn comments, DMs and negotiations into practical business signals."
      />

      <div className="grid-4">
        <Card className="stat-card">
          <div className="stat-label">Total inquiries</div>
          <div className="stat-value">{totalInquiries === null ? '—' : totalInquiries.toLocaleString()}</div>
          <div className="stat-meta">{inquiriesLast7Days === null ? '' : `${inquiriesLast7Days} in the last 7 days`}</div>
        </Card>
        <Card className="stat-card">
          <div className="stat-label">Deals closed</div>
          <div className="stat-value">{summary ? summary.negotiationsAgreedCount : '—'}</div>
          <div className="stat-meta">{summary ? `of ${summary.totalNegotiations} negotiations` : ''}</div>
        </Card>
        <Card className="stat-card">
          <div className="stat-label">Avg. negotiation discount</div>
          <div className="stat-value">
            {summary?.averageDiscountPercent != null ? `${summary.averageDiscountPercent.toFixed(1)}%` : '—'}
          </div>
          <div className="stat-meta">Within configured bounds</div>
        </Card>
        <Card className="stat-card">
          <div className="stat-label">Stale products</div>
          <div className="stat-value">{summary ? summary.staleProductCount : '—'}</div>
          <div className={`stat-meta ${summary && summary.staleProductCount > 0 ? 'danger' : ''}`}>
            {summary && summary.staleProductCount > 0 ? 'Need action' : 'All healthy'}
          </div>
        </Card>
      </div>

      <div style={{ height: 14 }} />

      <div className="two-col">
        <Card className="card-pad">
          <PageIntro title="Inquiries by channel" description="All-time, split by where the message came from." />
          <div className="list">
            <div className="list-row">
              <Badge tone="blue">DM</Badge>
              <div className="list-main">
                <div className="list-title">{summary ? summary.totalDmInquiries.toLocaleString() : '—'} inbox conversations</div>
                <div className="list-text">
                  {summary ? `${summary.dmInquiriesLast7Days} in the last 7 days` : ''}
                </div>
              </div>
            </div>
            <div className="list-row">
              <Badge tone="blue">Comment</Badge>
              <div className="list-main">
                <div className="list-title">{summary ? summary.totalCommentInquiries.toLocaleString() : '—'} post comments</div>
                <div className="list-text">
                  {summary ? `${summary.commentInquiriesLast7Days} in the last 7 days` : ''}
                </div>
              </div>
            </div>
            <div className="list-row">
              <Badge tone={summary && summary.negotiationsEscalatedCount > 0 ? 'red' : 'green'}>Negotiation</Badge>
              <div className="list-main">
                <div className="list-title">{summary ? summary.totalNegotiations.toLocaleString() : '—'} negotiation sessions</div>
                <div className="list-text">
                  {summary
                    ? `${summary.negotiationsAgreedCount} agreed · ${summary.negotiationsEscalatedCount} escalated · ${summary.negotiationsLast7Days} in the last 7 days`
                    : ''}
                </div>
              </div>
            </div>
          </div>
        </Card>

        <Card className="card-pad">
          <PageIntro title="What the signals say" description="Rule-based recommendations for v1." />
          {summaryQuery.isLoading && <p className="muted">Loading…</p>}
          {!summaryQuery.isLoading && signals.length === 0 && (
            <p className="muted" style={{ fontSize: 11 }}>
              Not enough activity yet to surface a recommendation.
            </p>
          )}
          <div className="list">
            {signals.map((signal, index) => (
              <div className="list-row" key={index}>
                <Badge tone={signal.tone}>{signal.label}</Badge>
                <div className="list-main">
                  <div className="list-title">{signal.title}</div>
                  <div className="list-text">{signal.text}</div>
                </div>
              </div>
            ))}
          </div>
        </Card>
      </div>

      <div style={{ height: 14 }} />

      <Card className="card-pad">
        <PageIntro
          title="Product performance"
          description="Compare demand, conversion and health."
          action={!isPro ? <Badge tone="blue">PRO</Badge> : undefined}
        />
        {!isPro ? (
          <div style={{ textAlign: 'center', padding: '28px 10px' }}>
            <p style={{ fontSize: 11, color: '#8d95a5', marginBottom: 12 }}>
              Per-product inquiry, conversion and stale-stock detail is a Pro feature. The totals
              above stay free — this is the deeper, product-by-product breakdown on top of them.
            </p>
            <button type="button" className="btn btn-primary btn-sm">Upgrade to Pro</button>
          </div>
        ) : (
          <table className="table">
            <thead>
              <tr>
                <th>Product</th>
                <th>Inquiries</th>
                <th>Sales</th>
                <th>Conversion</th>
                <th>Health</th>
              </tr>
            </thead>
            <tbody>
              {productsQuery.isLoading && (
                <tr>
                  <td colSpan={5} className="muted">
                    Loading…
                  </td>
                </tr>
              )}
              {!productsQuery.isLoading && products.length === 0 && (
                <tr>
                  <td colSpan={5} className="muted">
                    No product activity yet.
                  </td>
                </tr>
              )}
              {products.map((p) => {
                const conversion = p.inquiryToSaleRatio !== null ? `${(p.inquiryToSaleRatio * 100).toFixed(1)}%` : '—';
                const health = p.isStale
                  ? 'Stale'
                  : p.totalInquiryCount === 0
                    ? 'No data'
                    : p.inquiryToSaleRatio !== null && p.inquiryToSaleRatio < 0.1
                      ? 'Needs attention'
                      : 'Strong';
                const tone = health === 'Strong' ? 'green' : health === 'Stale' ? 'red' : health === 'No data' ? 'gray' : 'amber';

                return (
                  <tr key={p.productId}>
                    <td>
                      <strong>{p.productName}</strong>
                    </td>
                    <td>{p.totalInquiryCount}</td>
                    <td>{p.saleCount}</td>
                    <td>{conversion}</td>
                    <td>
                      <Badge tone={tone}>{health}</Badge>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        )}
      </Card>
    </div>
  );
}
