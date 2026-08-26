'use client';

import { useMemo, useState } from 'react';
import {
  BadgeCheck,
  MessageCircle,
  PenLine,
  Send,
  ShieldCheck,
  Sparkles,
} from 'lucide-react';
import { Pipeline, type PipelineStep } from '@/components/landing/Pipeline';
import { taka } from '@/components/landing/money';
import { useInView, useReducedMotion, useSequence } from '@/hooks/useLandingMotion';

/**
 * The first screen's argument, and the reason the hero has no illustration.
 *
 * Four real customer messages land the way they actually land — one after
 * another, faster than anyone can answer them — and then one of them is walked
 * all the way through the product: intent read, floor checked, reply written,
 * held for the owner, sent on their tap. Someone who watches this for ten
 * seconds and reads nothing else knows what SalesPilot is.
 *
 * Every element is mounted for the whole cycle and animated with opacity and
 * transform only. Nothing is added to or removed from the flow mid-loop, so the
 * tallest thing this component will ever be is the height it occupies from first
 * paint — which on the one block guaranteed to be above the fold is the
 * difference between a clean CLS and a bad one.
 */

const PRICE = 1800;
const FLOOR = 1650;
const COUNTER = 1700;

const INCOMING = [
  { who: 'Rima', initials: 'RA', text: 'apu, last price?' },
  { who: 'Shuvo', initials: 'SH', text: 'delivery charge koto?' },
  { who: 'Nabila', initials: 'NI', text: 'available in L?' },
  { who: 'Tanvir', initials: 'TH', text: 'when will this be restocked?' },
];

// Ordered, so a beat number doubles as a progress marker: `beat >= DRAFT` is the
// whole visibility test for anything that appears at or after the draft.
const Beat = {
  RESET: 0,
  M1: 1,
  M2: 2,
  M3: 3,
  M4: 4,
  READ: 5,
  INTENT: 6,
  RULES: 7,
  DRAFT: 8,
  APPROVE: 9,
  SENT: 10,
} as const;

/**
 * The messages come in quickly and close together — that pace *is* the problem
 * statement — and then the processing slows right down, because that half is
 * something to read rather than something to feel. SENT holds longest: it is the
 * payoff, and the loop should not wipe it before it has landed.
 */
const SCRIPT = [
  { hold: 420 }, // RESET
  { hold: 620 },
  { hold: 620 },
  { hold: 620 },
  { hold: 780 },
  { hold: 760 }, // READ
  { hold: 900 }, // INTENT
  { hold: 950 }, // RULES
  { hold: 900 }, // DRAFT
  { hold: 1500 }, // APPROVE
  { hold: 3200 }, // SENT
] as const;

function Dots() {
  return (
    <span className="inline-flex items-center gap-1" aria-hidden="true">
      {[0, 1, 2].map((dot) => (
        <span
          key={dot}
          className="sp-typing-dot size-1 rounded-full bg-primary-lift"
          style={{ animationDelay: `${dot * 160}ms` }}
        />
      ))}
    </span>
  );
}

