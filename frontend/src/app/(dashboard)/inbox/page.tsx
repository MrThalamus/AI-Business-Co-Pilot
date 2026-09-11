'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle,
  Bot,
  MessageCircle,
  Pencil,
  RefreshCw,
  Send,
  Sparkles,
  Trash2,
  UserRound,
  X,
} from 'lucide-react';
import { useState } from 'react';
import { LanguageSelect } from '@/components/LanguageSelect';
import { ApiError } from '@/lib/api/client';
import * as inboxApi from '@/lib/api/inbox';
import { useAuth } from '@/lib/auth/AuthProvider';
import {
  ConversationStatus,
  MessageAuthor,
  MessageDirection,
  SocialPlatform,
  type AiLanguage,
  type ConversationResponse,
  type MessageResponse,
} from '@/types/api';

// This backend is always suggest-only: nothing ever reaches a customer except an explicit
// SendReplyAsync call the owner triggers here (see InboxService's class doc). There is no "AI is
// autonomously replying" state — every conversation, routine or escalated, shows a draft that
// waits for you to send it. Only Facebook Messenger actually delivers today; Instagram/WhatsApp
// exist as SocialPlatform enum values with no ingestion path wired up — the tabs for them below
// show static preview data, clearly marked, rather than pretending those channels are live.

type Channel = 'facebook' | 'instagram' | 'whatsapp';

const CHANNEL_TABS: { key: Channel; label: string; live: boolean }[] = [
  { key: 'facebook', label: 'Messenger', live: true },
  { key: 'instagram', label: 'Instagram', live: false },
  { key: 'whatsapp', label: 'WhatsApp', live: false },
];

function channelLabel(channel: Channel): string {
  return CHANNEL_TABS.find((c) => c.key === channel)?.label ?? 'Messenger';
}

function channelTint(channel: Channel): string {
  if (channel === 'instagram') return 'bg-[#fdf0f7] text-[#c2337a]';
  if (channel === 'whatsapp') return 'bg-[#e9f9f0] text-[#1f9d55]';
  return 'bg-[#eaf1ff] text-[#3a66d6]';
}

// Meta does not always hand back a customer's name — a Test User with no name configured, or a
// real person's own privacy settings withholding their profile, are both ordinary outcomes (see
// GraphMessengerProfileClient). Falling back to the same literal "Customer" for every one of them
// makes genuinely different people look like the same thread; a per-conversation tag at least
// keeps them visually distinct until a name resolves.
function customerLabel(conversation: { customerName: string | null; id: string }): string {
  return conversation.customerName ?? `Customer #${conversation.id.slice(-4).toUpperCase()}`;
}

function customerInitials(conversation: { customerName: string | null; id: string }): string {
  return conversation.customerName
    ? conversation.customerName.slice(0, 2).toUpperCase()
    : conversation.id.slice(-2).toUpperCase();
}

