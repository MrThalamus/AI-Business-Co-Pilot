"use client";

import { useQuery } from "@tanstack/react-query";
import {
  ArrowRight,
  Check,
  ChevronRight,
  MessageSquareText,
  Package,
  RefreshCw,
  Sparkles,
  TrendingUp,
  TriangleAlert,
  Upload,
  Users,
} from "lucide-react";
import Link from "next/link";
import { useAuth } from "@/lib/auth/AuthProvider";
import * as analyticsApi from "@/lib/api/analytics";
import * as inboxApi from "@/lib/api/inbox";
import * as negotiationsApi from "@/lib/api/negotiations";
import * as postsApi from "@/lib/api/posts";
import * as restockApi from "@/lib/api/restock";
import { NegotiationStatus, PostStatus, StockStatus } from "@/types/api";

type AttentionItem = {
  key: string;
  type: "approval" | "risk" | "message" | "restock";
  title: string;
  detail: string;
  timeIso: string | null;
  href: string;
};

function relativeTime(iso: string | null): string {
  if (!iso) return "";
  const diffMs = Date.now() - new Date(iso).getTime();
  const minutes = Math.floor(diffMs / 60000);
  if (minutes < 1) return "just now";
  if (minutes < 60) return `${minutes} min ago`;
  const hours = Math.floor(minutes / 60);
  if (hours < 24) return `${hours} hr ago`;
  return `${Math.floor(hours / 24)}d ago`;
}

function greeting(): string {
  const hour = new Date().getHours();
  if (hour < 12) return "Good morning";
  if (hour < 17) return "Good afternoon";
  return "Good evening";
}

