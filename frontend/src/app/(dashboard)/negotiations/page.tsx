'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Handshake, TriangleAlert } from 'lucide-react';
import { useState } from 'react';
import { ApiError } from '@/lib/api/client';
import { UpgradeGate } from '@/components/UI';
import { useAuth } from '@/lib/auth/AuthProvider';
import * as analyticsApi from '@/lib/api/analytics';
import * as negotiationsApi from '@/lib/api/negotiations';
import { NegotiationStatus, type NegotiationResponse } from '@/types/api';

const FILTERS = [
  { key: 'All', label: 'All', status: undefined },
  { key: 'Active', label: 'Active', status: NegotiationStatus.Active },
  { key: 'Escalated', label: 'Escalated', status: NegotiationStatus.EscalatedBelowFloor },
  { key: 'Pending', label: 'Pending send', status: NegotiationStatus.PendingAcceptance },
  { key: 'Agreed', label: 'Agreed', status: NegotiationStatus.AgreedWithinBounds },
  { key: 'Rejected', label: 'Rejected', status: NegotiationStatus.OwnerRejected },
] as const;

type FilterKey = (typeof FILTERS)[number]['key'];

function statusLabel(status: NegotiationStatus): string {
  switch (status) {
    case NegotiationStatus.Active:
      return 'Bargaining';
    case NegotiationStatus.AgreedWithinBounds:
      return 'Agreed';
    case NegotiationStatus.EscalatedBelowFloor:
      return 'Below floor';
    case NegotiationStatus.OwnerApproved:
      return 'Approved by you';
    case NegotiationStatus.OwnerRejected:
      return 'Rejected';
    case NegotiationStatus.Abandoned:
      return 'Abandoned';
    case NegotiationStatus.PendingAcceptance:
      return 'Pending send';
    default:
      return 'Unknown';
  }
}

function statusTone(status: NegotiationStatus): string {
  switch (status) {
    case NegotiationStatus.AgreedWithinBounds:
    case NegotiationStatus.OwnerApproved:
      return 'bg-[#edf8f2] text-[#1b9b61]';
    case NegotiationStatus.EscalatedBelowFloor:
      return 'bg-[#fff0ef] text-[#d65353]';
    case NegotiationStatus.OwnerRejected:
    case NegotiationStatus.Abandoned:
      return 'bg-[#f3f4f7] text-[#697386]';
    case NegotiationStatus.PendingAcceptance:
    default:
      return 'bg-[#fff7e8] text-[#b97809]';
  }
}

function money(value: number | null): string {
  return value === null ? '—' : `৳${value.toLocaleString()}`;
}