// Static preview data for the two channels this backend does not ingest yet. Ids are prefixed so
// they can never collide with a real conversation id, and nothing here is ever sent to the API —
// selecting one of these shows a "coming soon" panel instead of calling getConversation().
const DEMO_CONVERSATIONS: Record<Exclude<Channel, 'facebook'>, ConversationResponse[]> = {
  instagram: [
    {
      id: 'demo-instagram-1',
      platform: SocialPlatform.Instagram,
      customerName: 'Rima Akter',
      productId: null,
      productName: 'Jamdani Saree',
      status: ConversationStatus.AwaitingOwner,
      requiresOwnerAttention: false,
      escalationReason: null,
      suggestedReply: 'Apu, eita stock e ache — apni ki color ta chan?',
      draftConfidence: 0.86,
      draftGeneratedAtUtc: new Date(Date.now() - 12 * 60_000).toISOString(),
      lastMessageAtUtc: new Date(Date.now() - 12 * 60_000).toISOString(),
      createdAtUtc: new Date(Date.now() - 2 * 24 * 60 * 60_000).toISOString(),
    },
    {
      id: 'demo-instagram-2',
      platform: SocialPlatform.Instagram,
      customerName: 'Nusrat Jahan',
      productId: null,
      productName: null,
      status: ConversationStatus.Escalated,
      requiresOwnerAttention: true,
      escalationReason: 'Customer is asking for a refund on a delivered order.',
      suggestedReply: null,
      draftConfidence: null,
      draftGeneratedAtUtc: null,
      lastMessageAtUtc: new Date(Date.now() - 3 * 60 * 60_000).toISOString(),
      createdAtUtc: new Date(Date.now() - 5 * 24 * 60 * 60_000).toISOString(),
    },
  ],
  whatsapp: [
    {
      id: 'demo-whatsapp-1',
      platform: SocialPlatform.WhatsApp,
      customerName: 'Karim Hossain',
      productId: null,
      productName: 'Blue Panjabi, L',
      status: ConversationStatus.AwaitingOwner,
      requiresOwnerAttention: false,
      escalationReason: null,
      suggestedReply: 'Bhai, delivery charge dhaka city er moddhe 60 taka.',
      draftConfidence: 0.91,
      draftGeneratedAtUtc: new Date(Date.now() - 40 * 60_000).toISOString(),
      lastMessageAtUtc: new Date(Date.now() - 40 * 60_000).toISOString(),
      createdAtUtc: new Date(Date.now() - 1 * 24 * 60 * 60_000).toISOString(),
    },
    {
      id: 'demo-whatsapp-2',
      platform: SocialPlatform.WhatsApp,
      customerName: 'Shirin Sultana',
      productId: null,
      productName: null,
      status: ConversationStatus.Open,
      requiresOwnerAttention: false,
      escalationReason: null,
      suggestedReply: null,
      draftConfidence: null,
      draftGeneratedAtUtc: null,
      lastMessageAtUtc: new Date(Date.now() - 26 * 60 * 60_000).toISOString(),
      createdAtUtc: new Date(Date.now() - 3 * 24 * 60 * 60_000).toISOString(),
    },
  ],
};

const DEMO_MESSAGES: Record<string, MessageResponse[]> = {
  'demo-instagram-1': [
    {
      id: 'm1', direction: MessageDirection.Inbound, author: MessageAuthor.Customer,
      text: 'Apu eita ki available ache?', isAiGenerated: false,
      sentAtUtc: new Date(Date.now() - 14 * 60_000).toISOString(),
    },
    {
      id: 'm2', direction: MessageDirection.Outbound, author: MessageAuthor.Ai,
      text: 'Apu, eita stock e ache — apni ki color ta chan?', isAiGenerated: true,
      sentAtUtc: new Date(Date.now() - 12 * 60_000).toISOString(),
    },
  ],
  'demo-instagram-2': [
    {
      id: 'm1', direction: MessageDirection.Inbound, author: MessageAuthor.Customer,
      text: 'I want a refund, the product arrived damaged.', isAiGenerated: false,
      sentAtUtc: new Date(Date.now() - 3 * 60 * 60_000).toISOString(),
    },
  ],
  'demo-whatsapp-1': [
    {
      id: 'm1', direction: MessageDirection.Inbound, author: MessageAuthor.Customer,
      text: 'Delivery charge koto?', isAiGenerated: false,
      sentAtUtc: new Date(Date.now() - 42 * 60_000).toISOString(),
    },
    {
      id: 'm2', direction: MessageDirection.Outbound, author: MessageAuthor.Ai,
      text: 'Bhai, delivery charge dhaka city er moddhe 60 taka.', isAiGenerated: true,
      sentAtUtc: new Date(Date.now() - 40 * 60_000).toISOString(),
    },
  ],
  'demo-whatsapp-2': [
    {
      id: 'm1', direction: MessageDirection.Inbound, author: MessageAuthor.Customer,
      text: 'Hi, do you deliver outside Dhaka?', isAiGenerated: false,
      sentAtUtc: new Date(Date.now() - 26 * 60 * 60_000).toISOString(),
    },
  ],
};

function relativeTime(iso: string | null): string {
  if (!iso) return '';
  const diffMs = Date.now() - new Date(iso).getTime();
  const minutes = Math.floor(diffMs / 60_000);
  if (minutes < 1) return 'just now';
  if (minutes < 60) return `${minutes}m ago`;
  const hours = Math.floor(minutes / 60);
  if (hours < 24) return `${hours}h ago`;
  return `${Math.floor(hours / 24)}d ago`;
}

function statusLabel(status: ConversationStatus): string {
  switch (status) {
    case ConversationStatus.Open:
      return 'Open';
    case ConversationStatus.AwaitingOwner:
      return 'Draft ready';
    case ConversationStatus.Escalated:
      return 'Needs you';
    case ConversationStatus.Closed:
      return 'Closed';
    default:
      return 'Unknown';
  }
}

