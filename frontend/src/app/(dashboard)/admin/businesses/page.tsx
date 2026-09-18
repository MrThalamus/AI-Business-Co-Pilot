'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import Link from 'next/link';
import { useState } from 'react';
import { Badge, Card, PageIntro } from '@/components/UI';
import { ApiError } from '@/lib/api/client';
import * as adminApi from '@/lib/api/admin';

const PAGE_SIZE = 20;

export default function AdminBusinesses() {
  const [page, setPage] = useState(1);
  const [planError, setPlanError] = useState<string | null>(null);
  const queryClient = useQueryClient();

  const businessesQuery = useQuery({
    queryKey: ['admin', 'businesses', page],
    queryFn: () => adminApi.listBusinesses({ page, pageSize: PAGE_SIZE }),
  });

  // Stage 0 of billing: no payment gateway is wired up yet, so this is the only way a
  // business's plan changes — verify the payment out of band (bKash/Nagad/bank transfer),
  // then grant or revoke Pro here.
  const setPlanMutation = useMutation({
    mutationFn: (vars: { id: string; planTier: 'Free' | 'Pro' }) =>
      adminApi.setPlanTier(vars.id, { planTier: vars.planTier }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['admin', 'businesses'] });
      setPlanError(null);
    },
    onError: (err) => setPlanError(err instanceof ApiError ? err.message : 'Could not update the plan.'),
  });

  const result = businessesQuery.data;
  const businesses = result?.items ?? [];

  return (
    <div className="content">
      <PageIntro
        title="Businesses"
        description={result ? `${result.totalCount} registered business${result.totalCount === 1 ? '' : 'es'}.` : 'Every seller on the platform.'}
      />

      {planError && (
        <div className="alert red" style={{ marginBottom: 12 }}>{planError}</div>
      )}

      <Card className="card-pad">
        <table className="table">
          <thead>
            <tr>
              <th>Business</th>
              <th>Plan</th>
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
                <td colSpan={8} className="muted">
                  Loading…
                </td>
              </tr>
            )}
            {!businessesQuery.isLoading && businesses.length === 0 && (
              <tr>
                <td colSpan={8} className="muted">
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
                <td>
                  <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                    <Badge tone={b.planTier === 'Pro' ? 'blue' : 'gray'}>{b.planTier}</Badge>
                    <button
                      type="button"
                      className="btn btn-sm"
                      disabled={setPlanMutation.isPending && setPlanMutation.variables?.id === b.id}
                      onClick={() =>
                        setPlanMutation.mutate({ id: b.id, planTier: b.planTier === 'Pro' ? 'Free' : 'Pro' })
                      }
                    >
                      {setPlanMutation.isPending && setPlanMutation.variables?.id === b.id
                        ? '…'
                        : b.planTier === 'Pro'
                          ? 'Revoke'
                          : 'Grant Pro'}
                    </button>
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