export default function NegotiationsPage() {
  const { business } = useAuth();
  const isPro = business?.planTier === 'Pro';
  const queryClient = useQueryClient();
  const [filter, setFilter] = useState<FilterKey>('All');
  const [editingId, setEditingId] = useState<string | null>(null);
  const [editValue, setEditValue] = useState('');
  const [errors, setErrors] = useState<Record<string, string>>({});

  const status = FILTERS.find((f) => f.key === filter)?.status;

  const negotiationsQuery = useQuery({
    queryKey: ['negotiations', 'list', status ?? 'all'],
    queryFn: () => negotiationsApi.listNegotiations({ status, pageSize: 50 }),
    enabled: isPro,
  });

  const escalatedQuery = useQuery({
    queryKey: ['negotiations', 'escalated'],
    queryFn: () => negotiationsApi.listNegotiations({ status: NegotiationStatus.EscalatedBelowFloor, pageSize: 50 }),
    enabled: isPro,
  });

  const summaryQuery = useQuery({
    queryKey: ['analytics', 'summary'],
    queryFn: () => analyticsApi.getSummary(),
  });

  const invalidateAll = () => {
    queryClient.invalidateQueries({ queryKey: ['negotiations'] });
    queryClient.invalidateQueries({ queryKey: ['analytics'] });
  };

  const setError = (id: string, message: string | null) =>
    setErrors((prev) => {
      const next = { ...prev };
      if (message) next[id] = message;
      else delete next[id];
      return next;
    });

  const approveMutation = useMutation({
    mutationFn: (vars: { id: string; finalPrice?: number }) =>
      negotiationsApi.approveNegotiation(vars.id, { finalPrice: vars.finalPrice }),
    onSuccess: (_r, vars) => {
      invalidateAll();
      setError(vars.id, null);
      setEditingId(null);
    },
    onError: (err, vars) =>
      setError(vars.id, err instanceof ApiError ? err.message : 'Could not approve this deal.'),
  });

  const rejectMutation = useMutation({
    mutationFn: (id: string) => negotiationsApi.rejectNegotiation(id, {}),
    onSuccess: (_r, id) => {
      invalidateAll();
      setError(id, null);
    },
    onError: (err, id) => setError(id, err instanceof ApiError ? err.message : 'Could not reject this deal.'),
  });

  const items = negotiationsQuery.data?.items ?? [];
  const summary = summaryQuery.data;
  const escalatedCount = escalatedQuery.data?.totalCount ?? 0;

  if (!isPro) {
    return (
      <UpgradeGate
        feature="Price Negotiation"
        description="Let AI bargain within a floor you set, never below it, and step in only when a deal needs your call — upgrade to Pro to turn this on."
      />
    );
  }

  return (
    <div className="space-y-5">
      <section className="rounded-2xl border border-[#e6e8f0] bg-white p-5">
        <div className="flex flex-col gap-4 lg:flex-row lg:items-center lg:justify-between">
          <div className="flex items-center gap-2">
            <div className="grid h-9 w-9 place-items-center rounded-xl bg-[#f0f0ff] text-[#5557d9]">
              <Handshake size={17} />
            </div>
            <div>
              <h2 className="text-sm font-bold text-[#1d2232]">Price negotiations</h2>
              <p className="mt-0.5 text-[10px] text-[#8a92a4]">
                Let AI bargain naturally, but never cross the floor you set.
              </p>
            </div>
          </div>

          <div className="flex items-center gap-2">
            <StatPill label="Today" value={summary ? String(summary.negotiationsToday) : '—'} tone="blue" />
            <StatPill
              label="Avg. discount"
              value={summary?.averageDiscountPercent != null ? `${summary.averageDiscountPercent}%` : '—'}
              tone="green"
            />
            <StatPill label="Escalated to you" value={String(escalatedCount)} tone="red" />
          </div>
        </div>
      </section>

      <div className="rounded-xl bg-[#fff7e8] px-4 py-3 text-[11px] font-medium text-[#b97809]">
        <TriangleAlert size={13} className="mr-1.5 -mt-0.5 inline" />
        Below-floor offers always require your approval. The AI cannot accept them on its own.
      </div>

      <section className="rounded-2xl border border-[#e6e8f0] bg-white">
        <div className="flex gap-1.5 overflow-x-auto border-b border-[#eef0f5] p-3">
          {FILTERS.map((f) => (
            <button
              key={f.key}
              onClick={() => setFilter(f.key)}
              className={`whitespace-nowrap rounded-lg px-3 py-2 text-[10px] font-bold transition ${
                filter === f.key ? 'bg-[#5b5ce2] text-white' : 'bg-[#f7f8fa] text-[#737c8f] hover:bg-[#eef0f5]'
              }`}
            >
              {f.label}
            </button>
          ))}
        </div>

        <div className="overflow-x-auto">
          <table className="w-full min-w-[760px] text-left">
            <thead>
              <tr className="border-b border-[#f0f1f5] text-[10px] font-bold uppercase tracking-[0.12em] text-[#9aa1b2]">
                <th className="px-5 py-3">Product</th>
                <th className="px-5 py-3">List price</th>
                <th className="px-5 py-3">Floor</th>
                <th className="px-5 py-3">Offer</th>
                <th className="px-5 py-3">Customer</th>
                <th className="px-5 py-3">Status</th>
                <th className="px-5 py-3" />
              </tr>
            </thead>
            <tbody className="divide-y divide-[#f0f1f5]">
              {items.map((n) => (
                <NegotiationRow
                  key={n.id}
                  negotiation={n}
                  isEditing={editingId === n.id}
                  editValue={editValue}
                  error={errors[n.id]}
                  onStartEdit={() => {
                    setEditingId(n.id);
                    setEditValue(String(n.customerOfferPrice ?? ''));
                  }}
                  onCancelEdit={() => setEditingId(null)}
                  onEditChange={setEditValue}
                  onApprove={() => {
                    const finalPrice =
                      editingId === n.id && editValue ? Number(editValue) : undefined;
                    approveMutation.mutate({ id: n.id, finalPrice });
                  }}
                  onReject={() => rejectMutation.mutate(n.id)}
                />
              ))}

              {!negotiationsQuery.isLoading && items.length === 0 && (
                <tr>
                  <td colSpan={7} className="px-5 py-10 text-center text-xs text-[#8a92a4]">
                    No negotiations {filter === 'All' ? 'yet' : `in "${filter}"`}. Real negotiations
                    appear here once a customer bargains over a negotiable product.
                  </td>
                </tr>
              )}

              {negotiationsQuery.isLoading && (
                <tr>
                  <td colSpan={7} className="px-5 py-10 text-center text-xs text-[#8a92a4]">
                    Loading…
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </section>
    </div>
  );
}

function StatPill({ label, value, tone }: { label: string; value: string; tone: 'blue' | 'green' | 'red' }) {
  const styles: Record<string, string> = {
    blue: 'bg-[#f0f0ff] text-[#5557d9]',
    green: 'bg-[#edf8f2] text-[#1b9b61]',
    red: 'bg-[#fff0ef] text-[#d65353]',
  };

  return (
    <div className={`rounded-xl px-3 py-2 ${styles[tone]}`}>
      <p className="text-[9px] text-[#6e788b]">{label}</p>
      <p className="mt-0.5 text-sm font-bold">{value}</p>
    </div>
  );
}

function NegotiationRow({
  negotiation,
  isEditing,
  editValue,
  error,
  onStartEdit,
  onCancelEdit,
  onEditChange,
  onApprove,
  onReject,
}: {
  negotiation: NegotiationResponse;
  isEditing: boolean;
  editValue: string;
  error?: string;
  onStartEdit: () => void;
  onCancelEdit: () => void;
  onEditChange: (value: string) => void;
  onApprove: () => void;
  onReject: () => void;
}) {
  const n = negotiation;
  const isEscalated = n.status === NegotiationStatus.EscalatedBelowFloor;
  const latestOffer = n.agreedPrice ?? n.customerOfferPrice ?? n.aiCounterOfferPrice;

  return (
    <tr className="text-xs align-top">
      <td className="px-5 py-4 font-bold text-[#252a3b]">{n.productName}</td>
      <td className="px-5 py-4 text-[#687286]">{money(n.listedPrice)}</td>
      <td className="px-5 py-4 text-[#687286]">{money(n.floor)}</td>
      <td className="px-5 py-4">
        {isEscalated && isEditing ? (
          <input
            type="number"
            value={editValue}
            onChange={(e) => onEditChange(e.target.value)}
            className="w-24 rounded-lg border border-[#e0e3e9] px-2 py-1 text-[11px]"
          />
        ) : (
          <strong>{money(latestOffer)}</strong>
        )}
      </td>
      <td className="px-5 py-4 font-mono text-[10px] text-[#8a92a4]">{n.customerExternalId}</td>
      <td className="px-5 py-4">
        <span className={`rounded-full px-2.5 py-1 text-[9px] font-bold ${statusTone(n.status)}`}>
          {statusLabel(n.status)}
        </span>
        {error && <p className="mt-1 max-w-[160px] text-[9px] text-[#d65353]">{error}</p>}
      </td>
      <td className="px-5 py-4">
        {isEscalated && (
          <div className="flex justify-end gap-1.5">
            <button
              onClick={isEditing ? onCancelEdit : onStartEdit}
              className="rounded-lg bg-[#f3f4f7] px-2.5 py-1.5 text-[10px] font-bold text-[#596276] hover:bg-[#eaecef]"
            >
              {isEditing ? 'Cancel' : 'Edit'}
            </button>
            <button
              onClick={onReject}
              className="rounded-lg bg-[#fff0ef] px-2.5 py-1.5 text-[10px] font-bold text-[#d65353] hover:bg-[#ffe3e1]"
            >
              Reject
            </button>
            <button
              onClick={onApprove}
              className="rounded-lg bg-[#5b5ce2] px-2.5 py-1.5 text-[10px] font-bold text-white hover:bg-[#4f51d8]"
            >
              Approve
            </button>
          </div>
        )}
      </td>
    </tr>
  );
}