export default function InboxPage() {
  const queryClient = useQueryClient();
  const { business } = useAuth();
  const [channel, setChannel] = useState<Channel>('facebook');
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [attentionOnly, setAttentionOnly] = useState(false);
  const [query, setQuery] = useState('');
  const [draft, setDraft] = useState('');
  const [draftLanguage, setDraftLanguage] = useState<AiLanguage>(business?.preferredLanguage ?? 'banglish');
  const [actionError, setActionError] = useState<string | null>(null);
  const [editingName, setEditingName] = useState(false);
  const [nameDraft, setNameDraft] = useState('');

  const isDemoChannel = channel !== 'facebook';

  const conversationsQuery = useQuery({
    queryKey: ['conversations', attentionOnly],
    queryFn: () =>
      inboxApi.listConversations({ page: 1, pageSize: 50, requiresAttention: attentionOnly || undefined }),
    enabled: channel === 'facebook',
  });

  const conversations = isDemoChannel
    ? DEMO_CONVERSATIONS[channel].filter((c) => !attentionOnly || c.requiresOwnerAttention)
    : conversationsQuery.data?.items ?? [];
  const filtered = conversations.filter(
    (c) => !query || (c.customerName ?? '').toLowerCase().includes(query.toLowerCase()),
  );
  const selectedSummary = filtered.find((c) => c.id === selectedId) ?? filtered[0] ?? null;

  // Switching channels clears a selection that belongs to the previous one, so the chat pane
  // never briefly shows a Messenger thread's detail under an Instagram/WhatsApp header. Reset
  // during render rather than in an effect — same pattern as the draft-sync below.
  const [syncedChannel, setSyncedChannel] = useState<Channel>(channel);
  if (channel !== syncedChannel) {
    setSyncedChannel(channel);
    setSelectedId(null);
  }

  const detailQuery = useQuery({
    queryKey: ['conversation-detail', selectedSummary?.id],
    queryFn: () => inboxApi.getConversation(selectedSummary!.id),
    enabled: !!selectedSummary && !isDemoChannel,
  });

  const detail = isDemoChannel
    ? selectedSummary
      ? { conversation: selectedSummary, messages: DEMO_MESSAGES[selectedSummary.id] ?? [] }
      : undefined
    : detailQuery.data;

  // Resets the composer draft to this conversation's cached AI suggestion whenever the selection
  // changes — during render (see the same pattern in the Marketing page), not an effect.
  const [syncedId, setSyncedId] = useState<string | null>(null);
  if (detail && detail.conversation.id !== syncedId) {
    setSyncedId(detail.conversation.id);
    setDraft(detail.conversation.suggestedReply ?? '');
    setActionError(null);
    setEditingName(false);
  }

  const invalidate = () => {
    queryClient.invalidateQueries({ queryKey: ['conversations'] });
    queryClient.invalidateQueries({ queryKey: ['conversation-detail'] });
  };

  const regenerateMutation = useMutation({
    mutationFn: () => inboxApi.draftReply(selectedSummary!.id, { language: draftLanguage }),
    onSuccess: (conv) => {
      invalidate();
      setDraft(conv.suggestedReply ?? '');
      setActionError(null);
    },
    onError: (err) =>
      setActionError(err instanceof ApiError ? err.message : 'Could not draft a reply right now.'),
  });

  const sendMutation = useMutation({
    mutationFn: () => inboxApi.sendReply(selectedSummary!.id, { text: draft }),
    onSuccess: () => {
      invalidate();
      setActionError(null);
    },
    onError: (err) => setActionError(err instanceof ApiError ? err.message : 'Could not send this reply.'),
  });

  const closeMutation = useMutation({
    mutationFn: () => inboxApi.closeConversation(selectedSummary!.id),
    onSuccess: () => invalidate(),
    onError: (err) =>
      setActionError(err instanceof ApiError ? err.message : 'Could not close this conversation.'),
  });

  const deleteMutation = useMutation({
    mutationFn: () => inboxApi.deleteConversation(selectedSummary!.id),
    onSuccess: () => {
      // The selected conversation no longer exists — fall back to whatever the list picks next.
      setSelectedId(null);
      invalidate();
    },
    onError: (err) =>
      setActionError(err instanceof ApiError ? err.message : 'Could not delete this conversation.'),
  });

  // Meta's Graph API rejects the automatic profile-name lookup for most PSIDs with a generic
  // "missing permissions" error even when pages_messaging is granted (see
  // GraphMessengerProfileClient) — naming the customer by hand is the reliable path in practice.
  const setNameMutation = useMutation({
    mutationFn: (name: string) => inboxApi.setCustomerName(selectedSummary!.id, { name }),
    onSuccess: () => {
      invalidate();
      setEditingName(false);
      setActionError(null);
    },
    onError: (err) =>
      setActionError(err instanceof ApiError ? err.message : 'Could not update the customer name.'),
  });

  return (
    <div className="h-[calc(100vh-108px)] min-h-[650px] overflow-hidden rounded-2xl border border-[#e5e7ee] bg-white shadow-[0_8px_30px_rgba(24,30,50,0.04)]">
      <div className="flex h-full min-w-0">
        {/* LEFT — conversation list */}
        <aside className="flex w-[330px] shrink-0 flex-col border-r border-[#e8eaf0] bg-[#fbfbfc]">
          <div className="border-b border-[#e8eaf0] p-4">
            <div className="flex items-center justify-between">
              <div>
                <h2 className="text-sm font-bold text-[#1c2131]">Conversations</h2>
                <p className="mt-1 text-[10px] text-[#8b93a5]">{conversations.length} total</p>
              </div>
            </div>

            <div className="mt-4 flex gap-1.5">
              {CHANNEL_TABS.map((tab) => (
                <button
                  key={tab.key}
                  onClick={() => setChannel(tab.key)}
                  className={`flex items-center gap-1 whitespace-nowrap rounded-lg px-2.5 py-1.5 text-[9px] font-bold transition ${
                    channel === tab.key ? 'bg-[#5b5ce2] text-white' : 'bg-white text-[#737c8f] hover:bg-[#f0f1f5]'
                  }`}
                >
                  {tab.label}
                  {!tab.live && (
                    <span
                      className={`rounded-full px-1.5 py-0.5 text-[7px] font-bold uppercase ${
                        channel === tab.key ? 'bg-white/20 text-white' : channelTint(tab.key)
                      }`}
                    >
                      Soon
                    </span>
                  )}
                </button>
              ))}
            </div>

            <div className="mt-3 flex h-9 items-center gap-2 rounded-xl border border-[#e3e6ed] bg-white px-3">
              <input
                value={query}
                onChange={(e) => setQuery(e.target.value)}
                placeholder="Search by customer name..."
                className="w-full bg-transparent text-[11px] outline-none placeholder:text-[#a0a7b6]"
              />
            </div>

            <div className="mt-3 flex gap-1.5">
              <button
                onClick={() => setAttentionOnly(false)}
                className={`whitespace-nowrap rounded-lg px-2.5 py-1.5 text-[9px] font-bold transition ${
                  !attentionOnly ? 'bg-[#5b5ce2] text-white' : 'bg-white text-[#737c8f] hover:bg-[#f0f1f5]'
                }`}
              >
                All
              </button>
              <button
                onClick={() => setAttentionOnly(true)}
                className={`whitespace-nowrap rounded-lg px-2.5 py-1.5 text-[9px] font-bold transition ${
                  attentionOnly ? 'bg-[#5b5ce2] text-white' : 'bg-white text-[#737c8f] hover:bg-[#f0f1f5]'
                }`}
              >
                Needs you
              </button>
            </div>
          </div>

          <div className="flex-1 overflow-y-auto">
            {isDemoChannel && (
              <div className={`mx-4 mt-3 rounded-lg px-3 py-2 text-[9px] font-semibold leading-4 ${channelTint(channel)}`}>
                Preview only — {channelLabel(channel)} isn&apos;t connected yet. These are sample
                conversations showing what the inbox will look like once it is.
              </div>
            )}
            {!isDemoChannel && conversationsQuery.isLoading && (
              <p className="p-6 text-center text-[10px] text-[#9aa1b0]">Loading…</p>
            )}
            {!conversationsQuery.isLoading && filtered.length === 0 && (
              <div className="p-6 text-center">
                <p className="text-xs font-semibold text-[#656e80]">No conversations</p>
                <p className="mt-1 text-[10px] text-[#9aa1b0]">
                  {isDemoChannel
                    ? 'No preview conversations need attention right now.'
                    : 'Real conversations appear here once Messenger delivers one via the webhook.'}
                </p>
              </div>
            )}
            {filtered.map((conversation) => (
              <button
                key={conversation.id}
                onClick={() => setSelectedId(conversation.id)}
                className={`flex w-full gap-3 border-b border-[#eef0f4] px-4 py-4 text-left transition ${
                  selectedSummary?.id === conversation.id ? 'bg-white shadow-[inset_3px_0_#5b5ce2]' : 'hover:bg-white'
                }`}
              >
                <div className="grid h-9 w-9 shrink-0 place-items-center rounded-full bg-[#e9eaff] text-[10px] font-bold text-[#5557d9]">
                  {customerInitials(conversation)}
                </div>
                <div className="min-w-0 flex-1">
                  <div className="flex items-center justify-between gap-2">
                    <p className="truncate text-xs font-bold text-[#272c3c]">
                      {customerLabel(conversation)}
                    </p>
                    <span className="shrink-0 text-[9px] text-[#9aa1b0]">
                      {relativeTime(conversation.lastMessageAtUtc)}
                    </span>
                  </div>
                  <div className="mt-1 flex items-center gap-1.5">
                    <MessageCircle size={11} className="text-[#4f73d9]" />
                    <p className="truncate text-[10px] text-[#7d8699]">
                      {conversation.suggestedReply ?? 'No draft yet'}
                    </p>
                  </div>
                  <div className="mt-2">
                    <span
                      className={`rounded-full px-2 py-0.5 text-[8px] font-bold ${
                        conversation.requiresOwnerAttention
                          ? 'bg-[#fff0ef] text-[#d65353]'
                          : 'bg-[#edf8f2] text-[#1b9b61]'
                      }`}
                    >
                      {statusLabel(conversation.status)}
                    </span>
                  </div>
                </div>
              </button>
            ))}
          </div>
        </aside>

        {/* CENTER — chat */}
        <main className="flex min-w-0 flex-1 flex-col">
          {!selectedSummary ? (
            <div className="flex flex-1 items-center justify-center text-[11px] text-[#8a92a4]">
              Select a conversation to view it.
            </div>
          ) : (
            <>
              <header className="flex h-[68px] shrink-0 items-center gap-3 border-b border-[#e8eaf0] px-5">
                <div className="grid h-9 w-9 place-items-center rounded-full bg-[#e9eaff] text-[10px] font-bold text-[#5557d9]">
                  {customerInitials(selectedSummary)}
                </div>
                <div className="min-w-0 flex-1">
                  <h3 className="truncate text-xs font-bold text-[#252a3a]">
                    {customerLabel(selectedSummary)}
                  </h3>
                  <p className="mt-0.5 text-[10px] text-[#8c94a5]">
                    {statusLabel(selectedSummary.status)} · {channelLabel(channel)}
                  </p>
                </div>
                <button
                  onClick={() => closeMutation.mutate()}
                  disabled={isDemoChannel || closeMutation.isPending || selectedSummary.status === ConversationStatus.Closed}
                  className="flex items-center gap-1.5 rounded-lg border border-[#e1e4eb] px-2.5 py-1.5 text-[9px] font-bold text-[#7e8799] hover:bg-[#f5f6f9] disabled:cursor-not-allowed disabled:opacity-40"
                >
                  <X size={12} />
                  Close
                </button>
                <button
                  onClick={() => {
                    if (window.confirm('Delete this conversation permanently? This cannot be undone.')) {
                      deleteMutation.mutate();
                    }
                  }}
                  disabled={isDemoChannel || deleteMutation.isPending}
                  title="Delete conversation"
                  className="flex items-center gap-1.5 rounded-lg border border-[#e1e4eb] px-2.5 py-1.5 text-[9px] font-bold text-[#d65353] hover:bg-[#fff0ef] disabled:cursor-not-allowed disabled:opacity-40"
                >
                  <Trash2 size={12} />
                  Delete
                </button>
              </header>

              <div className="flex-1 overflow-y-auto bg-[#f8f9fb] px-5 py-6">
                <div className="mx-auto max-w-2xl space-y-4">
                  {!isDemoChannel && detailQuery.isLoading && (
                    <p className="text-center text-[10px] text-[#9aa1b0]">Loading…</p>
                  )}

                  {detail?.messages.map((message) => (
                    <MessageBubble key={message.id} message={message} />
                  ))}

                  {selectedSummary.requiresOwnerAttention && (
                    <div className="mx-auto max-w-lg rounded-2xl border border-[#f4d7d4] bg-[#fff8f7] p-4">
                      <div className="flex items-start gap-3">
                        <div className="grid h-8 w-8 shrink-0 place-items-center rounded-lg bg-[#fff0ef] text-[#d65353]">
                          <AlertTriangle size={15} />
                        </div>
                        <div>
                          <p className="text-[11px] font-bold text-[#3a2b2a]">Owner attention required</p>
                          <p className="mt-1 text-[10px] leading-5 text-[#7c6664]">
                            {selectedSummary.escalationReason ?? 'This conversation needs your review.'}
                          </p>
                        </div>
                      </div>
                    </div>
                  )}
                </div>
              </div>

              <div className="border-t border-[#e7e9ef] bg-white p-4">
                {actionError && (
                  <div className="mb-2 rounded-lg border border-[#f3d6da] bg-[#fff4f5] p-2 text-[10px] text-[#a53b49]">
                    {actionError}
                  </div>
                )}

                <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
                  <span className="text-[9px] font-bold text-[#5557d9]">
                    {isDemoChannel
                      ? `${channelLabel(channel)} isn't connected yet — sending is disabled in this preview.`
                      : 'Nothing sends until you click Send — always.'}
                  </span>
                  <div className="flex items-center gap-2">
                    <LanguageSelect
                      value={draftLanguage}
                      onChange={setDraftLanguage}
                      className="rounded-lg border border-[#e1e4eb] bg-white px-2 py-1.5 text-[9px] font-bold text-[#7e8799] outline-none"
                    />
                    <button
                      onClick={() => regenerateMutation.mutate()}
                      disabled={isDemoChannel || regenerateMutation.isPending}
                      className="flex items-center gap-1.5 text-[9px] font-bold text-[#7e8799] hover:text-[#5557d9] disabled:opacity-50"
                    >
                      <RefreshCw size={11} className={regenerateMutation.isPending ? 'animate-spin' : ''} />
                      {regenerateMutation.isPending ? 'Drafting…' : 'Regenerate AI draft'}
                    </button>
                  </div>
                </div>

                <div className="flex items-end gap-2 rounded-xl border border-[#dfe2e9] bg-[#fafbfc] p-2 focus-within:border-[#bfc1f1]">
                  <textarea
                    value={draft}
                    onChange={(e) => setDraft(e.target.value)}
                    readOnly={isDemoChannel}
                    rows={1}
                    placeholder={isDemoChannel ? `${channelLabel(channel)} messaging isn't connected yet` : 'Write or edit a reply...'}
                    className="max-h-24 min-h-[34px] flex-1 resize-none bg-transparent px-1 py-2 text-[11px] outline-none placeholder:text-[#a0a7b5]"
                  />
                  <button
                    disabled={isDemoChannel || !draft.trim() || sendMutation.isPending}
                    onClick={() => sendMutation.mutate()}
                    className="grid h-8 w-8 place-items-center rounded-lg bg-[#5b5ce2] text-white disabled:cursor-not-allowed disabled:opacity-40"
                    aria-label="Send message"
                  >
                    <Send size={14} />
                  </button>
                </div>
              </div>
            </>
          )}
        </main>

        {/* RIGHT — customer details */}
        {selectedSummary && (
          <aside className="hidden w-[270px] shrink-0 border-l border-[#e8eaf0] bg-white xl:block">
            <div className="border-b border-[#e8eaf0] p-5">
              <p className="text-[9px] font-bold uppercase tracking-[0.12em] text-[#9aa1b0]">Customer</p>
              <div className="mt-4 flex items-center gap-3">
                <div className="grid h-11 w-11 shrink-0 place-items-center rounded-full bg-[#e9eaff] text-xs font-bold text-[#5557d9]">
                  {customerInitials(selectedSummary)}
                </div>
                <div className="min-w-0 flex-1">
                  {editingName ? (
                    <div className="flex items-center gap-1.5">
                      <input
                        autoFocus
                        value={nameDraft}
                        onChange={(e) => setNameDraft(e.target.value)}
                        onKeyDown={(e) => {
                          if (e.key === 'Enter') setNameMutation.mutate(nameDraft);
                          if (e.key === 'Escape') setEditingName(false);
                        }}
                        placeholder="Customer's name"
                        className="w-full min-w-0 rounded-md border border-[#dfe2e9] px-2 py-1 text-xs font-bold text-[#252a3a] outline-none focus:border-[#bfc1f1]"
                      />
                      <button
                        onClick={() => setNameMutation.mutate(nameDraft)}
                        disabled={setNameMutation.isPending}
                        className="shrink-0 text-[9px] font-bold text-[#5557d9] disabled:opacity-50"
                      >
                        Save
                      </button>
                    </div>
                  ) : (
                    <div className="flex items-center gap-1.5">
                      <p className="truncate text-xs font-bold text-[#252a3a]">{customerLabel(selectedSummary)}</p>
                      {!isDemoChannel && (
                        <button
                          onClick={() => {
                            setNameDraft(selectedSummary.customerName ?? '');
                            setEditingName(true);
                          }}
                          aria-label="Edit customer name"
                          className="shrink-0 text-[#9aa1b0] hover:text-[#5557d9]"
                        >
                          <Pencil size={11} />
                        </button>
                      )}
                    </div>
                  )}
                  <p className="mt-1 text-[9px] text-[#8c94a5]">{channelLabel(channel)}</p>
                </div>
              </div>
            </div>

            <div className="space-y-5 p-5">
              <div>
                <p className="mb-2 text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">Status</p>
                <span
                  className={`inline-flex rounded-full px-2.5 py-1 text-[9px] font-bold ${
                    selectedSummary.requiresOwnerAttention ? 'bg-[#fff0ef] text-[#d65353]' : 'bg-[#edf8f2] text-[#1b9b61]'
                  }`}
                >
                  {statusLabel(selectedSummary.status)}
                </span>
              </div>

              <div>
                <p className="mb-2 text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">Product</p>
                <div className="rounded-xl border border-[#e8eaf0] p-3">
                  <p className="text-[10px] font-bold text-[#31374a]">
                    {selectedSummary.productName ?? 'Not linked to a product'}
                  </p>
                  {!selectedSummary.productName && (
                    <p className="mt-1 text-[9px] text-[#9aa1b0]">
                      DMs aren&apos;t automatically matched to a product yet.
                    </p>
                  )}
                </div>
              </div>

              {selectedSummary.draftConfidence !== null && (
                <div>
                  <p className="mb-2 text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">
                    Draft confidence
                  </p>
                  <p className="text-[10px] font-bold text-[#31374a]">
                    {Math.round((selectedSummary.draftConfidence ?? 0) * 100)}%
                  </p>
                </div>
              )}

              <div className="rounded-xl bg-[#f8f9fb] p-3">
                <div className="flex items-start gap-2">
                  <Bot size={14} className="mt-0.5 text-[#5557d9]" />
                  <p className="text-[9px] leading-4 text-[#7c8598]">
                    Suggest-only, always. The AI drafts a reply and this business never auto-sends —
                    every message here went out because you clicked Send.
                  </p>
                </div>
              </div>
            </div>
          </aside>
        )}
      </div>
    </div>
  );
}

