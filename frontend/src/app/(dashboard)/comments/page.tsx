"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  Check,
  CheckCircle2,
  MessageCircle,
  RefreshCw,
  Search,
  ShieldAlert,
  Sparkles,
  X,
} from "lucide-react";
import { useState } from "react";
import { LanguageSelect } from "@/components/LanguageSelect";
import { UsageMeter } from "@/components/UI";
import { ApiError } from "@/lib/api/client";
import * as commentsApi from "@/lib/api/comments";
import * as usageApi from "@/lib/api/usage";
import { useAuth } from "@/lib/auth/AuthProvider";
import { CommentIntent, CommentStatus, type AiLanguage, type CommentResponse } from "@/types/api";

function relativeTime(iso: string): string {
  const diffMs = Date.now() - new Date(iso).getTime();
  const minutes = Math.floor(diffMs / 60_000);
  if (minutes < 1) return "just now";
  if (minutes < 60) return `${minutes} min ago`;
  const hours = Math.floor(minutes / 60);
  if (hours < 24) return `${hours} hr ago`;
  return `${Math.floor(hours / 24)}d ago`;
}

function initialsFor(name: string | null): string {
  if (!name) return "?";
  return name
    .split(" ")
    .map((part) => part[0])
    .filter(Boolean)
    .slice(0, 2)
    .join("")
    .toUpperCase();
}

function intentLabel(intent: CommentIntent): string {
  switch (intent) {
    case CommentIntent.Price:
      return "Price";
    case CommentIntent.Availability:
      return "Availability";
    case CommentIntent.Delivery:
      return "Delivery";
    case CommentIntent.OrderRequest:
      return "Order request";
    case CommentIntent.Complaint:
      return "Complaint";
    case CommentIntent.Ambiguous:
      return "Ambiguous";
    case CommentIntent.Other:
      return "Other";
    default:
      return "Unclassified";
  }
}

function intentTone(intent: CommentIntent): string {
  if (intent === CommentIntent.Complaint) return "bg-[#fff0ef] text-[#d65353]";
  if ([CommentIntent.Price, CommentIntent.Availability, CommentIntent.Delivery, CommentIntent.OrderRequest].includes(intent)) {
    return "bg-[#f0f0ff] text-[#5557d9]";
  }
  return "bg-[#edf8f2] text-[#1b9b61]";
}

function statusLabel(status: CommentStatus): string {
  switch (status) {
    case CommentStatus.Received:
      return "Received";
    case CommentStatus.AutoReplied:
      return "AI replied";
    case CommentStatus.FlaggedForOwner:
      return "Needs you";
    case CommentStatus.OwnerReplied:
      return "You replied";
    case CommentStatus.Ignored:
      return "Ignored";
    default:
      return "Unknown";
  }
}

function statusTone(status: CommentStatus): string {
  switch (status) {
    case CommentStatus.AutoReplied:
    case CommentStatus.OwnerReplied:
      return "bg-[#edf8f2] text-[#1b9b61]";
    case CommentStatus.FlaggedForOwner:
      return "bg-[#fff0ef] text-[#d65353]";
    case CommentStatus.Ignored:
      return "bg-[#f3f4f7] text-[#697386]";
    default:
      return "bg-[#fff7e8] text-[#b97809]";
  }
}

