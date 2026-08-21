'use client';

import { useState } from 'react';

/**
 * The landing page's signature element: a real Messenger-shaped thread where the
 * price floor is drawn as an actual line across the conversation.
 *
 * The visitor performs the product's core gesture themselves — tap "Approve & send"
 * and the draft moves out as a sent message. The reward for tapping is the second
 * act: the buyer pushes below the floor, and the co-pilot *stops* instead of
 * countering. That refusal is the pitch, so it is a real interaction rather than a
 * screenshot or an autoplaying reel.
 *
 * Numbers match the documented negotiation behaviour (floor held in code, first
 * counter conceding roughly a quarter of the gap), so the demo does not promise
 * anything the backend would not actually do.
 */

const FLOOR = 800;
const COUNTER = 950;
const LOWBALL = 700;

const taka = (amount: number) => `৳${amount.toLocaleString('en-US')}`;

/**
 * One turn of the conversation. On wide screens the margin carries the system
 * annotation — the page gets more explanation on desktop, not more columns, which
 * is what keeps this off a three-across feature grid.
 */
function Turn({
  children,
  note,
  delay = 0,
  animate = false,
}: {
  children: React.ReactNode;
  note?: string;
  /** Stagger for the turns that appear after the tap, in ms. */
  delay?: number;
  animate?: boolean;
}) {
  return (
    <div
      className={`grid gap-1.5 lg:grid-cols-[minmax(0,1fr)_156px] lg:items-center lg:gap-6 ${
        animate ? 'dordam-rise' : ''
      }`}
      style={animate ? ({ '--rise-delay': `${delay}ms` } as React.CSSProperties) : undefined}
    >
      <div className="min-w-0">{children}</div>
      {note ? (
        <p className="font-body text-[11px] leading-snug text-ink/45 lg:text-right">{note}</p>
      ) : (
        <span aria-hidden="true" className="hidden lg:block" />
      )}
    </div>
  );
}

function BuyerBubble({ children }: { children: React.ReactNode }) {
  return (
    <div className="w-fit max-w-[85%] rounded-2xl rounded-tl-md border border-rule bg-white px-4 py-2.5 shadow-[0_1px_2px_rgba(19,26,23,0.05)]">
      <p className="font-body text-[13px] leading-relaxed text-ink">{children}</p>
    </div>
  );
}

