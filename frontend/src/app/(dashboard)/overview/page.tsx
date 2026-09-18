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
import { Inter, Noto_Sans_Bengali } from "next/font/google";
import Link from "next/link";
import { useSyncExternalStore } from "react";
import { CountUp, Meter } from "@/components/landing/CountUp";
import { useAuth } from "@/lib/auth/AuthProvider";
import * as analyticsApi from "@/lib/api/analytics";
import * as inboxApi from "@/lib/api/inbox";
import * as negotiationsApi from "@/lib/api/negotiations";
import * as postsApi from "@/lib/api/posts";
import * as restockApi from "@/lib/api/restock";
import { NegotiationStatus, PostStatus, StockStatus } from "@/types/api";

// This page carries its own next/font instances rather than relying on the root layout —
// nothing upstream of AppShell loads Inter for the dashboard, so without this the page would
// silently fall back to Arial. Repeating the same call other route groups make is intentional:
// Next dedupes identical font configs at build time, so this costs nothing extra to load.
const inter = Inter({ subsets: ["latin"], variable: "--font-inter", display: "swap" });
const bengali = Noto_Sans_Bengali({ subsets: ["bengali"], variable: "--font-bengali", display: "swap" });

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

// Greeting follows Bangladesh time regardless of the viewer's device timezone.
const dhakaHour = new Intl.DateTimeFormat("en-GB", { hour: "numeric", hourCycle: "h23", timeZone: "Asia/Dhaka" });

function greetingNow(): string {
  const hour = Number(dhakaHour.format(new Date()));
  if (hour >= 5 && hour < 12) return "Good morning";
  if (hour >= 12 && hour < 17) return "Good afternoon";
  return "Good evening";
}

function subscribeToClock(onChange: () => void): () => void {
  const id = setInterval(onChange, 60_000);
  return () => clearInterval(id);
}

// useSyncExternalStore keeps the prerendered HTML ("Hello") identical on server and first client
// render, then swaps in the real greeting — a build-time "Good morning" would otherwise stick.
function useGreeting(): string {
  return useSyncExternalStore(subscribeToClock, greetingNow, () => "Hello");
}

