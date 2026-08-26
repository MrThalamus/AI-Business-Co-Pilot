'use client';

import {
  Check,
  ChevronRight,
  CircleDashed,
  Diamond,
  Inbox,
  LayoutDashboard,
  Mail,
  MessageSquareText,
  RefreshCw,
  Search,
  Sparkles,
  Square,
  Table2,
  TrendingUp,
  TriangleAlert,
  Upload,
} from 'lucide-react';
import { Logo } from '@/components/Logo';
import { Wordmark } from '@/components/Wordmark';
import { useInView, useReducedMotion, useSequence } from '@/hooks/useLandingMotion';

/**
 * The Overview screen, as it actually ships.
 *
 * This is a transcription of the signed-in `/overview` route rather than a
 * prettier abstraction of it — the same sidebar in the same order, the same
 * greeting card, the same four metric cards with the same labels and notes, and
 * the same two panels underneath. The only liberty taken is the palette: the app
 * renders light and this page is dark, so the surfaces are the landing theme's
 * and everything else is one-to-one. Nobody should sign up off this page and
 * arrive at a screen they have not already seen.
 *
 * The activity is scripted and small: an inquiry lands, the attention panel
 * shows the one decision it created, the owner clears it, and the counts settle.
 * Nothing blinks and nothing floats — the only thing that ever moves is the
 * thing the script is currently doing, because a dashboard where six widgets
 * animate at once reads as a screensaver rather than as software.
 */

// Straight off AppShell's ownerNav, in its order. The glyph column there is
// text; here it is the nearest icon, since a landing page cannot borrow the
// app's font stack.
const NAV = [
  { icon: LayoutDashboard, label: 'Overview', active: true },
  { icon: Mail, label: 'Inbox' },
  { icon: CircleDashed, label: 'Comments' },
  { icon: Check, label: 'Approvals' },
  { icon: Sparkles, label: 'Marketing' },
  { icon: Table2, label: 'Negotiations' },
  { icon: TrendingUp, label: 'Analytics' },
  { icon: Square, label: 'Restock' },
  { icon: Diamond, label: 'Products' },
];

const Beat = {
  QUIET: 0,
  ARRIVES: 1,
  NEEDS_YOU: 2,
  CLEARED: 3,
  SETTLED: 4,
} as const;

const SCRIPT = [
  { hold: 2200 }, // the caught-up state, which is where a good day sits
  { hold: 1500 }, // an inquiry lands
  { hold: 3200 }, // one decision, waiting on the owner
  { hold: 1400 }, // they clear it
  { hold: 3000 }, // counts settle
] as const;

/** One of the four metric cards, laid out exactly as MetricCard does in the app. */
function Metric({
  icon: Icon,
  label,
  value,
  note,
  danger = false,
}: {
  icon: React.ComponentType<{ className?: string; strokeWidth?: number }>;
  label: string;
  value: string;
  note: string;
  danger?: boolean;
}) {
  return (
    <div className="rounded-xl border border-rule bg-white/[0.025] p-3.5">
      <span
        aria-hidden="true"
        className={`sp-tile ${danger ? 'hue-rose' : 'hue-blue'} grid size-8 place-items-center rounded-lg transition-colors duration-500`}
      >
        <Icon className="size-4" strokeWidth={1.7} />
      </span>
      <p className="mt-3 text-[11px] font-medium text-ink/55">{label}</p>
      <p className="mt-1.5 flex items-baseline gap-1.5">
        <span
          className={`sp-numeric text-[22px] leading-none font-semibold transition-colors duration-500 ${
            danger ? 'text-over' : 'text-ink'
          }`}
        >
          {value}
        </span>
        <span className="text-[10.5px] text-ink/45">{note}</span>
      </p>
    </div>
  );
}

