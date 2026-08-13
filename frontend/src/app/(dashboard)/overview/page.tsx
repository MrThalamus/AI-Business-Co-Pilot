"use client";

import {
  ArrowRight,
  Check,
  ChevronRight,
  Clock3,
  MessageSquareText,
  Package,
  RefreshCw,
  Sparkles,
  TrendingUp,
  TriangleAlert,
  Upload,
  Users,
  X,
} from "lucide-react";
import Link from "next/link";
import { useState } from "react";

const actions = [
  {
    id: 1,
    type: "approval",
    title: "New product post is ready",
    detail: "Premium Panjabi · AI caption + refined image",
    time: "8 min ago",
    href: "/marketing",
  },
  {
    id: 2,
    type: "risk",
    title: "Negotiation reached the price floor",
    detail: "Customer offered ৳1,200 · Floor is ৳1,275",
    time: "14 min ago",
    href: "/negotiations",
  },
  {
    id: 3,
    type: "message",
    title: "Customer complaint needs your reply",
    detail: "Refund request for Order #1048",
    time: "21 min ago",
    href: "/inbox",
  },
  {
    id: 4,
    type: "restock",
    title: "High-demand product is out of stock",
    detail: "Linen Kurta · 17 customers waiting",
    time: "1 hr ago",
    href: "/restock",
  },
];

const products = [
  { name: "Premium Panjabi", inquiries: 42, sales: 17, stock: 8, status: "Healthy", rate: 40 },
  { name: "Linen Kurta", inquiries: 31, sales: 9, stock: 0, status: "Restock", rate: 29 },
  { name: "Classic Oxford Shirt", inquiries: 18, sales: 11, stock: 24, status: "Strong", rate: 61 },
  { name: "Embroidered Polo", inquiries: 12, sales: 2, stock: 16, status: "Stale", rate: 17 },
];