export default function OverviewPage() {
  const { business } = useAuth();
  const greeting = useGreeting();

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

  return (
    <div className={`${inter.variable} ${bengali.variable} sp-dash content space-y-6`}>
      <section className="sp-card sp-card-hover sp-card-accent overflow-hidden">
        <div className="relative p-6 md:p-7">
          <div className="relative flex flex-col gap-5 md:flex-row md:items-end md:justify-between">
            <div>
              <span className="sp-eyebrow hue-green">
                <span className="sp-pulse size-1.5 rounded-full bg-approve" aria-hidden="true" />
                SalesPilot active
              </span>
              <h2 className="sp-display mt-3 text-2xl tracking-tight text-ink md:text-3xl">
                {greeting}, {business?.ownerName ?? "there"}.
              </h2>
              <p className="mt-2 max-w-xl text-sm leading-6 text-ink/65">
                Your routine customer work is being handled. Here are the decisions that still need you today.
              </p>
            </div>
            <Link
              href="/marketing"
              className="sp-cta sp-cta-idle inline-flex items-center justify-center gap-2 rounded-xl px-4 py-3 text-xs font-bold"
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
          hue="hue-sky"
          label="New inquiries"
          value={inquiriesLast7Days}
          note="last 7 days"
        />
        <MetricCard
          icon={<TrendingUp size={18} />}
          hue="hue-green"
          label="Deals closed"
          value={summary ? summary.negotiationsAgreedCount : null}
          note={summary ? `of ${summary.totalNegotiations} negotiations` : ""}
        />
        <MetricCard
          icon={<TriangleAlert size={18} />}
          hue={items.length > 0 ? "hue-rose" : "hue-blue"}
          label="Needs your attention"
          value={items.length}
          note="across conversations"
        />
        <MetricCard
          icon={<RefreshCw size={18} />}
          hue="hue-amber"
          label="Restock signals"
          value={restockPendingQuery.data?.length ?? null}
          note={restockWaitingTotal > 0 ? `${restockWaitingTotal} customers waiting` : "none pending"}
        />
      </section>

      <section className="grid gap-5 xl:grid-cols-[1.35fr_.85fr]">
        <div className="sp-card sp-card-hover">
          <div className="flex items-center justify-between border-b border-rule px-5 py-4">
            <div>
              <h3 className="text-sm font-bold text-ink">Needs your attention</h3>
              <p className="mt-0.5 text-[11px] text-ink/65">AI has handled the routine work.</p>
            </div>
            <Link href="/approvals" className="text-[11px] font-bold text-primary-deep hover:underline">
              View all
            </Link>
          </div>

          <div className="divide-y divide-rule">
            {isLoading ? (
              <div className="p-8 text-center text-xs text-ink/65">Loading…</div>
            ) : items.length === 0 ? (
              <div className="p-8 text-center">
                <div className="sp-tile hue-green mx-auto grid h-10 w-10 place-items-center rounded-full">
                  <Check size={18} />
                </div>
                <p className="mt-3 text-sm font-bold text-ink">You&apos;re all caught up.</p>
                <p className="mt-1 text-xs text-ink/65">SalesPilot is handling the routine work.</p>
              </div>
            ) : (
              items.slice(0, 6).map((item) => (
                <div key={item.key} className="group flex items-center gap-3 px-5 py-4">
                  <ActionIcon type={item.type} />
                  <div className="min-w-0 flex-1">
                    <div className="flex flex-wrap items-center gap-2">
                      <p className="text-xs font-bold text-ink">{item.title}</p>
                      {item.type === "risk" && (
                        <span className="sp-badge-over rounded-full px-2 py-0.5 text-[9px] font-bold">
                          Owner approval
                        </span>
                      )}
                    </div>
                    <p className="mt-1 truncate text-[11px] text-ink/65">{item.detail}</p>
                  </div>
                  {item.timeIso && (
                    <span className="hidden text-[10px] text-ink/65 sm:block">{relativeTime(item.timeIso)}</span>
                  )}
                  <Link href={item.href} className="rounded-lg p-2 text-ink/65 transition hover:bg-primary-soft hover:text-primary">
                    <ChevronRight size={16} />
                  </Link>
                </div>
              ))
            )}
          </div>
        </div>

        <div className="sp-card sp-card-hover">
          <div className="flex items-center justify-between border-b border-rule px-5 py-4">
            <div>
              <h3 className="text-sm font-bold text-ink">Growth snapshot</h3>
              <p className="mt-0.5 text-[11px] text-ink/65">All-time totals</p>
            </div>
            <Link href="/analytics" className="text-[11px] font-bold text-primary-deep hover:underline">
              Analytics
            </Link>
          </div>
          <div className="p-5">
            <div className="flex items-end justify-between">
              <div>
                <p className="sp-display sp-numeric text-3xl tracking-tight text-ink">
                  {totalInquiries === null ? "—" : <CountUp to={totalInquiries} />}
                </p>
                <p className="mt-1 text-[11px] text-ink/65">total inquiries handled</p>
              </div>
              <div className="sp-tile hue-green rounded-xl p-2.5">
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
                className="mt-4 flex items-center justify-between rounded-xl bg-taka-soft px-3 py-2.5 text-[11px] font-semibold text-taka-ink transition hover:brightness-95"
              >
                {summary.staleProductCount} product{summary.staleProductCount === 1 ? "" : "s"} getting no inquiries
                <ArrowRight size={13} />
              </Link>
            )}
          </div>
        </div>
      </section>

      <section className="sp-card sp-card-hover">
        <div className="flex flex-col gap-3 border-b border-rule px-5 py-4 sm:flex-row sm:items-center sm:justify-between">
          <div>
            <h3 className="text-sm font-bold text-ink">Product health</h3>
            <p className="mt-0.5 text-[11px] text-ink/65">Top products by inquiries.</p>
          </div>
          <Link href="/products" className="inline-flex items-center gap-1 text-[11px] font-bold text-primary-deep hover:underline">
            View products <ArrowRight size={13} />
          </Link>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full min-w-[680px] text-left">
            <thead>
              <tr className="border-b border-rule text-[10px] font-bold uppercase tracking-[0.12em] text-ink/65">
                <th className="px-5 py-3">Product</th>
                <th className="px-5 py-3">Inquiries</th>
                <th className="px-5 py-3">Sales</th>
                <th className="px-5 py-3">Conversion</th>
                <th className="px-5 py-3">Stock</th>
                <th className="px-5 py-3">Status</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-rule">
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
                    <td className="px-5 py-4 font-bold text-ink">{product.productName}</td>
                    <td className="px-5 py-4 text-ink/65">{product.totalInquiryCount}</td>
                    <td className="px-5 py-4 text-ink/65">{product.saleCount}</td>
                    <td className="px-5 py-4">
                      <div className="flex items-center gap-2">
                        <div className="sp-meter-track h-1.5 w-16 overflow-hidden rounded-full">
                          <Meter percent={rate ?? 0} />
                        </div>
                        <span className="sp-numeric font-semibold text-ink/70">{rate === null ? "—" : `${rate}%`}</span>
                      </div>
                    </td>
                    <td className="px-5 py-4">
                      <span className={product.stockStatus === StockStatus.OutOfStock ? "font-bold text-over" : "text-ink/65"}>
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
                  <td colSpan={6} className="px-5 py-8 text-center text-xs text-ink/65">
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
          hue="hue-sky"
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
          hue="hue-violet"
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
          hue="hue-amber"
          title="Restock opportunity"
          detail={
            (restockPendingQuery.data?.length ?? 0) > 0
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
  hue,
  label,
  value,
  note,
}: {
  icon: React.ReactNode;
  hue: string;
  label: string;
  value: number | null;
  note: string;
}) {
  return (
    <div className="sp-card sp-card-hover p-4">
      <div className={`sp-tile ${hue} grid h-9 w-9 place-items-center rounded-xl`}>{icon}</div>
      <p className="mt-4 text-[11px] font-medium text-ink/65">{label}</p>
      <div className="mt-1 flex items-end gap-2">
        <p className="sp-display sp-numeric text-2xl tracking-tight text-ink">
          {value === null ? "—" : <CountUp to={value} duration={1100} />}
        </p>
        <p className="mb-1 text-[10px] text-ink/65">{note}</p>
      </div>
    </div>
  );
}