function MessageBubble({ message }: { message: MessageResponse }) {
  const mine = message.author !== MessageAuthor.Customer;

  return (
    <div className={`flex ${mine ? 'justify-end' : 'justify-start'}`}>
      <div className={`max-w-[75%] ${mine ? 'items-end' : 'items-start'} flex flex-col`}>
        {message.author === MessageAuthor.Ai && (
          <span className="mb-1 flex items-center gap-1 text-[8px] font-bold text-[#777fe1]">
            <Sparkles size={9} />
            AI-drafted
          </span>
        )}
        {message.author === MessageAuthor.Owner && (
          <span className="mb-1 flex items-center gap-1 text-[8px] font-bold text-[#7c8495]">
            <UserRound size={9} />
            You
          </span>
        )}

        <div
          className={`rounded-2xl px-3.5 py-2.5 text-[11px] leading-5 ${
            message.author === MessageAuthor.Customer
              ? 'rounded-tl-md bg-white text-[#4f586b] shadow-sm'
              : 'rounded-tr-md bg-[#5b5ce2] text-white'
          }`}
        >
          {message.text}
        </div>

        <span className="mt-1 text-[8px] text-[#a0a7b5]">{new Date(message.sentAtUtc).toLocaleTimeString()}</span>
      </div>
    </div>
  );
}
