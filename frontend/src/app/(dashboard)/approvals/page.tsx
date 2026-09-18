'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Image as ImageIcon } from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import { Badge, Card, PageIntro } from '@/components/UI';
import { ApiError } from '@/lib/api/client';
import * as inboxApi from '@/lib/api/inbox';
import * as negotiationsApi from '@/lib/api/negotiations';
import * as postsApi from '@/lib/api/posts';
import { NegotiationStatus, PostStatus } from '@/types/api';

// A real unified queue, not a single backend endpoint — deliberately so, see
// docs/setup/getting-started.md's "Build order" note: every piece already has its own endpoint
// (posts awaiting approval, escalated negotiations, conversations needing owner attention), and
// this page is the frontend composition of those three rather than a new backend aggregate.
type PendingItem =
  | { kind: 'post'; id: string; title: string; subtitle: string; body: string; imageWasRefined: boolean }
  | { kind: 'negotiation'; id: string; title: string; subtitle: string; body: string; floor: number; offer: number }
  | {
      kind: 'conversation';
      id: string;
      title: string;
      subtitle: string;
      customerMessage: string | null;
      body: string;
      hasDraft: boolean;
    };

/** The actual photo this post will publish with — fetched through the authenticated image endpoint. */
function PostThumbnail({ postId, refined }: { postId: string; refined: boolean }) {
  const { data: blob } = useQuery({
    queryKey: ['post-image-blob', postId, refined],
    queryFn: () => postsApi.getPostImage(postId, refined ? 'refined' : 'raw'),
    staleTime: Infinity,
  });

  // Computed during render, not in an effect — createObjectURL is synchronous, so there is no
  // setState-in-effect to avoid; only the cleanup (revoking the URL) needs an effect.
  const url = useMemo(() => (blob ? URL.createObjectURL(blob) : null), [blob]);

  useEffect(() => {
    return () => {
      if (url) URL.revokeObjectURL(url);
    };
  }, [url]);

  if (!url) {
    return (
      <div className="thumb" style={{ background: '#eef0f5' }}>
        <ImageIcon size={16} color="#8a92a4" />
      </div>
    );
  }

  // eslint-disable-next-line @next/next/no-img-element
  return <img src={url} alt="" className="thumb" style={{ objectFit: 'cover' }} />;
}