function ActionIcon({ type }: { type: string }) {
  const hues: Record<string, string> = {
    approval: "hue-blue",
    risk: "hue-rose",
    message: "hue-amber",
    restock: "hue-teal",
  };
  return (
    <div className={`sp-tile ${hues[type] ?? hues.approval} grid h-9 w-9 shrink-0 place-items-center rounded-xl`}>
      {type === "approval" && <Sparkles size={16} />}
      {type === "risk" && <TriangleAlert size={16} />}
      {type === "message" && <MessageSquareText size={16} />}
      {type === "restock" && <RefreshCw size={16} />}
    </div>
  );
}

function Status({ status }: { status: string }) {
  const map: Record<string, string> = {
    Healthy: "sp-badge-approve",
    Restock: "bg-taka-soft text-taka-ink",
    Stale: "sp-badge-over",
  };
  return <span className={`rounded-full px-2.5 py-1 text-[9px] font-bold ${map[status] ?? "bg-canvas text-ink/65"}`}>{status}</span>;
}

function Stat({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-xl bg-canvas p-3">
      <p className="text-[10px] text-ink/65">{label}</p>
      <p className="sp-numeric mt-1 text-sm font-bold text-ink">{value}</p>
    </div>
  );
}

function QuickCard({
  href,
  icon,
  hue,
  title,
  detail,
}: {
  href: string;
  icon: React.ReactNode;
  hue: string;
  title: string;
  detail: string;
}) {
  return (
    <Link href={href} className="sp-card sp-card-hover group p-5">
      <div className="flex items-center gap-3">
        <div className={`sp-tile ${hue} grid h-10 w-10 place-items-center rounded-xl`}>{icon}</div>
        <div className="min-w-0 flex-1">
          <p className="text-xs font-bold text-ink">{title}</p>
          <p className="mt-1 truncate text-[10px] text-ink/65">{detail}</p>
        </div>
        <ChevronRight size={16} className="text-ink/65 transition group-hover:translate-x-0.5 group-hover:text-primary" />
      </div>
    </Link>
  );
}

function TagIcon() {
  return <span className="text-[16px] font-bold">৳</span>;
}
