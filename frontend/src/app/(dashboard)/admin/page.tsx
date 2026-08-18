'use client';

import { useQuery } from '@tanstack/react-query';
import Link from 'next/link';
import { Badge, Card, PageIntro } from '@/components/UI';
import * as adminApi from '@/lib/api/admin';

export default function AdminOverview() {
  const statsQuery = useQuery({
    queryKey: ['admin', 'stats'],
    queryFn: () => adminApi.getStats(),
  });

  const recentQuery = useQuery({
    queryKey: ['admin', 'businesses', 'recent'],
    queryFn: () => adminApi.listBusinesses({ page: 1, pageSize: 5 }),
  });

  const stats = statsQuery.data;
  const recent = recentQuery.data?.items ?? [];

  return (
    <div className="content">
      <PageIntro
        title="Platform overview"
        description="Read-only visibility across every business on Dordam."
      />

      <div className="grid-4">
        <Card className="stat-card">
          <div className="stat-label">Registered businesses</div>
          <div className="stat-value">{stats ? stats.registeredBusinessCount.toLocaleString() : '—'}</div>
          <div className="stat-meta">{stats ? `${stats.signupsLast30DaysCount} in the last 30 days` : ''}</div>
        </Card>
        <Card className="stat-card">
          <div className="stat-label">Facebook Pages connected</div>
          <div className="stat-value">{stats ? stats.facebookConnectedCount.toLocaleString() : '—'}</div>
          <div className="stat-meta">
            {stats && stats.registeredBusinessCount > 0
              ? `${Math.round((stats.facebookConnectedCount / stats.registeredBusinessCount) * 100)}% of businesses`
              : ''}
          </div>
        </Card>
        <Card className="stat-card">
          <div className="stat-label">Inbox conversations</div>
          <div className="stat-value">{stats ? stats.totalConversationCount.toLocaleString() : '—'}</div>
          <div className="stat-meta">Across every business</div>
        </Card>
        <Card className="stat-card">
          <div className="stat-label">Comments handled</div>
          <div className="stat-value">{stats ? stats.totalCommentsHandledCount.toLocaleString() : '—'}</div>
          <div className="stat-meta">Auto-replied or owner-replied</div>
        </Card>
      </div>

      <div style={{ height: 14 }} />

      <Card className="card-pad">
        <PageIntro
          title="Recently signed up"
          description="The five newest businesses on the platform."
          action={
            <Link href="/admin/businesses" className="btn btn-sm">
              View all businesses
            </Link>
          }
        />
        <table className="table">
          <thead>
            <tr>
              <th>Business</th>
              <th>Signed up</th>
              <th>Facebook</th>
              <th>Products</th>
              <th>Conversations</th>
            </tr>
          </thead>
          <tbody>
            {recentQuery.isLoading && (
              <tr>
                <td colSpan={5} className="muted">
                  Loading…
                </td>
              </tr>
            )}
            {!recentQuery.isLoading && recent.length === 0 && (
              <tr>
                <td colSpan={5} className="muted">
                  No businesses have registered yet.
                </td>
              </tr>
            )}
            {recent.map((b) => (
              <tr key={b.id}>
                <td>
                  <Link href={`/admin/businesses/${b.id}`}>
                    <strong>{b.businessName}</strong>
                  </Link>
                  <div className="muted" style={{ fontSize: 11 }}>
                    {b.email}
                  </div>
                </td>
                <td>{new Date(b.signupAtUtc).toLocaleDateString()}</td>
                <td>
                  <Badge tone={b.facebookConnected ? 'green' : 'gray'}>
                    {b.facebookConnected ? b.facebookPageName ?? 'Connected' : 'Not connected'}
                  </Badge>
                </td>
                <td>{b.productCount}</td>
                <td>{b.conversationCount}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </Card>
    </div>
  );
}