export function HeroDemo() {
  const reduced = useReducedMotion();
  const { ref, inView } = useInView<HTMLDivElement>({ once: false, threshold: 0.35 });
  const [paused, setPaused] = useState(false);

  const { beat, jumpTo } = useSequence(SCRIPT, { active: inView && !paused, reduced });

  const steps: PipelineStep[] = useMemo(
    () => [
      { icon: MessageCircle, label: 'Customer message', note: '“last price?”', hue: 'hue-sky' },
      { icon: Sparkles, label: 'Intent detected', note: 'price negotiation', hue: 'hue-blue' },
      { icon: ShieldCheck, label: 'Business rules checked', note: `floor ${taka(FLOOR)}`, hue: 'hue-amber' },
      { icon: PenLine, label: 'Reply drafted', note: 'in your voice', hue: 'hue-violet' },
      { icon: BadgeCheck, label: 'Your approval', note: 'held, not sent', hue: 'hue-green', emphasis: true },
      { icon: Send, label: 'Sent', note: `${taka(COUNTER)} offered`, hue: 'hue-green' },
    ],
    [],
  );

  // The pipeline is unlit until the co-pilot actually picks the thread up, so the
  // first half of the loop reads as "messages piling up" and not as "working".
  const active = beat < Beat.READ ? -1 : beat - Beat.READ;
  const sent = beat >= Beat.SENT;
  const drafted = beat >= Beat.DRAFT;

  return (
    <div ref={ref} className="sp-stage overflow-hidden">
      {/* Grounds the mock as a real Page inbox rather than an abstract "chat UI". */}
      <div className="flex items-center justify-between gap-3 border-b border-rule bg-gradient-to-b from-white/[0.04] to-transparent px-4 py-3 sm:px-5">
        <div className="flex min-w-0 items-center gap-2.5">
          <span className="hue-sky sp-tile grid size-8 shrink-0 place-items-center rounded-lg text-[10px] font-bold">
            RC
          </span>
          <div className="min-w-0">
            <p className="truncate text-[12.5px] font-semibold text-ink">Rupa&apos;s Collection</p>
            <p className="sp-numeric truncate text-[10.5px] text-ink/65">
              Messenger · Blue Panjabi, L · {taka(PRICE)}
            </p>
          </div>
        </div>

        {/* An animation that starts on its own and runs longer than five seconds
            needs a way to stop it (WCAG 2.2.2), and the status badge is the
            natural place for it rather than a second piece of chrome beside it. */}
        {reduced ? null : (
          <button
            type="button"
            onClick={() => setPaused((value) => !value)}
            aria-label={paused ? 'Play the demo' : 'Pause the demo'}
            className="inline-flex shrink-0 items-center gap-1.5 rounded-full border border-rule bg-paper/70 px-2.5 py-1 text-[10px] font-semibold tracking-wide text-ink/68 transition hover:border-primary/40 hover:text-ink"
          >
            {paused ? (
              <svg viewBox="0 0 10 10" aria-hidden="true" className="size-2 fill-current">
                <path d="M2 1.2 8.4 5 2 8.8z" />
              </svg>
            ) : (
              <span className="sp-pulse size-1.5 rounded-full bg-approve" aria-hidden="true" />
            )}
            {paused ? 'Paused' : 'Live'}
          </button>
        )}
      </div>

      <div className="grid gap-5 p-4 sm:p-5 lg:grid-cols-[minmax(0,1fr)_minmax(0,15.5rem)] lg:gap-6">
        {/* --- The thread ------------------------------------------------- */}
        <div>
          <ul className="flex list-none flex-col gap-2">
            {INCOMING.map((message, index) => {
              const shown = beat >= Beat.M1 + index;
              // The first message is the one that gets walked through the
              // product, so it is visibly picked up rather than just answered.
              const picked = index === 0 && beat >= Beat.READ;

              return (
                <li
                  key={message.who}
                  className={`flex items-center gap-2.5 transition-all duration-500 ease-out ${
                    shown ? 'translate-y-0 opacity-100' : 'translate-y-2 opacity-0'
                  }`}
                >
                  <span
                    aria-hidden="true"
                    className="grid size-7 shrink-0 place-items-center rounded-full bg-white/[0.06] text-[9.5px] font-semibold text-ink/68 ring-1 ring-white/10"
                  >
                    {message.initials}
                  </span>
                  <span
                    className={`min-w-0 rounded-2xl rounded-tl-md border px-3.5 py-2 text-[13px] text-ink transition-all duration-500 ${
                      picked
                        ? 'border-primary/45 bg-primary-soft/80 shadow-[0_0_0_3px_rgba(74,155,255,0.1)]'
                        : 'border-rule bg-white/[0.035]'
                    }`}
                  >
                    {message.text}
                  </span>
                </li>
              );
            })}
          </ul>

          {/* --- The answer -------------------------------------------------
              Fixed height, so the four messages above never shift when the
              draft appears underneath them. */}
          <div className="mt-4 min-h-[126px] border-t border-rule pt-4">
            <div
              className={`transition-all duration-500 ease-out ${
                drafted ? 'translate-y-0 opacity-100' : 'translate-y-2 opacity-0'
              }`}
            >
              <p className="flex items-center gap-2 text-[10.5px] font-bold tracking-[0.14em] text-ink/55 uppercase">
                {sent ? (
                  <>
                    <BadgeCheck className="size-3.5 text-approve" aria-hidden="true" />
                    Sent by you
                  </>
                ) : (
                  <>
                    Drafted for Rima
                    <Dots />
                  </>
                )}
              </p>

              <div
                className={`mt-2 ml-auto w-fit max-w-[92%] rounded-2xl rounded-tr-md px-3.5 py-2.5 transition-colors duration-500 ${
                  sent
                    ? 'bg-gradient-to-br from-approve-lift to-approve text-canvas shadow-[0_6px_18px_-8px_rgba(37,211,102,0.6)]'
                    : 'border border-dashed border-primary/45 bg-primary-soft/70 text-ink'
                }`}
              >
                <p className="text-[13px] leading-relaxed">
                  <span className="sp-numeric font-semibold">{taka(COUNTER)}</span> e hobe apu, ekdom
                  last. Dhaka delivery free — kal pathiye dibo.
                </p>
              </div>

              <div className="mt-3 flex h-10 items-center justify-end gap-3">
                {sent ? (
                  <span className="sp-press relative inline-flex items-center gap-2 rounded-lg bg-gradient-to-b from-approve-lift to-approve px-4 py-2.5 text-[12.5px] font-semibold text-canvas">
                    <span
                      aria-hidden="true"
                      className="sp-ripple absolute inset-0 rounded-lg ring-2 ring-approve/50"
                    />
                    Approved
                    <BadgeCheck className="size-4" aria-hidden="true" />
                  </span>
                ) : (
                  <>
                    <span className="hidden text-[11.5px] text-ink/60 sm:inline">
                      Nothing sends on its own.
                    </span>
                    <button
                      type="button"
                      // Skips the loop straight to the send, so the visitor can
                      // perform the approval the page is arguing for instead of
                      // waiting to watch it happen.
                      onClick={() => jumpTo(Beat.SENT)}
                      disabled={beat < Beat.APPROVE}
                      aria-label="Approve and send the drafted reply in this demo"
                      className="group inline-flex items-center gap-2 rounded-lg bg-gradient-to-b from-approve-lift to-approve px-4 py-2.5 text-[12.5px] font-semibold text-canvas shadow-[0_6px_18px_-8px_rgba(37,211,102,0.7)] transition disabled:pointer-events-none disabled:opacity-35 motion-safe:duration-200 hover:brightness-110 motion-safe:hover:-translate-y-px"
                    >
                      Approve &amp; send
                      <Send
                        className="size-3.5 transition-transform motion-safe:group-hover:translate-x-0.5"
                        aria-hidden="true"
                      />
                    </button>
                  </>
                )}
              </div>
            </div>
          </div>
        </div>

        {/* --- The path it took --------------------------------------------- */}
        <div className="rounded-xl border border-rule bg-canvas/50 p-4 lg:p-4">
          <p className="text-[10.5px] font-bold tracking-[0.14em] text-ink/55 uppercase">
            What SalesPilot did
          </p>
          <Pipeline
            className="mt-4"
            orientation="vertical"
            steps={steps}
            active={active}
            label={`A customer message is read, its intent detected as a price negotiation, checked against your floor of ${taka(FLOOR)}, drafted as a reply in your voice, held for your approval, and only then sent.`}
          />
        </div>
      </div>

      {/* Only the outcome is announced, and only once it lands. Narrating every
          beat of a loop would turn set dressing into an endless monologue. */}
      <p aria-live="polite" className="sr-only">
        {sent
          ? `Four customer messages arrived. SalesPilot read the first, checked it against your floor of ${taka(FLOOR)}, drafted a counter of ${taka(COUNTER)}, and sent it after you approved.`
          : ''}
      </p>
    </div>
  );
}
