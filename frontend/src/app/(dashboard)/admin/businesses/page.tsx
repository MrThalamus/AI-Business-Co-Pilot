'use client';

import { useQuery } from '@tanstack/react-query';
import Link from 'next/link';
import { useState } from 'react';
import { Badge, Card, PageIntro } from '@/components/UI';
import * as adminApi from '@/lib/api/admin';

const PAGE_SIZE = 20;

export default function AdminBusinesses() {
  const [page, setPage] = useState(1);

  const businessesQuery = useQuery({
    queryKey: ['admin', 'businesses', page],
    queryFn: () => adminApi.listBusinesses({ page, pageSize: PAGE_SIZE }),
  });

  const result = businessesQuery.data;
  const businesses = result?.items ?? [];

  return (
    <div className="content">
      <PageIntro
        title="Businesses"
        description={result ? `${result.totalCount} registered business${result.totalCount === 1 ? '' : 'es'}.` : 'Every seller on the platform.'}
      />

      <Card className="card-pad">
        <table className="table">
          <thead>
            <tr>
              <th>Business</th>
              <th>Signed up</th>
              <th>Facebook</th>
              <th>Products</th>
              <th>Conversations</th>
              <th>Comments handled</th>
              <th>Last activity</th>
            </tr>
          </thead>
          <tbody>
            {businessesQuery.isLoading && (
              <tr>
                <td colSpan={7} className="muted">
                  Loading…
                </td>
              </tr>
            )}
            {!businessesQuery.isLoading && businesses.length === 0 && (
              <tr>
                <td colSpan={7} className="muted">
                  No businesses have registered yet.
                </td>
              </tr>
            )}
            {businesses.map((b) => (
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
                <td>{b.commentsHandledCount}</td>
                <td>{new Date(b.lastActivityAtUtc).toLocaleDateString()}</td>
              </tr>
            ))}
          </tbody>
        </table>

        {result && result.totalPages > 1 && (
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginTop: 14 }}>
            <span className="muted" style={{ fontSize: 11 }}>
              Page {result.page} of {result.totalPages}
            </span>
            <div style={{ display: 'flex', gap: 8 }}>
              <button
                type="button"
                className="btn btn-sm"
                disabled={result.page <= 1}
                onClick={() => setPage((p) => Math.max(1, p - 1))}
              >
                Previous
              </button>
              <button
                type="button"
                className="btn btn-sm"
                disabled={!result.hasNextPage}
                onClick={() => setPage((p) => p + 1)}
              >
                Next
              </button>
            </div>
          </div>
        )}
      </Card>
    </div>
  );
}