export function DashboardDemo() {
  const reduced = useReducedMotion();
  const { ref, inView } = useInView<HTMLDivElement>({ once: false, threshold: 0.25 });
  const { beat } = useSequence(SCRIPT, { active: inView, reduced });

  const pending = beat === Beat.NEEDS_YOU || beat === Beat.CLEARED;
  const arrived = beat >= Beat.ARRIVES;
  const cleared = beat >= Beat.CLEARED;
  const inquiries = arrived ? 2 : 1;
  const total = beat >= Beat.SETTLED ? 3 : 2;

  return (
    <div ref={ref} className="sp-stage overflow-hidden">
      <div className="grid lg:grid-cols-[11.5rem_minmax(0,1fr)]">
        {/* --- Sidebar. Hidden below lg: a nine-item rail beside a dashboard is
            what makes a screenshot unreadable at 380px. -------------------- */}
        <div
          aria-hidden="true"
          className="hidden flex-col border-r border-rule bg-white/[0.015] p-3 lg:flex"
        >
          <div className="flex items-center gap-2.5 px-1.5 pb-5">
            <Logo className="size-6 shrink-0 text-ink" />
            <div>
              <p className="sp-display text-[12.5px] leading-snug font-semibold">
                <Wordmark />
              </p>
              <p className="text-[9.5px] text-ink/50">AI Business Operations</p>
            </div>
          </div>

          <p className="px-2.5 pb-2 text-[9px] font-bold tracking-[0.12em] text-ink/40 uppercase">
            Workspace
          </p>

          <div className="flex flex-col gap-0.5">
            {NAV.map((item) => {
              const Icon = item.icon;

              return (
                <span
                  key={item.label}
                  className={`flex items-center gap-2.5 rounded-lg px-2.5 py-[7px] text-[11.5px] ${
                    item.active
                      ? 'bg-primary-soft/85 font-semibold text-primary-lift'
                      : 'text-ink/55'
                  }`}
                >
                  <Icon className="size-[15px] shrink-0" strokeWidth={1.7} />
                  {item.label}
                </span>
              );
            })}
          </div>

          <div className="mt-auto pt-4">
            <div className="rounded-lg border border-approve/25 bg-approve/8 px-2.5 py-2">
              <p className="flex items-center gap-1.5 text-[10px] font-bold text-approve">
                <span className="size-1.5 rounded-full bg-approve" />
                Facebook Page connected
              </p>
              <p className="mt-1 text-[9.5px] text-ink/50">TechMart</p>
            </div>

            <div className="mt-3 flex items-center gap-2 px-1">
              <span className="grid size-7 shrink-0 place-items-center rounded-full bg-primary-soft text-[9px] font-bold text-primary-lift">
                MS
              </span>
              <div className="min-w-0">
                <p className="truncate text-[10.5px] font-semibold text-ink">Md. Saikot Hossain</p>
                <p className="text-[9px] text-ink/45">SalesPilot</p>
              </div>
            </div>
          </div>
        </div>

        {/* --- Main column --------------------------------------------------- */}
        <div className="min-w-0">
          {/* Topbar. */}
          <div className="flex items-center justify-between gap-3 border-b border-rule px-4 py-3">
            <div className="min-w-0">
              <p className="text-[9.5px] text-ink/45">SalesPilot · AI Operations</p>
              <p className="sp-display truncate text-[15px] leading-snug font-semibold text-ink">
                Good to see you, Md.
              </p>
            </div>
            <span
              aria-hidden="true"
              className="hidden items-center gap-2 rounded-lg border border-rule bg-white/[0.03] px-3 py-2 text-[10.5px] text-ink/40 sm:inline-flex"
            >
              <Search className="size-3.5" strokeWidth={1.7} />
              Search products, customers…
            </span>
          </div>

          <div className="flex flex-col gap-3.5 p-4">
            {/* Greeting card. */}
            <div className="relative overflow-hidden rounded-xl border border-rule bg-white/[0.025] p-4 sm:p-5">
              <span
                aria-hidden="true"
                className="pointer-events-none absolute -top-10 -right-8 size-32 rounded-full bg-primary/12 blur-2xl"
              />
              <div className="relative flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
                <div className="min-w-0">
                  <span className="inline-flex items-center gap-1.5 rounded-full bg-primary-soft/90 px-2.5 py-1 text-[10px] font-bold text-primary-lift">
                    <Sparkles className="size-3" strokeWidth={2} aria-hidden="true" />
                    SalesPilot active
                  </span>
                  <p className="sp-display mt-2.5 text-[19px] leading-snug font-semibold text-ink sm:text-[22px]">
                    Good evening, Md. Saikot Hossain.
                  </p>
                  <p className="mt-1.5 max-w-md text-[12px] leading-relaxed text-ink/60">
                    Your routine customer work is being handled. Here are the decisions that still
                    need you today.
                  </p>
                </div>
                <span className="sp-cta inline-flex shrink-0 items-center gap-2 rounded-xl px-3.5 py-2.5 text-[11.5px] font-semibold text-canvas">
                  <Upload className="size-3.5" strokeWidth={2} aria-hidden="true" />
                  Create product post
                </span>
              </div>
            </div>

            {/* The four metric cards. */}
            <div className="grid grid-cols-2 gap-2.5 xl:grid-cols-4">
              <Metric
                icon={MessageSquareText}
                label="New inquiries"
                value={String(inquiries)}
                note="last 7 days"
              />
              <Metric icon={TrendingUp} label="Deals closed" value="0" note="of 0 negotiations" />
              <Metric
                icon={TriangleAlert}
                label="Needs your attention"
                value={pending ? '1' : '0'}
                note="across conversations"
                danger={pending}
              />
              <Metric icon={RefreshCw} label="Restock signals" value="0" note="none pending" />
            </div>

            {/* The two panels. */}
            <div className="grid gap-2.5 xl:grid-cols-[1.35fr_.85fr]">
              <div className="rounded-xl border border-rule bg-white/[0.025]">
                <div className="flex items-center justify-between gap-3 border-b border-rule px-4 py-3">
                  <div>
                    <p className="text-[12px] font-semibold text-ink">Needs your attention</p>
                    <p className="mt-0.5 text-[10px] text-ink/45">AI has handled the routine work.</p>
                  </div>
                  <span className="text-[10px] font-bold text-primary-lift">View all</span>
                </div>

                {/* Both states share one box and cross-fade, so the panel beside
                    this one never moves when a decision arrives or clears. */}
                <div className="relative min-h-[148px]">
                  <div
                    className={`absolute inset-0 grid place-items-center p-6 text-center transition-opacity duration-500 ${
                      pending ? 'opacity-0' : 'opacity-100'
                    }`}
                  >
                    <div>
                      <span
                        aria-hidden="true"
                        className="mx-auto grid size-10 place-items-center rounded-full bg-approve/12 text-approve"
                      >
                        <Check className="size-[18px]" strokeWidth={2} />
                      </span>
                      <p className="mt-3 text-[13px] font-semibold text-ink">
                        You&apos;re all caught up.
                      </p>
                      <p className="mt-1 text-[11px] text-ink/50">
                        SalesPilot is handling the routine work.
                      </p>
                    </div>
                  </div>

                  <div
                    className={`absolute inset-0 p-3.5 transition-opacity duration-500 ${
                      pending ? 'opacity-100' : 'opacity-0'
                    }`}
                  >
                    <div
                      className={`flex items-center gap-3 rounded-lg border px-3 py-2.5 transition-colors duration-500 ${
                        cleared
                          ? 'border-approve/30 bg-approve/8'
                          : 'border-over/25 bg-over-soft/50'
                      }`}
                    >
                      <span
                        aria-hidden="true"
                        className={`sp-tile ${cleared ? 'hue-green' : 'hue-rose'} grid size-8 shrink-0 place-items-center rounded-lg`}
                      >
                        {cleared ? (
                          <Check className="size-4" strokeWidth={2} />
                        ) : (
                          <Inbox className="size-4" strokeWidth={1.7} />
                        )}
                      </span>
                      <span className="min-w-0 flex-1">
                        <span className="flex flex-wrap items-center gap-2">
                          <span className="text-[11.5px] font-semibold text-ink">
                            Reply drafted for Nabila Islam
                          </span>
                          {cleared ? null : (
                            <span className="rounded-full bg-over/15 px-2 py-0.5 text-[9px] font-bold text-over">
                              Owner approval
                            </span>
                          )}
                        </span>
                        <span className="mt-0.5 block truncate text-[10.5px] text-ink/50">
                          {cleared ? 'Approved and sent by you.' : 'Asked about black, L size.'}
                        </span>
                      </span>
                      <ChevronRight className="size-4 shrink-0 text-ink/35" aria-hidden="true" />
                    </div>
                  </div>
                </div>
              </div>

              <div className="rounded-xl border border-rule bg-white/[0.025]">
                <div className="flex items-center justify-between gap-3 border-b border-rule px-4 py-3">
                  <div>
                    <p className="text-[12px] font-semibold text-ink">Growth snapshot</p>
                    <p className="mt-0.5 text-[10px] text-ink/45">All-time totals</p>
                  </div>
                  <span className="text-[10px] font-bold text-primary-lift">Analytics</span>
                </div>

                <div className="p-4">
                  <div className="flex items-end justify-between gap-3">
                    <div>
                      <p className="sp-numeric text-[26px] leading-none font-semibold text-ink transition-colors duration-500">
                        {total}
                      </p>
                      <p className="mt-1.5 text-[10px] text-ink/45">total inquiries handled</p>
                    </div>
                    <span
                      aria-hidden="true"
                      className="grid size-9 place-items-center rounded-xl bg-approve/12 text-approve"
                    >
                      <TrendingUp className="size-[18px]" strokeWidth={1.8} />
                    </span>
                  </div>

                  <dl className="mt-4 grid grid-cols-3 gap-1.5">
                    {[
                      { label: 'Inquiries', value: String(total) },
                      { label: 'Deals closed', value: '0' },
                      { label: 'Conversion', value: '—' },
                    ].map((stat) => (
                      <div key={stat.label} className="rounded-lg bg-white/[0.04] px-2.5 py-2">
                        <dt className="text-[9.5px] text-ink/45">{stat.label}</dt>
                        <dd className="sp-numeric mt-1 text-[14px] font-semibold text-ink">
                          {stat.value}
                        </dd>
                      </div>
                    ))}
                  </dl>
                </div>
              </div>
            </div>
          </div>
        </div>
      </div>

      <p aria-live="polite" className="sr-only">
        {beat >= Beat.SETTLED
          ? 'A new inquiry arrived, SalesPilot drafted the reply and raised it for approval, and it was sent once approved. Total inquiries handled is now 3.'
          : ''}
      </p>
    </div>
  );
}