export default function Approvals() {
  const queryClient = useQueryClient();
  const [editingKey, setEditingKey] = useState<string | null>(null);
  const [editValue, setEditValue] = useState('');
  const [errors, setErrors] = useState<Record<string, string>>({});

  const postsQuery = useQuery({
    queryKey: ['posts', 'awaiting-approval'],
    queryFn: () => postsApi.listPosts({ status: PostStatus.AwaitingApproval, pageSize: 50 }),
  });

  const negotiationsQuery = useQuery({
    queryKey: ['negotiations', 'escalated'],
    queryFn: () => negotiationsApi.listNegotiations({ status: NegotiationStatus.EscalatedBelowFloor, pageSize: 50 }),
  });

  const conversationsQuery = useQuery({
    queryKey: ['conversations', 'needs-attention'],
    queryFn: () => inboxApi.listConversations({ requiresAttention: true, pageSize: 50 }),
  });

  const invalidateAll = () => {
    queryClient.invalidateQueries({ queryKey: ['posts'] });
    queryClient.invalidateQueries({ queryKey: ['negotiations'] });
    queryClient.invalidateQueries({ queryKey: ['conversations'] });
  };

  const setError = (key: string, message: string | null) =>
    setErrors((prev) => {
      const next = { ...prev };
      if (message) next[key] = message;
      else delete next[key];
      return next;
    });

  const approvePostMutation = useMutation({
    mutationFn: (vars: { id: string; editedCaption?: string }) =>
      postsApi.approvePost(vars.id, { editedCaption: vars.editedCaption }),
    onSuccess: (_r, vars) => {
      invalidateAll();
      setError(`post:${vars.id}`, null);
    },
    onError: (err, vars) =>
      setError(`post:${vars.id}`, err instanceof ApiError ? err.message : 'Could not approve this post.'),
  });

  const rejectPostMutation = useMutation({
    mutationFn: (id: string) => postsApi.rejectPost(id, {}),
    onSuccess: () => invalidateAll(),
    onError: (err, id) => setError(`post:${id}`, err instanceof ApiError ? err.message : 'Could not reject this post.'),
  });

  const approveNegotiationMutation = useMutation({
    mutationFn: (vars: { id: string; finalPrice?: number }) =>
      negotiationsApi.approveNegotiation(vars.id, { finalPrice: vars.finalPrice }),
    onSuccess: (_r, vars) => {
      invalidateAll();
      setError(`negotiation:${vars.id}`, null);
    },
    onError: (err, vars) =>
      setError(`negotiation:${vars.id}`, err instanceof ApiError ? err.message : 'Could not approve this deal.'),
  });

  const rejectNegotiationMutation = useMutation({
    mutationFn: (id: string) => negotiationsApi.rejectNegotiation(id, {}),
    onSuccess: () => invalidateAll(),
    onError: (err, id) =>
      setError(`negotiation:${id}`, err instanceof ApiError ? err.message : 'Could not reject this deal.'),
  });

  const sendReplyMutation = useMutation({
    mutationFn: (vars: { id: string; text: string }) => inboxApi.sendReply(vars.id, { text: vars.text }),
    onSuccess: (_r, vars) => {
      invalidateAll();
      setError(`conversation:${vars.id}`, null);
    },
    onError: (err, vars) =>
      setError(`conversation:${vars.id}`, err instanceof ApiError ? err.message : 'Could not send this reply.'),
  });

  const dismissConversationMutation = useMutation({
    mutationFn: (id: string) => inboxApi.closeConversation(id),
    onSuccess: () => invalidateAll(),
    onError: (err, id) =>
      setError(`conversation:${id}`, err instanceof ApiError ? err.message : 'Could not close this conversation.'),
  });

  const isLoading = postsQuery.isLoading || negotiationsQuery.isLoading || conversationsQuery.isLoading;

  const items: PendingItem[] = [
    ...(postsQuery.data?.items ?? []).map(
      (p): PendingItem => ({
        kind: 'post',
        id: p.id,
        title: `Post: ${p.productName ?? 'Untitled product'}`,
        subtitle: 'Facebook',
        body: p.finalCaption ?? p.generatedCaption ?? '(no caption)',
        imageWasRefined: p.imageWasRefined,
      }),
    ),
    ...(negotiationsQuery.data?.items ?? []).map(
      (n): PendingItem => ({
        kind: 'negotiation',
        id: n.id,
        title: `Below-floor negotiation — ${n.productName}`,
        subtitle: n.customerExternalId,
        body: `Customer offered ৳${n.customerOfferPrice?.toLocaleString() ?? '—'}. Listed at ৳${n.listedPrice.toLocaleString()}.`,
        floor: n.listedPrice,
        offer: n.customerOfferPrice ?? 0,
      }),
    ),
    ...(conversationsQuery.data?.items ?? []).map((c): PendingItem => {
      const hasDraft = !!c.suggestedReply?.trim();

      return {
        kind: 'conversation',
        id: c.id,
        title: `AI reply — ${c.customerName ?? 'Customer'}`,
        subtitle: c.escalationReason ?? 'Needs your review',
        customerMessage: c.lastInboundMessageText,
        body: hasDraft ? c.suggestedReply! : '',
        hasDraft,
      };
    }),
  ];

  return (
    <div className="content">
      <PageIntro
        title="Pending approvals"
        description="Nothing sensitive or publishable leaves the system without your decision."
        action={<Badge tone="red">{items.length} waiting</Badge>}
      />

      {isLoading && <p className="muted">Loading…</p>}

      <div className="grid-2">
        {items.map((item) => {
          const key = `${item.kind}:${item.id}`;
          const isEditing = editingKey === key;
          const error = errors[key];

          return (
            <Card className="card-pad" key={key}>
              <div className="row">
                <Badge tone={item.kind === 'negotiation' ? 'amber' : item.kind === 'post' ? 'blue' : 'red'}>
                  {item.kind}
                </Badge>
              </div>
              <div style={{ display: 'flex', gap: 10, alignItems: 'flex-start', margin: '12px 0 5px' }}>
                {item.kind === 'post' && <PostThumbnail postId={item.id} refined={item.imageWasRefined} />}
                <div>
                  <h3 style={{ fontSize: 13, margin: 0 }}>{item.title}</h3>
                  <div className="muted" style={{ fontSize: 10, marginTop: 4 }}>{item.subtitle}</div>
                </div>
              </div>

              {item.kind === 'conversation' && item.customerMessage && (
                <div style={{ margin: '13px 0 0' }}>
                  <div className="muted" style={{ fontSize: 9, fontWeight: 700, textTransform: 'uppercase', letterSpacing: 0.4 }}>
                    Customer said
                  </div>
                  <div style={{ background: '#fff7e8', padding: 12, borderRadius: 8, marginTop: 6, fontSize: 10, lineHeight: 1.5 }}>
                    {item.customerMessage}
                  </div>
                </div>
              )}

              {item.kind === 'conversation' && (
                <div className="muted" style={{ fontSize: 9, fontWeight: 700, textTransform: 'uppercase', letterSpacing: 0.4, marginTop: 13 }}>
                  AI suggested reply
                </div>
              )}

              {isEditing ? (
                <textarea
                  value={editValue}
                  onChange={(e) => setEditValue(e.target.value)}
                  rows={3}
                  placeholder={item.kind === 'conversation' && !item.hasDraft ? 'Write a reply…' : undefined}
                  style={{
                    background: '#f8f8fb', padding: 12, borderRadius: 8, margin: '6px 0 13px',
                    fontSize: 10, lineHeight: 1.5, width: '100%', border: '1px solid #e6e8f0',
                  }}
                />
              ) : item.kind === 'conversation' && !item.hasDraft ? (
                <div style={{ background: '#f8f8fb', padding: 12, borderRadius: 8, margin: '6px 0 13px', fontSize: 10, lineHeight: 1.5, fontStyle: 'italic', color: '#9aa1b0' }}>
                  No draft yet — click Edit to write a reply, or open this conversation in Inbox.
                </div>
              ) : (
                <div style={{ background: '#f8f8fb', padding: 12, borderRadius: 8, margin: '6px 0 13px', fontSize: 10, lineHeight: 1.5 }}>
                  {item.body}
                </div>
              )}

              {error && <div className="alert" style={{ marginBottom: 10, color: '#b91c1c' }}>{error}</div>}

              <div className="row">
                <button
                  className="btn"
                  onClick={() => {
                    if (item.kind === 'post') rejectPostMutation.mutate(item.id);
                    else if (item.kind === 'negotiation') rejectNegotiationMutation.mutate(item.id);
                    else dismissConversationMutation.mutate(item.id);
                  }}
                >
                  {item.kind === 'conversation' ? 'Dismiss' : 'Reject'}
                </button>

                <button
                  className="btn"
                  onClick={() => {
                    if (isEditing) {
                      setEditingKey(null);
                      return;
                    }
                    setEditingKey(key);
                    setEditValue(
                      item.kind === 'negotiation' ? String(item.offer || '') : item.kind === 'post' ? item.body : item.body,
                    );
                  }}
                >
                  {isEditing ? 'Cancel' : 'Edit'}
                </button>

                <button
                  className="btn btn-primary"
                  disabled={
                    item.kind === 'conversation'
                    && !(isEditing ? editValue.trim() : item.hasDraft)
                  }
                  onClick={() => {
                    if (item.kind === 'post') {
                      approvePostMutation.mutate({ id: item.id, editedCaption: isEditing ? editValue : undefined });
                    } else if (item.kind === 'negotiation') {
                      const finalPrice = isEditing && editValue ? Number(editValue) : undefined;
                      approveNegotiationMutation.mutate({ id: item.id, finalPrice });
                    } else {
                      sendReplyMutation.mutate({ id: item.id, text: isEditing ? editValue : item.body });
                    }
                    setEditingKey(null);
                  }}
                >
                  {item.kind === 'conversation' ? 'Send reply' : 'Approve'}
                </button>
              </div>
            </Card>
          );
        })}
      </div>

      {!isLoading && !items.length && (
        <Card className="empty">
          <strong>You&apos;re all clear</strong>
          No pending approvals right now.
        </Card>
      )}
    </div>
  );
}