export function NegotiationThread() {
  const [sent, setSent] = useState(false);

  return (
    <div className="dordam-stage overflow-hidden rounded-2xl">
      {/* Grounds the mock as a real DM surface rather than an abstract "chat UI". */}
      <div className="flex items-center justify-between gap-3 border-b border-rule bg-gradient-to-b from-paper/70 to-transparent px-4 py-3.5 sm:px-5">
        <div className="flex min-w-0 items-center gap-2.5">
          <span className="grid size-8 shrink-0 place-items-center rounded-full bg-gradient-to-br from-ink/10 to-ink/[0.04] font-body text-[11px] font-semibold text-ink/70 ring-1 ring-ink/5">
            RA
          </span>
          <div className="min-w-0">
            <p className="truncate font-body text-[12.5px] font-semibold text-ink">Rima Akter</p>
            <p className="truncate font-body text-[10.5px] text-ink/45">
              Messenger · Blue Panjabi, L
            </p>
          </div>
        </div>

        {sent ? (
          <button
            type="button"
            onClick={() => setSent(false)}
            className="shrink-0 rounded-md px-2 py-1 font-body text-[11px] font-semibold text-ink/50 underline underline-offset-4 transition hover:bg-ink/5 hover:text-ink"
          >
            Replay
          </button>
        ) : (
          <span className="inline-flex shrink-0 items-center gap-1.5 rounded-full border border-rule bg-white/70 px-2.5 py-1 font-body text-[10px] font-semibold tracking-wide text-ink/55">
            <span className="dordam-pulse size-1.5 rounded-full bg-approve" aria-hidden="true" />
            Live demo
          </span>
        )}
      </div>

      <div className="flex flex-col gap-3.5 px-4 py-5 sm:px-5">
        <Turn>
          <BuyerBubble>apu, last price koto?</BuyerBubble>
        </Turn>

        <Turn note={sent ? 'sent by you' : 'written, not sent'}>
          <div
            className={
              sent
                ? 'ml-auto w-fit max-w-[85%] rounded-2xl rounded-tr-md bg-gradient-to-br from-approve-lift to-approve px-4 py-2.5 shadow-[0_4px_12px_-4px_rgba(12,92,61,0.45)] transition-colors duration-300'
                : 'ml-auto w-fit max-w-[85%] rounded-2xl rounded-tr-md border border-dashed border-approve/45 bg-approve/[0.06] px-4 py-2.5 transition-colors duration-300'
            }
          >
            <p
              className={`font-body text-[13px] leading-relaxed ${sent ? 'text-white' : 'text-ink'}`}
            >
              <span className="dordam-numeric">{taka(COUNTER)}</span> possible apu, ekdom last. Kal
              delivery dite parbo.
            </p>
          </div>
        </Turn>

        {!sent ? (
          <Turn note={`${taka(COUNTER)} clears your floor`}>
            <div className="flex flex-wrap items-center justify-end gap-3">
              <span className="font-body text-[12px] text-ink/50">Nothing sends on its own.</span>
              <button
                type="button"
                onClick={() => setSent(true)}
                className="group inline-flex items-center gap-2 rounded-lg bg-gradient-to-b from-approve-lift to-approve px-4 py-2.5 font-body text-[13px] font-semibold text-white shadow-[0_1px_2px_rgba(19,26,23,0.12),0_6px_16px_-6px_rgba(12,92,61,0.55)] transition hover:brightness-110 motion-safe:duration-200 motion-safe:hover:-translate-y-px"
              >
                Approve &amp; send
                <svg
                  viewBox="0 0 16 16"
                  aria-hidden="true"
                  className="size-3.5 transition-transform motion-safe:group-hover:translate-x-0.5"
                >
                  <path
                    d="M2 8h11M9 4l4 4-4 4"
                    fill="none"
                    stroke="currentColor"
                    strokeWidth="1.8"
                    strokeLinecap="round"
                    strokeLinejoin="round"
                  />
                </svg>
              </button>
            </div>
          </Turn>
        ) : null}

        {sent ? (
          <>
            <Turn animate delay={120}>
              <BuyerBubble>
                na apu, <span className="dordam-numeric">{taka(LOWBALL)}</span> e diye den 🙏
              </BuyerBubble>
            </Turn>

            {/* The device the page is built around: the floor is a line you can see,
                and the offer below it visibly falls under that line. */}
            <div
              className="dordam-rise flex items-center gap-3 pt-1"
              style={{ '--rise-delay': '300ms' } as React.CSSProperties}
              role="separator"
              aria-label={`Your price floor is ${taka(FLOOR)}`}
            >
              <span className="dordam-numeric whitespace-nowrap font-body text-[10px] font-bold tracking-[0.14em] text-taka uppercase">
                your floor · {taka(FLOOR)}
              </span>
              <span
                className="dordam-draw flex-1 border-t border-dashed border-taka/50"
                style={{ animationDelay: '340ms' }}
              />
            </div>

            <Turn note="you decide this one" animate delay={460}>
              <div className="rounded-xl border border-over/25 bg-gradient-to-b from-over/[0.07] to-over/[0.03] px-4 py-3">
                <p className="flex items-center gap-2 font-body text-[12px] font-semibold text-over">
                  <svg viewBox="0 0 16 16" aria-hidden="true" className="size-3.5 shrink-0">
                    <circle
                      cx="8"
                      cy="8"
                      r="6.4"
                      fill="none"
                      stroke="currentColor"
                      strokeWidth="1.6"
                    />
                    <path
                      d="M8 4.6v4.2M8 11.2v.2"
                      stroke="currentColor"
                      strokeWidth="1.8"
                      strokeLinecap="round"
                    />
                  </svg>
                  Under your line. Nothing drafted.
                </p>
                <p className="mt-1.5 font-body text-[12px] leading-relaxed text-ink/70">
                  <span className="dordam-numeric">{taka(LOWBALL)}</span> is below the{' '}
                  <span className="dordam-numeric">{taka(FLOOR)}</span> you set. The floor is held in
                  code, not by the model — so it stops here and waits for you rather than talking
                  itself down.
                </p>
              </div>
            </Turn>
          </>
        ) : null}
      </div>

      <p aria-live="polite" className="sr-only">
        {sent
          ? `Reply sent. The buyer countered at ${taka(LOWBALL)}, which is below your floor of ${taka(FLOOR)}, so it was escalated to you.`
          : ''}
      </p>
    </div>
  );
}