export default function CommentsPage() {
  const queryClient = useQueryClient();
  const { business } = useAuth();
  const [filter, setFilter] = useState<"All" | "NeedsYou" | "Handled">("All");
  const [query, setQuery] = useState("");
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [reply, setReply] = useState("");
  const [replyLanguage, setReplyLanguage] = useState<AiLanguage>(business?.preferredLanguage ?? "banglish");
  const [actionError, setActionError] = useState<string | null>(null);

  const commentsQuery = useQuery({
    queryKey: ["comments"],
    queryFn: () => commentsApi.listComments({ pageSize: 50 }),
  });

  const usageQuery = useQuery({
    queryKey: ["usage-summary"],
    queryFn: usageApi.getSummary,
  });

  const all = commentsQuery.data?.items ?? [];

  const visible = all.filter((item) => {
    if (filter === "NeedsYou" && item.status !== CommentStatus.FlaggedForOwner) return false;
    if (filter === "Handled" && item.status !== CommentStatus.AutoReplied && item.status !== CommentStatus.OwnerReplied) {
      return false;
    }

    if (!query) return true;
    const haystack = `${item.authorName ?? ""} ${item.text} ${item.productName ?? ""}`.toLowerCase();
    return haystack.includes(query.toLowerCase());
  });

  const active = visible.find((item) => item.id === selectedId) ?? visible[0] ?? null;

  // Reset the reply box to this comment's suggestion whenever the selection changes — during
  // render (same pattern as Inbox/Marketing), not an effect.
  const [syncedId, setSyncedId] = useState<string | null>(null);
  if (active && active.id !== syncedId) {
    setSyncedId(active.id);
    setReply(active.sentReply ?? active.suggestedReply ?? "");
    setActionError(null);
  }

  const invalidate = () => queryClient.invalidateQueries({ queryKey: ["comments"] });

  const replyMutation = useMutation({
    mutationFn: (vars: { id: string; text: string }) => commentsApi.replyToComment(vars.id, { text: vars.text }),
    onSuccess: () => {
      invalidate();
      setActionError(null);
    },
    onError: (err) => setActionError(err instanceof ApiError ? err.message : "Could not send this reply."),
  });

  const ignoreMutation = useMutation({
    mutationFn: (id: string) => commentsApi.ignoreComment(id),
    onSuccess: () => {
      invalidate();
      setActionError(null);
    },
    onError: (err) => setActionError(err instanceof ApiError ? err.message : "Could not dismiss this comment."),
  });

  const reclassifyMutation = useMutation({
    mutationFn: (vars: { id: string; language: AiLanguage }) =>
      commentsApi.reclassifyComment(vars.id, { language: vars.language }),
    onSuccess: (updated) => {
      invalidate();
      queryClient.invalidateQueries({ queryKey: ["usage-summary"] });
      setReply(updated.suggestedReply ?? "");
      setActionError(null);
    },
    onError: (err) => setActionError(err instanceof ApiError ? err.message : "Could not regenerate this reply."),
  });

  const handledCount = all.filter(
    (c) => c.status === CommentStatus.AutoReplied || c.status === CommentStatus.OwnerReplied,
  ).length;
  const needsYouCount = all.filter((c) => c.status === CommentStatus.FlaggedForOwner).length;
  const isResolved = active
    ? active.status === CommentStatus.AutoReplied ||
      active.status === CommentStatus.OwnerReplied ||
      active.status === CommentStatus.Ignored
    : false;

  return (
    <div className="space-y-5">
      <section className="rounded-2xl border border-[#e6e8f0] bg-white p-5">
        <div className="flex flex-col gap-4 lg:flex-row lg:items-center lg:justify-between">
          <div className="flex items-center gap-2">
            <div className="grid h-9 w-9 place-items-center rounded-xl bg-[#f0f0ff] text-[#5557d9]">
              <MessageCircle size={17} />
            </div>
            <div>
              <h2 className="text-sm font-bold text-[#1d2232]">Comments</h2>
              <p className="mt-0.5 text-[10px] text-[#8a92a4]">AI classifies comments and escalates risky ones.</p>
            </div>
          </div>

          <div className="flex items-center gap-2">
            <div className="rounded-xl bg-[#edf8f2] px-3 py-2">
              <p className="text-[9px] text-[#6e788b]">AI handled</p>
              <p className="mt-0.5 text-sm font-bold text-[#1b9b61]">{handledCount}</p>
            </div>
            <div className="rounded-xl bg-[#fff0ef] px-3 py-2">
              <p className="text-[9px] text-[#6e788b]">Need you</p>
              <p className="mt-0.5 text-sm font-bold text-[#d65353]">{needsYouCount}</p>
            </div>
          </div>
        </div>
      </section>

      <section className="rounded-2xl border border-[#e6e8f0] bg-white p-4">
        <div className="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">
          <div className="flex gap-1.5 overflow-x-auto">
            {(
              [
                { key: "All", label: "All" },
                { key: "NeedsYou", label: "Needs you" },
                { key: "Handled", label: "Handled" },
              ] as const
            ).map((item) => (
              <button
                key={item.key}
                onClick={() => setFilter(item.key)}
                className={`whitespace-nowrap rounded-lg px-3 py-2 text-[10px] font-bold transition ${
                  filter === item.key ? "bg-[#5b5ce2] text-white" : "bg-[#f7f8fa] text-[#737c8f] hover:bg-[#eef0f5]"
                }`}
              >
                {item.label}
              </button>
            ))}
          </div>

          <div className="flex h-9 w-full items-center gap-2 rounded-xl border border-[#e2e5eb] bg-[#fafbfc] px-3 sm:w-[240px]">
            <Search size={14} className="text-[#9aa1b0]" />
            <input
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              placeholder="Search comments..."
              className="w-full bg-transparent text-[10px] outline-none placeholder:text-[#a0a7b6]"
            />
          </div>
        </div>
      </section>

      <section className="grid min-h-[620px] overflow-hidden rounded-2xl border border-[#e6e8f0] bg-white lg:grid-cols-[360px_1fr]">
        <div className="border-b border-[#e8eaf0] lg:border-b-0 lg:border-r">
          <div className="flex items-center justify-between border-b border-[#eef0f4] px-4 py-3">
            <div>
              <p className="text-xs font-bold text-[#272c3c]">Incoming comments</p>
              <p className="mt-0.5 text-[9px] text-[#969eae]">{visible.length} visible</p>
            </div>
          </div>

          <div className="max-h-[620px] overflow-y-auto">
            {commentsQuery.isLoading && (
              <p className="p-8 text-center text-[10px] text-[#9aa1b0]">Loading…</p>
            )}
            {!commentsQuery.isLoading && visible.length === 0 ? (
              <div className="p-8 text-center">
                <CheckCircle2 size={25} className="mx-auto text-[#1b9b61]" />
                <p className="mt-3 text-xs font-bold text-[#303649]">No comments found</p>
                <p className="mt-1 text-[10px] text-[#939bab]">
                  Real comments appear here once a customer comments on a published post.
                </p>
              </div>
            ) : (
              visible.map((item) => (
                <button
                  key={item.id}
                  onClick={() => setSelectedId(item.id)}
                  className={`w-full border-b border-[#eef0f4] px-4 py-4 text-left transition ${
                    active?.id === item.id ? "bg-[#fafaff] shadow-[inset_3px_0_#5b5ce2]" : "hover:bg-[#fafbfc]"
                  }`}
                >
                  <div className="flex gap-3">
                    <Avatar initials={initialsFor(item.authorName)} />
                    <div className="min-w-0 flex-1">
                      <div className="flex items-center justify-between gap-2">
                        <p className="truncate text-xs font-bold text-[#272c3c]">{item.authorName ?? "Customer"}</p>
                        <span className="shrink-0 text-[9px] text-[#a0a7b5]">{relativeTime(item.receivedAtUtc)}</span>
                      </div>
                      <p className="mt-1 text-[9px] text-[#969eae]">{item.productName ?? "No product linked"}</p>
                      <p className="mt-2 line-clamp-2 text-[10px] leading-4 text-[#626b7d]">{item.text}</p>
                      <div className="mt-3 flex items-center justify-between">
                        <span className={`rounded-full px-2.5 py-1 text-[8px] font-bold ${intentTone(item.intent)}`}>
                          {intentLabel(item.intent)}
                        </span>
                        <span className={`rounded-full px-2 py-0.5 text-[8px] font-bold ${statusTone(item.status)}`}>
                          {statusLabel(item.status)}
                        </span>
                      </div>
                    </div>
                  </div>
                </button>
              ))
            )}
          </div>
        </div>

        <div className="flex min-w-0 flex-col">
          {!active ? (
            <div className="flex flex-1 items-center justify-center text-[11px] text-[#8a92a4]">
              Select a comment to view it.
            </div>
          ) : (
            <>
              <div className="flex items-center gap-3 border-b border-[#e8eaf0] px-5 py-4">
                <Avatar initials={initialsFor(active.authorName)} />
                <div className="min-w-0 flex-1">
                  <div className="flex items-center gap-2">
                    <h3 className="truncate text-sm font-bold text-[#252a3a]">{active.authorName ?? "Customer"}</h3>
                    <span className="rounded-full bg-[#f0f0ff] px-2 py-0.5 text-[8px] font-bold text-[#5557d9]">
                      Facebook
                    </span>
                  </div>
                  <p className="mt-1 text-[9px] text-[#929aaa]">Commented on {active.productName ?? "a post"}</p>
                </div>
              </div>

              <div className="flex-1 overflow-y-auto bg-[#f8f9fb] p-5">
                <div className="mx-auto max-w-2xl space-y-5">
                  <div>
                    <p className="mb-2 text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">
                      Customer comment
                    </p>
                    <div className="rounded-2xl rounded-tl-md bg-white p-4 shadow-sm">
                      <div className="flex gap-3">
                        <Avatar initials={initialsFor(active.authorName)} />
                        <div className="min-w-0 flex-1">
                          <div className="flex items-center justify-between">
                            <p className="text-[10px] font-bold text-[#303649]">{active.authorName ?? "Customer"}</p>
                            <span className="text-[9px] text-[#a0a7b5]">{relativeTime(active.receivedAtUtc)}</span>
                          </div>
                          <p className="mt-3 text-xs leading-6 text-[#4f586b]">{active.text}</p>
                        </div>
                      </div>
                    </div>
                  </div>

                  <div className="rounded-2xl border border-[#e4e6ed] bg-white p-4">
                    <div className="flex items-center justify-between">
                      <div className="flex items-center gap-2">
                        <div className="grid h-8 w-8 place-items-center rounded-lg bg-[#f0f0ff] text-[#5557d9]">
                          <Sparkles size={14} />
                        </div>
                        <div>
                          <p className="text-[10px] font-bold text-[#303649]">AI classification</p>
                          <p className="text-[9px] text-[#969eae]">Automatically analyzed</p>
                        </div>
                      </div>
                      <span className={`rounded-full px-2.5 py-1 text-[8px] font-bold ${intentTone(active.intent)}`}>
                        {intentLabel(active.intent)}
                      </span>
                    </div>

                    <div className="mt-4 grid gap-3 sm:grid-cols-2">
                      <ClassificationMetric label="Intent" value={intentLabel(active.intent)} />
                      <ClassificationMetric
                        label="Confidence"
                        value={active.intentConfidence !== null ? `${Math.round(active.intentConfidence * 100)}%` : "—"}
                      />
                    </div>
                  </div>

                  {active.status === CommentStatus.FlaggedForOwner && (
                    <div className="rounded-2xl border border-[#f1d6d3] bg-[#fff8f7] p-4">
                      <div className="flex gap-3">
                        <div className="grid h-8 w-8 shrink-0 place-items-center rounded-lg bg-[#fff0ef] text-[#d65353]">
                          <ShieldAlert size={15} />
                        </div>
                        <div>
                          <p className="text-[10px] font-bold text-[#4a302e]">Auto-reply blocked</p>
                          <p className="mt-1 text-[10px] leading-5 text-[#806967]">
                            This comment was flagged for your review — the AI has prepared a reply below but has not
                            posted it. Send it as-is, edit it first, or dismiss the comment.
                          </p>
                        </div>
                      </div>
                    </div>
                  )}

                  <div className="rounded-2xl border border-[#dddffb] bg-white p-4 shadow-sm">
                    <div className="flex items-center justify-between">
                      <div className="flex items-center gap-2">
                        <div className="grid h-8 w-8 place-items-center rounded-lg bg-[#f0f0ff] text-[#5557d9]">
                          <Sparkles size={14} />
                        </div>
                        <div>
                          <p className="text-[10px] font-bold text-[#303649]">
                            {isResolved ? "Reply" : "AI suggested reply"}
                          </p>
                          <p className="text-[9px] text-[#969eae]">
                            {isResolved ? "This comment is resolved" : "Review before sending"}
                          </p>
                        </div>
                      </div>
                    </div>

                    {isResolved ? (
                      <div className="mt-4 rounded-xl bg-[#f8f8ff] p-4">
                        <p className="text-[11px] leading-5 text-[#4f586b]">
                          {active.status === CommentStatus.Ignored ? "Dismissed — no reply was sent." : `"${reply}"`}
                        </p>
                      </div>
                    ) : (
                      <textarea
                        value={reply}
                        onChange={(e) => setReply(e.target.value)}
                        rows={4}
                        placeholder="Write a reply..."
                        className="mt-4 w-full resize-none rounded-xl border border-[#dfe2e9] bg-[#fafbfc] p-3 text-[11px] leading-5 text-[#4f586b] outline-none focus:border-[#bfc1f1]"
                      />
                    )}

                    {actionError && (
                      <div className="mt-3 rounded-lg border border-[#f3d6da] bg-[#fff4f5] p-2 text-[10px] text-[#a53b49]">
                        {actionError}
                      </div>
                    )}

                    {!isResolved && (
                      <div className="mt-4 flex flex-wrap gap-2">
                        <button
                          onClick={() => replyMutation.mutate({ id: active.id, text: reply })}
                          disabled={!reply.trim() || replyMutation.isPending}
                          className="inline-flex items-center gap-2 rounded-lg bg-[#5b5ce2] px-4 py-2 text-[10px] font-bold text-white hover:bg-[#4f51d8] disabled:cursor-not-allowed disabled:opacity-40"
                        >
                          <Check size={13} />
                          {replyMutation.isPending ? "Sending…" : "Send reply"}
                        </button>

                        <button
                          onClick={() => ignoreMutation.mutate(active.id)}
                          disabled={ignoreMutation.isPending}
                          className="inline-flex items-center gap-2 rounded-lg border border-[#e1e4eb] bg-white px-4 py-2 text-[10px] font-bold text-[#687286] hover:bg-[#f7f8fa] disabled:opacity-40"
                        >
                          <X size={13} />
                          Dismiss
                        </button>

                        <LanguageSelect
                          value={replyLanguage}
                          onChange={setReplyLanguage}
                          className="rounded-lg border border-[#e1e4eb] bg-white px-2 py-2 text-[10px] font-bold text-[#687286] outline-none"
                        />
                        <button
                          onClick={() => reclassifyMutation.mutate({ id: active.id, language: replyLanguage })}
                          disabled={reclassifyMutation.isPending}
                          className="inline-flex items-center gap-2 rounded-lg border border-[#e1e4eb] bg-white px-4 py-2 text-[10px] font-bold text-[#687286] hover:bg-[#f7f8fa] disabled:opacity-40"
                        >
                          <RefreshCw size={13} className={reclassifyMutation.isPending ? "animate-spin" : ""} />
                          {reclassifyMutation.isPending ? "Regenerating…" : "Regenerate"}
                        </button>
                      </div>
                    )}

                    {usageQuery.data && (
                      <div className="mt-4">
                        <UsageMeter
                          label="AI classifications"
                          used={usageQuery.data.commentClassifications.used}
                          limit={usageQuery.data.commentClassifications.limit}
                        />
                      </div>
                    )}
                  </div>
                </div>
              </div>

              <div className="border-t border-[#e7e9ef] bg-white px-5 py-3">
                <div className="flex items-center justify-between">
                  <div className="flex items-center gap-2">
                    <div className="h-1.5 w-1.5 rounded-full bg-[#1b9b61]" />
                    <span className="text-[9px] text-[#858da0]">AI moderation is active</span>
                  </div>
                  <span className="text-[9px] text-[#a0a7b5]">Owner approval required for flagged replies</span>
                </div>
              </div>
            </>
          )}
        </div>
      </section>
    </div>
  );
}

function Avatar({ initials }: { initials: string }) {
  return (
    <div className="grid h-9 w-9 shrink-0 place-items-center rounded-full bg-[#e9eaff] text-[10px] font-bold text-[#5557d9]">
      {initials}
    </div>
  );
}

function ClassificationMetric({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-xl bg-[#f8f9fb] p-3">
      <p className="text-[9px] text-[#929aaa]">{label}</p>
      <p className="mt-1 text-[10px] font-bold text-[#444b5e]">{value}</p>
    </div>
  );
}
