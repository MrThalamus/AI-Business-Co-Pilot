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
function Turn({ children, note }: { children: React.ReactNode; note?: string }) {
  return (
    <div className="grid gap-1.5 lg:grid-cols-[minmax(0,1fr)_150px] lg:items-center lg:gap-6">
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
    <div className="max-w-[85%] rounded-2xl rounded-tl-md border border-rule bg-white px-4 py-2.5">
      <p className="font-body text-[13px] leading-relaxed text-ink">{children}</p>
    </div>
  );
}

export function NegotiationThread() {
  const [sent, setSent] = useState(false);

  return (
    <div className="rounded-2xl border border-rule bg-white/60 p-3 sm:p-5">
      {/* Grounds the mock as a real DM surface rather than an abstract "chat UI". */}
      <div className="mb-5 flex items-center justify-between gap-3 border-b border-rule pb-3">
        <div className="flex items-center gap-2.5">
          <span className="grid size-7 shrink-0 place-items-center rounded-full bg-ink/5 font-body text-[11px] font-semibold text-ink/70">
            RA
          </span>
          <div className="min-w-0">
            <p className="font-body text-[12px] font-semibold text-ink">Rima Akter</p>
            <p className="font-body text-[10px] text-ink/45">Messenger · Blue Panjabi, L</p>
          </div>
        </div>
        {sent ? (
          <button
            type="button"
            onClick={() => setSent(false)}
            className="shrink-0 font-body text-[11px] font-semibold text-ink/50 underline underline-offset-4 transition hover:text-ink"
          >
            Replay
          </button>
        ) : null}
      </div>

      <div className="flex flex-col gap-3.5">
        <Turn>
          <BuyerBubble>apu, last price koto?</BuyerBubble>
        </Turn>

        <Turn note={sent ? 'sent by you' : 'written, not sent'}>
          <div
            className={
              sent
                ? 'ml-auto max-w-[85%] rounded-2xl rounded-tr-md bg-approve px-4 py-2.5'
                : 'ml-auto max-w-[85%] rounded-2xl rounded-tr-md border border-dashed border-approve/45 bg-approve/5 px-4 py-2.5'
            }
          >
            <p
              className={`font-body text-[13px] leading-relaxed ${sent ? 'text-white' : 'text-ink'}`}
            >
              {taka(COUNTER)} possible apu, ekdom last. Kal delivery dite parbo.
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
                className="inline-flex items-center gap-2 rounded-lg bg-approve px-4 py-2.5 font-body text-[13px] font-semibold text-white transition hover:bg-approve/90 motion-safe:duration-150"
              >
                Approve &amp; send
              </button>
            </div>
          </Turn>
        ) : null}

        {sent ? (
          <>
            <Turn>
              <BuyerBubble>na apu, {taka(LOWBALL)} e diye den 🙏</BuyerBubble>
            </Turn>

            {/* The device the page is built around: the floor is a line you can see,
                and the offer below it visibly falls under that line. */}
            <div
              className="flex items-center gap-3 pt-1"
              role="separator"
              aria-label={`Your price floor is ${taka(FLOOR)}`}
            >
              <span className="whitespace-nowrap font-body text-[10px] font-bold uppercase tracking-[0.14em] text-taka">
                your floor · {taka(FLOOR)}
              </span>
              <span className="flex-1 border-t border-dashed border-taka/50" />
            </div>

            <Turn note="you decide this one">
              <div className="rounded-xl border border-over/25 bg-over/5 px-4 py-3">
                <p className="font-body text-[12px] font-semibold text-over">
                  Under your line. Nothing drafted.
                </p>
                <p className="mt-1.5 font-body text-[12px] leading-relaxed text-ink/70">
                  {taka(LOWBALL)} is below the {taka(FLOOR)} you set. The floor is held in code, not
                  by the model — so it stops here and waits for you rather than talking itself down.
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