export default function OverviewPage() {
  const { business } = useAuth();

  const postsQuery = useQuery({
    queryKey: ["posts", "awaiting-approval"],
    queryFn: () => postsApi.listPosts({ status: PostStatus.AwaitingApproval, pageSize: 20 }),
  });

  const escalatedQuery = useQuery({
    queryKey: ["negotiations", "escalated"],
    queryFn: () => negotiationsApi.listNegotiations({ status: NegotiationStatus.EscalatedBelowFloor, pageSize: 20 }),
  });

  const activeNegotiationsQuery = useQuery({
    queryKey: ["negotiations", "active"],
    queryFn: () => negotiationsApi.listNegotiations({ status: NegotiationStatus.Active, pageSize: 50 }),
  });

  const attentionConversationsQuery = useQuery({
    queryKey: ["conversations", "needs-attention"],
    queryFn: () => inboxApi.listConversations({ requiresAttention: true, pageSize: 20 }),
  });

  const restockPendingQuery = useQuery({
    queryKey: ["restock", "pending"],
    queryFn: () => restockApi.getPending(),
  });

  const summaryQuery = useQuery({
    queryKey: ["analytics", "summary"],
    queryFn: () => analyticsApi.getSummary(),
  });

  const productGrowthQuery = useQuery({
    queryKey: ["analytics", "products", "top"],
    queryFn: () => analyticsApi.listProductGrowth({ pageSize: 5 }),
  });

  const items: AttentionItem[] = [
    ...(postsQuery.data?.items ?? []).map(
      (p): AttentionItem => ({
        key: `post:${p.id}`,
        type: "approval",
        title: "Product post is ready",
        detail: `${p.productName ?? "Untitled product"} · AI-generated caption`,
        timeIso: p.updatedAtUtc,
        href: "/marketing",
      }),
    ),
    ...(escalatedQuery.data?.items ?? []).map(
      (n): AttentionItem => ({
        key: `negotiation:${n.id}`,
        type: "risk",
        title: "Negotiation reached the price floor",
        detail: `${n.productName} · Customer offered ৳${n.customerOfferPrice?.toLocaleString() ?? "—"}`,
        timeIso: n.escalatedAtUtc ?? n.createdAtUtc,
        href: "/negotiations",
      }),
    ),
    ...(attentionConversationsQuery.data?.items ?? []).map(
      (c): AttentionItem => ({
        key: `conversation:${c.id}`,
        type: "message",
        title: `${c.customerName ?? "A customer"} needs your reply`,
        detail: c.escalationReason ?? c.suggestedReply ?? "Open the conversation to reply",
        timeIso: c.lastMessageAtUtc,
        href: "/inbox",
      }),
    ),
    ...(restockPendingQuery.data ?? []).map(
      (r): AttentionItem => ({
        key: `restock:${r.productId}`,
        type: "restock",
        title: "Restock notification ready to send",
        detail: `${r.productName} · ${r.pendingCount} customer${r.pendingCount === 1 ? "" : "s"} waiting`,
        timeIso: null,
        href: "/restock",
      }),
    ),
  ];

  const isLoading =
    postsQuery.isLoading ||
    escalatedQuery.isLoading ||
    attentionConversationsQuery.isLoading ||
    restockPendingQuery.isLoading;

  const summary = summaryQuery.data;
  const inquiriesLast7Days = summary ? summary.dmInquiriesLast7Days + summary.commentInquiriesLast7Days : null;
  const conversionRate =
    summary && summary.totalNegotiations > 0
      ? Math.round((summary.negotiationsAgreedCount / summary.totalNegotiations) * 100)
      : null;
  const totalInquiries = summary ? summary.totalDmInquiries + summary.totalCommentInquiries : null;
  const restockWaitingTotal = (restockPendingQuery.data ?? []).reduce((sum, r) => sum + r.pendingCount, 0);
  const restockTopProduct = (restockPendingQuery.data ?? [])[0]?.productName ?? null;

  return (
    <div className="space-y-6">
      <section className="overflow-hidden rounded-3xl border border-[#e6e8f0] bg-white">
        <div className="relative p-6 md:p-7">
          <div className="absolute right-0 top-0 h-40 w-40 rounded-full bg-[#eeeeff] blur-3xl" />
          <div className="relative flex flex-col gap-5 md:flex-row md:items-end md:justify-between">
            <div>
              <div className="mb-2 inline-flex items-center gap-2 rounded-full bg-[#f0f0ff] px-3 py-1.5 text-[11px] font-bold text-[#5557d9]">
                <Sparkles size={13} />
                AI Copilot active
              </div>
              <h2 className="text-2xl font-bold tracking-tight text-[#171b2c] md:text-3xl">
                {greeting()}, {business?.ownerName ?? "there"}.
              </h2>
              <p className="mt-2 max-w-xl text-sm leading-6 text-[#747d91]">
                Your routine customer work is being handled. Here are the decisions that still need you today.
              </p>
            </div>
            <Link
              href="/marketing"
              className="inline-flex items-center justify-center gap-2 rounded-xl bg-[#5b5ce2] px-4 py-3 text-xs font-bold text-white shadow-sm transition hover:bg-[#4f51d8]"
            >
              <Upload size={15} />
              Create product post
            </Link>
          </div>
        </div>
      </section>

      <section className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        <MetricCard
          icon={<MessageSquareText size={18} />}
          label="New inquiries"
          value={inquiriesLast7Days === null ? "—" : String(inquiriesLast7Days)}
          note="last 7 days"
        />
        <MetricCard
          icon={<TrendingUp size={18} />}
          label="Deals closed"
          value={summary ? String(summary.negotiationsAgreedCount) : "—"}
          note={summary ? `of ${summary.totalNegotiations} negotiations` : ""}
        />
        <MetricCard
          icon={<TriangleAlert size={18} />}
          label="Needs your attention"
          value={String(items.length)}
          note="across conversations"
          danger={items.length > 0}
        />
        <MetricCard
          icon={<RefreshCw size={18} />}
          label="Restock signals"
          value={String(restockPendingQuery.data?.length ?? 0)}
          note={restockWaitingTotal > 0 ? `${restockWaitingTotal} customers waiting` : "none pending"}
        />
      </section>

      <section className="grid gap-5 xl:grid-cols-[1.35fr_.85fr]">
        <div className="rounded-2xl border border-[#e6e8f0] bg-white">
          <div className="flex items-center justify-between border-b border-[#eef0f5] px-5 py-4">
            <div>
              <h3 className="text-sm font-bold text-[#1d2232]">Needs your attention</h3>
              <p className="mt-0.5 text-[11px] text-[#8a92a4]">AI has handled the routine work.</p>
            </div>
            <Link href="/approvals" className="text-[11px] font-bold text-[#5557d9] hover:underline">
              View all
            </Link>
          </div>

          <div className="divide-y divide-[#f0f1f5]">
            {isLoading ? (
              <div className="p-8 text-center text-xs text-[#8a92a4]">Loading…</div>
            ) : items.length === 0 ? (
              <div className="p-8 text-center">
                <div className="mx-auto grid h-10 w-10 place-items-center rounded-full bg-[#eaf8f1] text-[#1b9b61]">
                  <Check size={18} />
                </div>
                <p className="mt-3 text-sm font-bold">You&apos;re all caught up.</p>
                <p className="mt-1 text-xs text-[#8a92a4]">The Copilot is handling the routine work.</p>
              </div>
            ) : (
              items.slice(0, 6).map((item) => (
                <div key={item.key} className="group flex items-center gap-3 px-5 py-4">
                  <ActionIcon type={item.type} />
                  <div className="min-w-0 flex-1">
                    <div className="flex flex-wrap items-center gap-2">
                      <p className="text-xs font-bold text-[#252a3b]">{item.title}</p>
                      {item.type === "risk" && (
                        <span className="rounded-full bg-[#fff0ef] px-2 py-0.5 text-[9px] font-bold text-[#d65353]">
                          Owner approval
                        </span>
                      )}
                    </div>
                    <p className="mt-1 truncate text-[11px] text-[#858da0]">{item.detail}</p>
                  </div>
                  {item.timeIso && (
                    <span className="hidden text-[10px] text-[#a0a7b5] sm:block">{relativeTime(item.timeIso)}</span>
                  )}
                  <Link href={item.href} className="rounded-lg p-2 text-[#7c8598] hover:bg-[#f5f6fa] hover:text-[#5557d9]">
                    <ChevronRight size={16} />
                  </Link>
                </div>
              ))
            )}
          </div>
        </div>

        <div className="rounded-2xl border border-[#e6e8f0] bg-white">
          <div className="flex items-center justify-between border-b border-[#eef0f5] px-5 py-4">
            <div>
              <h3 className="text-sm font-bold text-[#1d2232]">Growth snapshot</h3>
              <p className="mt-0.5 text-[11px] text-[#8a92a4]">All-time totals</p>
            </div>
            <Link href="/analytics" className="text-[11px] font-bold text-[#5557d9] hover:underline">
              Analytics
            </Link>
          </div>
          <div className="p-5">
            <div className="flex items-end justify-between">
              <div>
                <p className="text-3xl font-bold tracking-tight text-[#171b2c]">
                  {totalInquiries === null ? "—" : totalInquiries.toLocaleString()}
                </p>
                <p className="mt-1 text-[11px] text-[#8a92a4]">total inquiries handled</p>
              </div>
              <div className="rounded-xl bg-[#edf8f2] p-2.5 text-[#1b9b61]">
                <TrendingUp size={18} />
              </div>
            </div>
            <div className="mt-5 grid grid-cols-3 gap-2">
              <Stat label="Inquiries" value={totalInquiries === null ? "—" : String(totalInquiries)} />
              <Stat label="Deals closed" value={summary ? String(summary.negotiationsAgreedCount) : "—"} />
              <Stat label="Conversion" value={conversionRate === null ? "—" : `${conversionRate}%`} />
            </div>
            {summary && summary.staleProductCount > 0 && (
              <Link
                href="/analytics"
                className="mt-4 flex items-center justify-between rounded-xl bg-[#fff7e8] px-3 py-2.5 text-[11px] font-semibold text-[#b97809] hover:bg-[#fef2d9]"
              >
                {summary.staleProductCount} product{summary.staleProductCount === 1 ? "" : "s"} getting no inquiries
                <ArrowRight size={13} />
              </Link>
            )}
          </div>
        </div>
      </section>

      <section className="rounded-2xl border border-[#e6e8f0] bg-white">
        <div className="flex flex-col gap-3 border-b border-[#eef0f5] px-5 py-4 sm:flex-row sm:items-center sm:justify-between">
          <div>
            <h3 className="text-sm font-bold text-[#1d2232]">Product health</h3>
            <p className="mt-0.5 text-[11px] text-[#8a92a4]">Top products by inquiries.</p>
          </div>
          <Link href="/products" className="inline-flex items-center gap-1 text-[11px] font-bold text-[#5557d9] hover:underline">
            View products <ArrowRight size={13} />
          </Link>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full min-w-[680px] text-left">
            <thead>
              <tr className="border-b border-[#f0f1f5] text-[10px] font-bold uppercase tracking-[0.12em] text-[#9aa1b2]">
                <th className="px-5 py-3">Product</th>
                <th className="px-5 py-3">Inquiries</th>
                <th className="px-5 py-3">Sales</th>
                <th className="px-5 py-3">Conversion</th>
                <th className="px-5 py-3">Stock</th>
                <th className="px-5 py-3">Status</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#f0f1f5]">
              {(productGrowthQuery.data?.items ?? []).map((product) => {
                const rate =
                  product.inquiryToSaleRatio !== null ? Math.round(product.inquiryToSaleRatio * 100) : null;
                const status = product.isStale
                  ? "Stale"
                  : product.stockStatus === StockStatus.OutOfStock
                    ? "Restock"
                    : "Healthy";

                return (
                  <tr key={product.productId} className="text-xs">
                    <td className="px-5 py-4 font-bold text-[#252a3b]">{product.productName}</td>
                    <td className="px-5 py-4 text-[#687286]">{product.totalInquiryCount}</td>
                    <td className="px-5 py-4 text-[#687286]">{product.saleCount}</td>
                    <td className="px-5 py-4">
                      <div className="flex items-center gap-2">
                        <div className="h-1.5 w-16 overflow-hidden rounded-full bg-[#eef0f5]">
                          <div className="h-full rounded-full bg-[#5b5ce2]" style={{ width: `${rate ?? 0}%` }} />
                        </div>
                        <span className="font-semibold text-[#596276]">{rate === null ? "—" : `${rate}%`}</span>
                      </div>
                    </td>
                    <td className="px-5 py-4">
                      <span className={product.stockStatus === StockStatus.OutOfStock ? "font-bold text-[#d65353]" : "text-[#687286]"}>
                        {product.stockStatus === StockStatus.OutOfStock ? "Out of stock" : "In stock"}
                      </span>
                    </td>
                    <td className="px-5 py-4">
                      <Status status={status} />
                    </td>
                  </tr>
                );
              })}
              {!productGrowthQuery.isLoading && (productGrowthQuery.data?.items.length ?? 0) === 0 && (
                <tr>
                  <td colSpan={6} className="px-5 py-8 text-center text-xs text-[#8a92a4]">
                    No product activity yet.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </section>

      <section className="grid gap-5 md:grid-cols-3">
        <QuickCard
          href="/inbox"
          icon={<Users size={18} />}
          title="Unified inbox"
          detail={
            attentionConversationsQuery.data
              ? `${attentionConversationsQuery.data.totalCount} conversation${attentionConversationsQuery.data.totalCount === 1 ? "" : "s"} need you`
              : "Loading…"
          }
        />
        <QuickCard
          href="/negotiations"
          icon={<TagIcon />}
          title="Active negotiations"
          detail={
            activeNegotiationsQuery.data
              ? `${activeNegotiationsQuery.data.totalCount} buyer${activeNegotiationsQuery.data.totalCount === 1 ? " is" : "s are"} currently bargaining`
              : "Loading…"
          }
        />
        <QuickCard
          href="/restock"
          icon={<Package size={18} />}
          title="Restock opportunity"
          detail={
            restockTopProduct
              ? `${restockPendingQuery.data?.length} product${(restockPendingQuery.data?.length ?? 0) === 1 ? "" : "s"} show real demand signals`
              : "No restock signals right now"
          }
        />
      </section>
    </div>
  );
}

function MetricCard({
  icon,
  label,
  value,
  note,
  danger,
}: {
  icon: React.ReactNode;
  label: string;
  value: string;
  note: string;
  danger?: boolean;
}) {
  return (
    <div className="rounded-2xl border border-[#e6e8f0] bg-white p-4">
      <div className="flex items-start justify-between">
        <div className={`grid h-9 w-9 place-items-center rounded-xl ${danger ? "bg-[#fff0ef] text-[#d65353]" : "bg-[#f0f0ff] text-[#5557d9]"}`}>
          {icon}
        </div>
      </div>
      <p className="mt-4 text-[11px] font-medium text-[#8991a4]">{label}</p>
      <div className="mt-1 flex items-end gap-2">
        <p className="text-2xl font-bold tracking-tight text-[#171b2c]">{value}</p>
        <p className="mb-1 text-[10px] text-[#969eae]">{note}</p>
      </div>
    </div>
  );
}

function ActionIcon({ type }: { type: string }) {
  const styles: Record<string, string> = {
    approval: "bg-[#f0f0ff] text-[#5557d9]",
    risk: "bg-[#fff0ef] text-[#d65353]",
    message: "bg-[#fff7e8] text-[#b97809]",
    restock: "bg-[#edf8f2] text-[#1b9b61]",
  };
  return (
    <div className={`grid h-9 w-9 shrink-0 place-items-center rounded-xl ${styles[type] ?? styles.approval}`}>
      {type === "approval" && <Sparkles size={16} />}
      {type === "risk" && <TriangleAlert size={16} />}
      {type === "message" && <MessageSquareText size={16} />}
      {type === "restock" && <RefreshCw size={16} />}
    </div>
  );
}

function Status({ status }: { status: string }) {
  const map: Record<string, string> = {
    Healthy: "bg-[#edf8f2] text-[#1b9b61]",
    Restock: "bg-[#fff7e8] text-[#b97809]",
    Stale: "bg-[#fff0ef] text-[#d65353]",
  };
  return <span className={`rounded-full px-2.5 py-1 text-[9px] font-bold ${map[status] ?? "bg-[#f3f4f7] text-[#697386]"}`}>{status}</span>;
}

function Stat({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-xl bg-[#f8f9fb] p-3">
      <p className="text-[10px] text-[#8d95a5]">{label}</p>
      <p className="mt-1 text-sm font-bold text-[#272c3d]">{value}</p>
    </div>
  );
}

function QuickCard({ href, icon, title, detail }: { href: string; icon: React.ReactNode; title: string; detail: string }) {
  return (
    <Link href={href} className="group rounded-2xl border border-[#e6e8f0] bg-white p-5 transition hover:-translate-y-0.5 hover:border-[#d7d8fb] hover:shadow-sm">
      <div className="flex items-center gap-3">
        <div className="grid h-10 w-10 place-items-center rounded-xl bg-[#f0f0ff] text-[#5557d9]">{icon}</div>
        <div className="min-w-0 flex-1">
          <p className="text-xs font-bold text-[#252a3b]">{title}</p>
          <p className="mt-1 truncate text-[10px] text-[#8a92a4]">{detail}</p>
        </div>
        <ChevronRight size={16} className="text-[#9aa1b2] transition group-hover:translate-x-0.5 group-hover:text-[#5557d9]" />
      </div>
    </Link>
  );
}

function TagIcon() {
  return <span className="text-[16px] font-bold">৳</span>;
}