export default function OverviewPage() {
  const [actionsState, setActionsState] = useState(actions);

  function dismiss(id: number) {
    setActionsState((items) => items.filter((item) => item.id !== id));
  }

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
                Good morning, Rashed.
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
        <MetricCard icon={<MessageSquareText size={18} />} label="New inquiries" value="42" change="+18%" note="vs. yesterday" />
        <MetricCard icon={<TrendingUp size={18} />} label="Sales today" value="17" change="+12%" note="৳28,450 revenue" />
        <MetricCard icon={<TriangleAlert size={18} />} label="Needs your attention" value={String(actionsState.length)} change="3 urgent" note="across conversations" danger />
        <MetricCard icon={<RefreshCw size={18} />} label="Restock signals" value="5" change="17 waiting" note="highest demand product" />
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
            {actionsState.length === 0 ? (
              <div className="p-8 text-center">
                <div className="mx-auto grid h-10 w-10 place-items-center rounded-full bg-[#eaf8f1] text-[#1b9b61]">
                  <Check size={18} />
                </div>
                <p className="mt-3 text-sm font-bold">You're all caught up.</p>
                <p className="mt-1 text-xs text-[#8a92a4]">The Copilot is handling the routine work.</p>
              </div>
            ) : (
              actionsState.map((item) => (
                <div key={item.id} className="group flex items-center gap-3 px-5 py-4">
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
                  <span className="hidden text-[10px] text-[#a0a7b5] sm:block">{item.time}</span>
                  <Link href={item.href} className="rounded-lg p-2 text-[#7c8598] hover:bg-[#f5f6fa] hover:text-[#5557d9]">
                    <ChevronRight size={16} />
                  </Link>
                  <button
                    onClick={() => dismiss(item.id)}
                    aria-label="Dismiss"
                    className="hidden rounded-lg p-2 text-[#a3a9b6] hover:bg-[#f5f6fa] hover:text-[#5557d9] group-hover:block"
                  >
                    <X size={14} />
                  </button>
                </div>
              ))
            )}
          </div>
        </div>

        <div className="rounded-2xl border border-[#e6e8f0] bg-white">
          <div className="flex items-center justify-between border-b border-[#eef0f5] px-5 py-4">
            <div>
              <h3 className="text-sm font-bold text-[#1d2232]">Growth snapshot</h3>
              <p className="mt-0.5 text-[11px] text-[#8a92a4]">Last 7 days</p>
            </div>
            <Link href="/analytics" className="text-[11px] font-bold text-[#5557d9] hover:underline">
              Analytics
            </Link>
          </div>
          <div className="p-5">
            <div className="flex items-end justify-between">
              <div>
                <p className="text-3xl font-bold tracking-tight text-[#171b2c]">৳1.84L</p>
                <p className="mt-1 text-[11px] text-[#1b9b61]">+14.8% from previous week</p>
              </div>
              <div className="rounded-xl bg-[#edf8f2] p-2.5 text-[#1b9b61]">
                <TrendingUp size={18} />
              </div>
            </div>
            <MiniChart />
            <div className="mt-4 grid grid-cols-3 gap-2">
              <Stat label="Inquiries" value="286" />
              <Stat label="Orders" value="83" />
              <Stat label="Conversion" value="29%" />
            </div>
          </div>
        </div>
      </section>

      <section className="rounded-2xl border border-[#e6e8f0] bg-white">
        <div className="flex flex-col gap-3 border-b border-[#eef0f5] px-5 py-4 sm:flex-row sm:items-center sm:justify-between">
          <div>
            <h3 className="text-sm font-bold text-[#1d2232]">Product health</h3>
            <p className="mt-0.5 text-[11px] text-[#8a92a4]">Know what to promote, discount, or restock.</p>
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
              {products.map((product) => (
                <tr key={product.name} className="text-xs">
                  <td className="px-5 py-4 font-bold text-[#252a3b]">{product.name}</td>
                  <td className="px-5 py-4 text-[#687286]">{product.inquiries}</td>
                  <td className="px-5 py-4 text-[#687286]">{product.sales}</td>
                  <td className="px-5 py-4">
                    <div className="flex items-center gap-2">
                      <div className="h-1.5 w-16 overflow-hidden rounded-full bg-[#eef0f5]">
                        <div className="h-full rounded-full bg-[#5b5ce2]" style={{ width: `${product.rate}%` }} />
                      </div>
                      <span className="font-semibold text-[#596276]">{product.rate}%</span>
                    </div>
                  </td>
                  <td className="px-5 py-4">
                    <span className={product.stock === 0 ? "font-bold text-[#d65353]" : "text-[#687286]"}>
                      {product.stock === 0 ? "Out of stock" : `${product.stock} units`}
                    </span>
                  </td>
                  <td className="px-5 py-4">
                    <Status status={product.status} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>

      <section className="grid gap-5 md:grid-cols-3">
        <QuickCard href="/inbox" icon={<Users size={18} />} title="Unified inbox" detail="18 conversations waiting · 3 need you" />
        <QuickCard href="/negotiations" icon={<TagIcon />} title="Active negotiations" detail="3 buyers are currently bargaining" />
        <QuickCard href="/restock" icon={<Package size={18} />} title="Restock opportunity" detail="5 products show real demand signals" />
      </section>
    </div>
  );
}

function MetricCard({
  icon,
  label,
  value,
  change,
  note,
  danger,
}: {
  icon: React.ReactNode;
  label: string;
  value: string;
  change: string;
  note: string;
  danger?: boolean;
}) {
  return (
    <div className="rounded-2xl border border-[#e6e8f0] bg-white p-4">
      <div className="flex items-start justify-between">
        <div className={`grid h-9 w-9 place-items-center rounded-xl ${danger ? "bg-[#fff0ef] text-[#d65353]" : "bg-[#f0f0ff] text-[#5557d9]"}`}>
          {icon}
        </div>
        <span className={`rounded-full px-2 py-1 text-[9px] font-bold ${danger ? "bg-[#fff0ef] text-[#d65353]" : "bg-[#edf8f2] text-[#1b9b61]"}`}>
          {change}
        </span>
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
    Strong: "bg-[#edf8f2] text-[#1b9b61]",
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

function MiniChart() {
  const points = [24, 42, 31, 58, 48, 72, 64, 84, 73, 91, 78, 96];
  return (
    <div className="mt-5 flex h-24 items-end gap-1.5">
      {points.map((height, index) => (
        <div key={index} className="flex-1 rounded-t-md bg-[#dedeff] transition hover:bg-[#8b8dea]" style={{ height: `${height}%` }} />
      ))}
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
