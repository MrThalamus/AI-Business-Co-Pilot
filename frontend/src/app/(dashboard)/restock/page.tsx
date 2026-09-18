'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { Badge, Card, PageIntro, UpgradeGate } from '@/components/UI';
import { ApiError } from '@/lib/api/client';
import { useAuth } from '@/lib/auth/AuthProvider';
import * as productsApi from '@/lib/api/products';
import * as restockApi from '@/lib/api/restock';
import { SocialPlatform, StockStatus } from '@/types/api';

// Marking a product back in stock (PATCH /api/products/{id}/stock, on the Products page) is what
// stages these "pending" notifications automatically — this page is where sending them actually
// happens. That's always a separate, explicit owner action, never automatic.

function platformLabel(platform: SocialPlatform): string {
  switch (platform) {
    case SocialPlatform.Facebook:
      return 'Messenger';
    case SocialPlatform.Instagram:
      return 'Instagram';
    case SocialPlatform.WhatsApp:
      return 'WhatsApp';
    default:
      return 'Unknown';
  }
}

export default function Restock() {
  const { business } = useAuth();
  const isPro = business?.planTier === 'Pro';
  const queryClient = useQueryClient();
  const [selectedProductId, setSelectedProductId] = useState<string | null>(null);
  const [notifyResult, setNotifyResult] = useState<{ productId: string; sent: number; failed: number } | null>(null);
  const [error, setError] = useState<string | null>(null);

  const pendingQuery = useQuery({
    queryKey: ['restock-pending'],
    queryFn: restockApi.getPending,
    enabled: isPro,
  });

  const outOfStockQuery = useQuery({
    queryKey: ['products', 'out-of-stock'],
    queryFn: () => productsApi.listProducts({ stockStatus: StockStatus.OutOfStock, pageSize: 50 }),
    enabled: isPro,
  });

  const waitlistQuery = useQuery({
    queryKey: ['waitlist', selectedProductId],
    queryFn: () => restockApi.getWaitlist(selectedProductId!),
    enabled: isPro && !!selectedProductId,
  });

  const notifyMutation = useMutation({
    mutationFn: (productId: string) => restockApi.notify(productId),
    onSuccess: (result, productId) => {
      queryClient.invalidateQueries({ queryKey: ['restock-pending'] });
      setNotifyResult({ productId, sent: result.sent, failed: result.failed });
      setError(null);
    },
    onError: (err) => setError(err instanceof ApiError ? err.message : 'Could not send notifications.'),
  });

  const pending = pendingQuery.data ?? [];
  const outOfStock = outOfStockQuery.data?.items ?? [];
  const selectedProduct = outOfStock.find((p) => p.id === selectedProductId);

  if (!isPro) {
    return (
      <UpgradeGate
        feature="Restock"
        description="Automatically track who asked about an out-of-stock product and notify them the moment it's back — upgrade to Pro to turn this on."
      />
    );
  }

  return (
    <div className="content">
      <PageIntro
        title="Restock suggestions"
        description="Use real demand from comments and DMs instead of guessing what to buy again."
      />

      {error && <div className="alert" style={{ color: '#b91c1c', marginBottom: 14 }}>{error}</div>}

      <h3 className="section-title" style={{ marginBottom: 10 }}>Ready to notify</h3>
      {pendingQuery.isLoading && <p className="muted">Loading…</p>}
      {!pendingQuery.isLoading && pending.length === 0 && (
        <p className="muted" style={{ fontSize: 11, marginBottom: 20 }}>
          Nothing staged right now — mark a product back in stock on the Products page to queue notifications here.
        </p>
      )}
      <div className="grid-3">
        {pending.map((p) => (
          <Card className="card-pad" key={p.productId}>
            <div className="row">
              <Badge tone="green">{p.pendingCount} waiting</Badge>
              <span style={{ fontSize: 18 }}>📦</span>
            </div>
            <h3 style={{ fontSize: 13, margin: '13px 0 4px' }}>{p.productName}</h3>
            <p className="muted" style={{ fontSize: 10, lineHeight: 1.5 }}>
              These customers asked about this product while it was out of stock.
            </p>
            <div className="row" style={{ marginTop: 15 }}>
              <button className="btn" onClick={() => setSelectedProductId(p.productId)}>View people</button>
              <button
                className="btn btn-primary"
                disabled={notifyMutation.isPending}
                onClick={() => notifyMutation.mutate(p.productId)}
              >
                {notifyMutation.isPending && notifyMutation.variables === p.productId ? 'Sending…' : 'Notify now'}
              </button>
            </div>
            {notifyResult?.productId === p.productId && (
              <p className="muted" style={{ fontSize: 9, marginTop: 8, color: '#16734d' }}>
                Sent to {notifyResult.sent} customer{notifyResult.sent === 1 ? '' : 's'}
                {notifyResult.failed > 0 ? `, ${notifyResult.failed} failed` : ''}.
              </p>
            )}
          </Card>
        ))}
      </div>

      <div style={{ height: 14 }} />

      <Card className="card-pad">
        <PageIntro
          title="Waitlist by product"
          description="Only people who previously asked will receive a back-in-stock notification."
        />

        <div className="row" style={{ gap: 8, flexWrap: 'wrap', marginBottom: 14 }}>
          {outOfStock.length === 0 && (
            <p className="muted" style={{ fontSize: 11 }}>No products are currently out of stock.</p>
          )}
          {outOfStock.map((p) => (
            <button
              key={p.id}
              className="btn btn-sm"
              style={selectedProductId === p.id ? { background: '#5f57ed', color: '#fff', borderColor: '#5f57ed' } : undefined}
              onClick={() => setSelectedProductId(p.id)}
            >
              {p.name}
            </button>
          ))}
        </div>

        {!selectedProductId && (
          <p className="muted" style={{ fontSize: 11 }}>Pick a product above to see who is waiting.</p>
        )}

        {selectedProductId && waitlistQuery.isLoading && <p className="muted">Loading…</p>}

        {selectedProductId && waitlistQuery.data && (
          <table className="table">
            <thead>
              <tr>
                <th>Customer</th>
                <th>Asked</th>
                <th>Channel</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              {waitlistQuery.data.length === 0 && (
                <tr>
                  <td colSpan={4} className="muted">No one has asked about {selectedProduct?.name ?? 'this product'} yet.</td>
                </tr>
              )}
              {waitlistQuery.data.map((entry) => (
                <tr key={entry.id}>
                  <td><strong>{entry.customerName ?? 'Customer'}</strong></td>
                  <td>{new Date(entry.inquiredAtUtc).toLocaleDateString()}</td>
                  <td>{platformLabel(entry.platform)}</td>
                  <td>
                    <Badge tone={entry.hasBeenNotified ? 'blue' : 'green'}>
                      {entry.hasBeenNotified ? 'Notified' : 'Eligible'}
                    </Badge>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </Card>
    </div>
  );
}
