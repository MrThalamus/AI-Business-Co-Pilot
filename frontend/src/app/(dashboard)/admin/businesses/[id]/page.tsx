'use client';

import { useQuery } from '@tanstack/react-query';
import Link from 'next/link';
import { useParams } from 'next/navigation';
import { Badge, Card, PageIntro } from '@/components/UI';
import * as adminApi from '@/lib/api/admin';

export default function AdminBusinessDetail() {
  const params = useParams<{ id: string }>();

  const businessQuery = useQuery({
    queryKey: ['admin', 'businesses', params.id],
    queryFn: () => adminApi.getBusiness(params.id),
  });

  const business = businessQuery.data;

  return (
    <div className="content">
      <PageIntro
        title={business?.businessName ?? 'Business'}
        description={business?.email ?? ''}
        action={
          <Link href="/admin/businesses" className="btn btn-sm">
            ← Back to businesses
          </Link>
        }
      />

      {businessQuery.isLoading && <p className="muted">Loading…</p>}

      {businessQuery.isError && (
        <div className="alert red">Could not load this business — it may not exist.</div>
      )}

      {business && (
        <>
          <div className="grid-3">
            <Card className="stat-card">
              <div className="stat-label">Signed up</div>
              <div className="stat-value" style={{ fontSize: 18 }}>
                {new Date(business.signupAtUtc).toLocaleDateString()}
              </div>
              <div className="stat-meta">
                Last activity {new Date(business.lastActivityAtUtc).toLocaleDateString()}
              </div>
            </Card>
            <Card className="stat-card">
              <div className="stat-label">Facebook Page</div>
              <div className="stat-value" style={{ fontSize: 18 }}>
                <Badge tone={business.facebookConnected ? 'green' : 'gray'}>
                  {business.facebookConnected ? 'Connected' : 'Not connected'}
                </Badge>
              </div>
              <div className="stat-meta">{business.facebookPageName ?? '—'}</div>
            </Card>
            <Card className="stat-card">
              <div className="stat-label">Products</div>
              <div className="stat-value">{business.productCount}</div>
              <div className="stat-meta">Listed on the catalogue</div>
            </Card>
          </div>

          <div style={{ height: 14 }} />

          <Card className="card-pad">
            <PageIntro title="Activity by module" description="Counts and status only — no message content or tokens." />
            <table className="table">
              <tbody>
                <tr>
                  <td>Inbox conversations</td>
                  <td>{business.conversationCount}</td>
                </tr>
                <tr>
                  <td>Comments received</td>
                  <td>{business.totalCommentsCount}</td>
                </tr>
                <tr>
                  <td>Comments handled (auto-replied or owner-replied)</td>
                  <td>{business.commentsHandledCount}</td>
                </tr>
                <tr>
                  <td>Negotiation sessions</td>
                  <td>{business.negotiationCount}</td>
                </tr>
                <tr>
                  <td>Restock notifications sent</td>
                  <td>{business.restockNotificationsSentCount}</td>
                </tr>
              </tbody>
            </table>
          </Card>
        </>
      )}
    </div>
  );
}
