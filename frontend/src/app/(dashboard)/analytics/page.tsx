'use client';

import { useQuery } from '@tanstack/react-query';
import {
  ArrowRight,
  Handshake,
  Lock,
  MessageSquareText,
  Package,
  TrendingUp,
  TriangleAlert,
} from 'lucide-react';
import { Inter, Noto_Sans_Bengali } from 'next/font/google';
import Link from 'next/link';
import { BarRow, Donut } from '@/components/dashboard/Charts';
import { CountUp, Meter } from '@/components/landing/CountUp';
import * as analyticsApi from '@/lib/api/analytics';
import { useAuth } from '@/lib/auth/AuthProvider';

// See overview/page.tsx for why this page carries its own next/font instances rather than
// relying on the root layout.
const inter = Inter({ subsets: ['latin'], variable: '--font-inter', display: 'swap' });
const bengali = Noto_Sans_Bengali({ subsets: ['bengali'], variable: '--font-bengali', display: 'swap' });

const HUE_SKY = 'var(--color-sky)';
const HUE_VIOLET = 'var(--color-violet)';
const HUE_GREEN = 'var(--color-approve)';
const HUE_OVER = 'var(--color-over)';
const HUE_TEAL = 'var(--color-teal)';

export default function Analytics() {
  const { business } = useAuth();
  const isPro = business?.planTier === 'Pro';

  const summaryQuery = useQuery({
    queryKey: ['analytics', 'summary'],
    queryFn: () => analyticsApi.getSummary(),
  });

  // Per-product detail is Pro-only on the backend (402 PlanRequired) — the businesswide
  // summary above stays free for everyone, so only this query is gated.
  const productsQuery = useQuery({
    queryKey: ['analytics', 'products', 'all'],
    queryFn: () => analyticsApi.listProductGrowth({ pageSize: 20 }),
    enabled: isPro,
  });

  const summary = summaryQuery.data;
  const products = productsQuery.data?.items ?? [];
  const totalInquiries = summary ? summary.totalDmInquiries + summary.totalCommentInquiries : null;
  const inquiriesLast7Days = summary ? summary.dmInquiriesLast7Days + summary.commentInquiriesLast7Days : null;
  const negotiationsOther = summary
    ? Math.max(summary.totalNegotiations - summary.negotiationsAgreedCount - summary.negotiationsEscalatedCount, 0)
    : 0;
  const maxInquiries = Math.max(...products.map((p) => p.totalInquiryCount), 1);

  const signals = summary
    ? [
        ...summary.topNegotiatedProducts.slice(0, 2).map((p) => ({
          // Reuses the same badge classes the health column uses below, not the raw --color-*
          // tokens: those are tuned to carry as a ring/legend dot on white, not as text sitting
          // on their own tinted fill at 9px — measured short of AA when tried directly.
          tone: (p.averageDiscountPercent ?? 0) > 15 ? 'bg-taka-soft text-taka-ink' : 'sp-badge-approve',
          label: (p.averageDiscountPercent ?? 0) > 15 ? 'Watch' : 'Opportunity',
          title: `${p.productName} gets negotiated often`,
          text:
            p.averageDiscountPercent !== null
              ? `${p.negotiationCount} negotiation${p.negotiationCount === 1 ? '' : 's'} · avg. ${p.averageDiscountPercent.toFixed(1)}% discount given`
              : `${p.negotiationCount} negotiation${p.negotiationCount === 1 ? '' : 's'} so far`,
        })),
        ...summary.staleProducts.slice(0, 2).map((p) => ({
          tone: 'sp-badge-over',
          label: 'Stale',
          title: `${p.productName} is getting no inquiries`,
          text: `Published ${new Date(p.firstPublishedAtUtc).toLocaleDateString()} · ৳${p.price.toLocaleString()}`,
        })),
      ]
    : [];

  return (
    <div className={`${inter.variable} ${bengali.variable} sp-dash content space-y-6`}>
      <section className="sp-card sp-card-hover sp-card-accent overflow-hidden">
        <div className="p-6 md:p-7">
          <span className="sp-eyebrow hue-teal">Growth</span>
          <h2 className="sp-display mt-3 text-2xl tracking-tight text-ink md:text-3xl">Business growth analytics</h2>
          <p className="mt-2 max-w-xl text-sm leading-6 text-ink/65">
            Turn comments, DMs and negotiations into practical business signals — every figure here is
            counted from what actually happened, not projected.
          </p>
        </div>
      </section>

      <section className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          icon={<MessageSquareText size={18} />}
          hue="hue-sky"
          label="Total inquiries"
          value={totalInquiries}
          note={inquiriesLast7Days === null ? '' : `${inquiriesLast7Days} in the last 7 days`}
        />
        <StatCard
          icon={<TrendingUp size={18} />}
          hue="hue-green"
          label="Deals closed"
          value={summary ? summary.negotiationsAgreedCount : null}
          note={summary ? `of ${summary.totalNegotiations} negotiations` : ''}
        />
        <StatCard
          icon={<Handshake size={18} />}
          hue="hue-violet"
          label="Avg. negotiation discount"
          value={summary?.averageDiscountPercent ?? null}
          suffix="%"
          decimals={1}
          note="Within configured bounds"
        />
        <StatCard
          icon={<TriangleAlert size={18} />}
          hue={summary && summary.staleProductCount > 0 ? 'hue-rose' : 'hue-teal'}
          label="Stale products"
          value={summary ? summary.staleProductCount : null}
          note={summary && summary.staleProductCount > 0 ? 'Need action' : 'All healthy'}
        />
      </section>

      <section className="grid gap-5 lg:grid-cols-3">
        <div className="sp-card sp-card-hover p-5">
          <h3 className="text-sm font-bold text-ink">Inquiries by channel</h3>
          <p className="mt-0.5 text-[11px] text-ink/65">All-time, split by where the message came from.</p>
          <div className="mt-5 flex items-center justify-center">
            {/* Mounted only once summary exists — same reason MetricCard on Overview never
                mounts CountUp on a null value. Donut's reveal-and-draw fires exactly once, the
                first time it scrolls into view; this section sits above the fold, so mounting
                it early with placeholder zeros would lock the ring in at "nothing" forever,
                with no real data ever arriving to trigger a second draw. */}
            {summary ? (
              <Donut
                size={148}
                strokeWidth={18}
                segments={[
                  { value: summary.totalDmInquiries, hue: HUE_SKY, label: 'DM' },
                  { value: summary.totalCommentInquiries, hue: HUE_VIOLET, label: 'Comment' },
                ]}
                centerValue={
                  <span className="sp-display sp-numeric text-2xl text-ink">
                    <CountUp to={totalInquiries ?? 0} duration={1100} />
                  </span>
                }
                centerLabel="total"
              />
            ) : (
              <ChartSkeleton size={148} />
            )}
          </div>
          <div className="mt-5 space-y-2.5">
            <Legend hue={HUE_SKY} label="Direct message" value={summary?.totalDmInquiries} />
            <Legend hue={HUE_VIOLET} label="Post comment" value={summary?.totalCommentInquiries} />
          </div>
        </div>

        <div className="sp-card sp-card-hover p-5">
          <h3 className="text-sm font-bold text-ink">Negotiation outcomes</h3>
          <p className="mt-0.5 text-[11px] text-ink/65">Every negotiation session, by how it ended.</p>
          <div className="mt-5 flex items-center justify-center">
            {summary ? (
              <Donut
                size={148}
                strokeWidth={18}
                segments={[
                  { value: summary.negotiationsAgreedCount, hue: HUE_GREEN, label: 'Agreed' },
                  { value: summary.negotiationsEscalatedCount, hue: HUE_OVER, label: 'Escalated' },
                  { value: negotiationsOther, hue: 'var(--color-rule-strong)', label: 'Active / other' },
                ]}
                centerValue={
                  <span className="sp-display sp-numeric text-2xl text-ink">
                    <CountUp to={summary.totalNegotiations} duration={1100} />
                  </span>
                }
                centerLabel="sessions"
              />
            ) : (
              <ChartSkeleton size={148} />
            )}
          </div>
          <div className="mt-5 space-y-2.5">
            <Legend hue={HUE_GREEN} label="Agreed" value={summary?.negotiationsAgreedCount} />
            <Legend hue={HUE_OVER} label="Escalated to you" value={summary?.negotiationsEscalatedCount} />
            <Legend hue="var(--color-rule-strong)" label="Active or other" value={negotiationsOther} />
          </div>
        </div>

        <div className="sp-card sp-card-hover p-5">
          <h3 className="text-sm font-bold text-ink">Average discount</h3>
          <p className="mt-0.5 text-[11px] text-ink/65">Across every agreed negotiation, against the floor set per product.</p>
          <div className="mt-5 flex items-center justify-center">
            {summary?.averageDiscountPercent != null ? (
              <Donut
                size={148}
                strokeWidth={18}
                sweep={180}
                segments={[
                  { value: summary.averageDiscountPercent, hue: HUE_VIOLET, label: 'Discount' },
                  { value: 100 - summary.averageDiscountPercent, hue: 'var(--color-rule)', label: '' },
                ]}
                centerValue={
                  <span className="sp-display sp-numeric text-3xl text-ink">
                    <CountUp to={Math.floor(summary.averageDiscountPercent)} duration={1100} />
                    {summary.averageDiscountPercent
                      .toFixed(1)
                      .slice(String(Math.floor(summary.averageDiscountPercent)).length)}
                    %
                  </span>
                }
              />
            ) : (
              <ChartSkeleton size={148} sweep={180} />
            )}
          </div>
          <p className="mt-3 text-center text-[11px] text-ink/65">
            {summary?.averageDiscountPercent != null
              ? `${summary.averageDiscountPercent.toFixed(1)}% given on average, never past the floor`
              : 'No agreed negotiations yet'}
          </p>
          <div className="mt-4 border-t border-rule pt-4">
            <div className="flex items-center justify-between text-[11px]">
              <span className="text-ink/65">Negotiations this week</span>
              <span className="sp-numeric font-semibold text-ink">{summary ? summary.negotiationsLast7Days : '—'}</span>
            </div>
            <div className="sp-meter-track mt-2 h-1.5 overflow-hidden rounded-full">
              <Meter
                percent={
                  summary && summary.totalNegotiations > 0
                    ? Math.min((summary.negotiationsLast7Days / summary.totalNegotiations) * 100, 100)
                    : 0
                }
              />
            </div>
          </div>
        </div>
      </section>

      <section className="sp-card sp-card-hover p-5">
        <h3 className="text-sm font-bold text-ink">What the signals say</h3>
        <p className="mt-0.5 text-[11px] text-ink/65">Rule-based recommendations from what happened this week.</p>
        {summaryQuery.isLoading && <p className="mt-4 text-xs text-ink/65">Loading…</p>}
        {!summaryQuery.isLoading && signals.length === 0 && (
          <p className="mt-4 text-xs text-ink/65">Not enough activity yet to surface a recommendation.</p>
        )}
        {signals.length > 0 && (
          <div className="mt-4 grid gap-3 sm:grid-cols-2">
            {signals.map((signal, index) => (
              <div key={index} className="flex items-start gap-3 rounded-xl border border-rule p-3">
                <span
                  className={`mt-0.5 shrink-0 rounded-full px-2 py-0.5 text-[9px] font-bold uppercase tracking-wide ${signal.tone}`}
                >
                  {signal.label}
                </span>
                <div className="min-w-0">
                  <p className="text-xs font-bold text-ink">{signal.title}</p>
                  <p className="mt-0.5 text-[11px] text-ink/65">{signal.text}</p>
                </div>
              </div>
            ))}
          </div>
        )}
      </section>

      <section className="sp-card sp-card-hover p-5">
        <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <div>
            <h3 className="text-sm font-bold text-ink">Product performance</h3>
            <p className="mt-0.5 text-[11px] text-ink/65">Compare demand, conversion and health.</p>
          </div>
          {!isPro && (
            <span className="sp-tile hue-violet inline-flex items-center gap-1 rounded-full px-2.5 py-1 text-[10px] font-bold">
              <Lock size={11} /> PRO
            </span>
          )}
        </div>

        {!isPro ? (
          <div className="mt-6 flex flex-col items-center gap-3 py-6 text-center">
            <div className="sp-tile hue-violet grid h-11 w-11 place-items-center rounded-full">
              <Package size={20} />
            </div>
            <p className="max-w-sm text-[11px] text-ink/65">
              Per-product inquiry, conversion and stale-stock detail is a Pro feature. The totals above
              stay free — this is the deeper, product-by-product breakdown on top of them.
            </p>
            <Link href="/settings" className="sp-cta inline-flex items-center gap-1.5 rounded-lg px-4 py-2 text-xs font-bold">
              Upgrade to Pro <ArrowRight size={13} />
            </Link>
          </div>
        ) : (
          <>
            {productsQuery.isLoading && <p className="mt-4 text-xs text-ink/65">Loading…</p>}
            {!productsQuery.isLoading && products.length === 0 && (
              <p className="mt-4 text-xs text-ink/65">No product activity yet.</p>
            )}

            {products.length > 0 && (
              <>
                <div className="mt-5 space-y-4">
                  {products
                    .slice()
                    .sort((a, b) => b.totalInquiryCount - a.totalInquiryCount)
                    .slice(0, 6)
                    .map((p, index) => (
                      <BarRow
                        key={p.productId}
                        label={p.productName}
                        value={p.totalInquiryCount}
                        max={maxInquiries}
                        hue={p.isStale ? HUE_OVER : HUE_SKY}
                        delay={index * 70}
                        displayValue={`${p.totalInquiryCount} inquir${p.totalInquiryCount === 1 ? 'y' : 'ies'}`}
                      />
                    ))}
                </div>

                <div className="mt-6 overflow-x-auto border-t border-rule pt-4">
                  <table className="w-full min-w-[560px] text-left">
                    <thead>
                      <tr className="text-[10px] font-bold uppercase tracking-[0.12em] text-ink/65">
                        <th className="pb-2 pr-4">Product</th>
                        <th className="pb-2 pr-4">Inquiries</th>
                        <th className="pb-2 pr-4">Sales</th>
                        <th className="pb-2 pr-4">Conversion</th>
                        <th className="pb-2">Health</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-rule">
                      {products.map((p) => {
                        const conversion = p.inquiryToSaleRatio !== null ? `${(p.inquiryToSaleRatio * 100).toFixed(1)}%` : '—';
                        const health = p.isStale
                          ? 'Stale'
                          : p.totalInquiryCount === 0
                            ? 'No data'
                            : p.inquiryToSaleRatio !== null && p.inquiryToSaleRatio < 0.1
                              ? 'Needs attention'
                              : 'Strong';
                        const healthClass =
                          health === 'Strong'
                            ? 'sp-badge-approve'
                            : health === 'Stale'
                              ? 'sp-badge-over'
                              : health === 'No data'
                                ? 'bg-canvas text-ink/65'
                                : 'bg-taka-soft text-taka-ink';

                        return (
                          <tr key={p.productId} className="text-xs">
                            <td className="py-3 pr-4 font-bold text-ink">{p.productName}</td>
                            <td className="py-3 pr-4 text-ink/65">{p.totalInquiryCount}</td>
                            <td className="py-3 pr-4 text-ink/65">{p.saleCount}</td>
                            <td className="sp-numeric py-3 pr-4 text-ink/65">{conversion}</td>
                            <td className="py-3">
                              <span className={`rounded-full px-2.5 py-1 text-[9px] font-bold ${healthClass}`}>{health}</span>
                            </td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>
              </>
            )}
          </>
        )}
      </section>
    </div>
  );
}

function StatCard({
  icon,
  hue,
  label,
  value,
  note,
  suffix = '',
  decimals = 0,
}: {
  icon: React.ReactNode;
  hue: string;
  label: string;
  value: number | null;
  note: string;
  suffix?: string;
  decimals?: number;
}) {
  return (
    <div className="sp-card sp-card-hover p-4">
      <div className={`sp-tile ${hue} grid h-9 w-9 place-items-center rounded-xl`}>{icon}</div>
      <p className="mt-4 text-[11px] font-medium text-ink/65">{label}</p>
      <div className="mt-1 flex items-end gap-2">
        <p className="sp-display sp-numeric text-2xl tracking-tight text-ink">
          {value === null ? (
            '—'
          ) : decimals > 0 ? (
            // CountUp only animates whole numbers — it renders digit cells, not a decimal
            // point. So only the integer part counts up; the fractional digits are appended
            // as static text once, which keeps the figure honest (never a wrong magnitude
            // mid-animation) at the cost of the last digit not itself ticking upward.
            <>
              <CountUp to={Math.floor(value)} duration={1100} />
              {value.toFixed(decimals).slice(String(Math.floor(value)).length)}
              {suffix}
            </>
          ) : (
            <>
              <CountUp to={value} duration={1100} />
              {suffix}
            </>
          )}
        </p>
        <p className="mb-1 text-[10px] text-ink/65">{note}</p>
      </div>
    </div>
  );
}

function Legend({ hue, label, value }: { hue: string; label: string; value: number | undefined }) {
  return (
    <div className="flex items-center justify-between text-[11px]">
      <span className="flex items-center gap-2 text-ink/65">
        <span className="size-2 shrink-0 rounded-full" style={{ background: hue }} />
        {label}
      </span>
      <span className="sp-numeric font-semibold text-ink">{value === undefined ? '—' : value.toLocaleString()}</span>
    </div>
  );
}

/** Stands in for a Donut while its data is still loading, at the same footprint so nothing
    jumps when the real chart replaces it. A plain pulse rather than a fake ring — a static
    grey arc, drawn before real numbers exist, is the exact shape of the bug this file fixes. */
function ChartSkeleton({ size, sweep = 360 }: { size: number; sweep?: number }) {
  const height = sweep >= 360 ? size : size / 2 + 12;
  return (
    <div
      className="animate-pulse rounded-full bg-canvas"
      style={{ width: size, height, borderRadius: sweep >= 360 ? '50%' : `${size}px ${size}px 0 0` }}
      aria-hidden="true"
    />
  );
}
