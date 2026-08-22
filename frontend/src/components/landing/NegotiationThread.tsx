'use client';

import { useEffect, useRef, useState } from 'react';

/**
 * The landing page's signature element: a real Messenger-shaped thread where the
 * price floor is drawn as an actual line across the conversation.
 *
 * It runs on a loop. The thread unfolds, holds on the escalation long enough to be
 * read, wipes, and starts over — so the payoff (the buyer pushes below the floor and
 * the co-pilot stops instead of countering) is on screen no matter when someone
 * arrives at it or how long they linger. One lap is a little over ten seconds, with
 * the payoff about six in.
 *
 * The approval beat is staged as a visible press, with a ripple out of the button
 * and the note flipping to "sent by you". A loop where the reply just turned green
 * on its own would be showing a message sending without the owner, which is exactly
 * what the page promises never happens.
 *
 * Numbers match the documented negotiation behaviour (floor held in code, first
 * counter conceding roughly a quarter of the gap), so the demo does not promise
 * anything the backend would not actually do.
 */

const FLOOR = 800;
const COUNTER = 950;
const LOWBALL = 700;

const taka = (amount: number) => `৳${amount.toLocaleString('en-US')}`;

// Each value is "this much of the thread is on screen". Ordered, so a step number
// doubles as a progress marker: `step >= ASK` is the whole visibility test, and
// winding back to a lower number clears everything above it in one assignment.
const Step = {
  IDLE: 0,
  TYPING_ASK: 1,
  ASK: 2,
  DRAFTING: 3,
  DRAFT: 4,
  ACTIONS: 5,
  SENT: 6,
  TYPING_LOWBALL: 7,
  LOWBALL_SHOWN: 8,
  FLOOR_LINE: 9,
  ESCALATED: 10,
} as const;

type StepValue = (typeof Step)[keyof typeof Step];

/**
 * The loop, as beats and how long each one holds. Written as durations rather than
 * offsets because the cycle has to be pausable and resumable anywhere in it — a
 * timeline of absolute times cannot be stopped halfway without re-basing every
 * entry after it.
 *
 * IDLE leads the cycle so the wipe reads as a deliberate reset rather than the
 * thread blinking out, and ESCALATED holds longest because it is the point.
 */
const SCRIPT: { step: StepValue; hold: number }[] = [
  { step: Step.IDLE, hold: 350 },
  { step: Step.TYPING_ASK, hold: 800 },
  { step: Step.ASK, hold: 500 },
  { step: Step.DRAFTING, hold: 800 },
  { step: Step.DRAFT, hold: 550 },
  { step: Step.ACTIONS, hold: 1250 },
  { step: Step.SENT, hold: 700 },
  { step: Step.TYPING_LOWBALL, hold: 800 },
  { step: Step.LOWBALL_SHOWN, hold: 550 },
  { step: Step.FLOOR_LINE, hold: 500 },
  { step: Step.ESCALATED, hold: 4800 },
];

const SENT_INDEX = SCRIPT.findIndex((entry) => entry.step === Step.SENT);

/**
 * One turn of the conversation. On wide screens the margin carries the system
 * annotation — the page gets more explanation on desktop, not more columns, which
 * is what keeps this off a three-across feature grid.
 */
function Turn({ children, note }: { children: React.ReactNode; note?: React.ReactNode }) {
  return (
    <div className="dordam-rise grid gap-1.5 lg:grid-cols-[minmax(0,1fr)_156px] lg:items-center lg:gap-6">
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

/** Buyer-side "typing" placeholder, shaped like the bubble it turns into. */
function Typing() {
  return (
    <div className="dordam-rise flex w-fit items-center gap-1.5 rounded-2xl rounded-tl-md border border-rule bg-white px-4 py-3.5 shadow-[0_1px_2px_rgba(19,26,23,0.05)]">
      {[0, 1, 2].map((dot) => (
        <span
          key={dot}
          className="dordam-typing-dot size-1.5 rounded-full bg-ink/45"
          style={{ animationDelay: `${dot * 160}ms` }}
        />
      ))}
      <span className="sr-only">Rima is typing</span>
    </div>
  );
}

function SendArrow() {
  return (
    <svg viewBox="0 0 16 16" aria-hidden="true" className="size-3.5">
      <path
        d="M2 8h11M9 4l4 4-4 4"
        fill="none"
        stroke="currentColor"
        strokeWidth="1.8"
        strokeLinecap="round"
        strokeLinejoin="round"
      />
    </svg>
  );
}

export function NegotiationThread() {
  const [step, setStep] = useState<StepValue>(Step.IDLE);
  const [onScreen, setOnScreen] = useState(false);
  const [tabVisible, setTabVisible] = useState(true);
  const [paused, setPaused] = useState(false);
  const [reduced, setReduced] = useState(false);

  const rootRef = useRef<HTMLDivElement>(null);
  // Survives pause/resume, so picking the loop back up continues the conversation
  // instead of restarting it.
  const cursor = useRef(0);

  // A loop that keeps ticking behind a scrolled-past section or a background tab is
  // just wasted battery, so every condition that means "nobody is watching" stops it.
  const running = onScreen && tabVisible && !paused && !reduced;

  useEffect(() => {
    const query = matchMedia('(prefers-reduced-motion: reduce)');
    const sync = () => setReduced(query.matches);

    query.addEventListener('change', sync);
    // Read once on a frame rather than inline: a setState in an effect body cascades
    // an extra render, and the initial value has to come from the client anyway.
    const frame = requestAnimationFrame(sync);

    return () => {
      cancelAnimationFrame(frame);
      query.removeEventListener('change', sync);
    };
  }, []);

  useEffect(() => {
    const sync = () => setTabVisible(document.visibilityState === 'visible');

    document.addEventListener('visibilitychange', sync);

    return () => document.removeEventListener('visibilitychange', sync);
  }, []);

  useEffect(() => {
    const node = rootRef.current;

    if (!node || typeof IntersectionObserver === 'undefined') {
      // No observer means no way to tell whether it is being watched; show the
      // finished thread rather than an empty box that never fills.
      const frame = requestAnimationFrame(() => setStep(Step.ESCALATED));

      return () => cancelAnimationFrame(frame);
    }

    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          setOnScreen(entry.isIntersecting);

          // Leaving the viewport rewinds the cycle, so coming back to the card always
          // opens on the first message rather than dropping into the middle of a
          // conversation that has been running unseen. An explicit pause still resumes
          // exactly where it stopped — that one is the visitor's own doing.
          if (!entry.isIntersecting) {
            cursor.current = 0;
          }
        }
      },
      // Half the card, not a third: at 0.3 the loop armed while only a sliver had
      // scrolled past the fold, so by the time the card was actually in view the
      // conversation was already half built.
      { threshold: 0.5 },
    );

    observer.observe(node);

    return () => observer.disconnect();
  }, []);

  // Under a reduced-motion preference the loop is not slowed down, it is skipped:
  // the whole conversation is simply already there, and stays there.
  useEffect(() => {
    if (!reduced) {
      return;
    }

    const frame = requestAnimationFrame(() => setStep(Step.ESCALATED));

    return () => cancelAnimationFrame(frame);
  }, [reduced]);

  // The engine. One chained timeout rather than a set of parallel ones, so pausing
  // is a single clearTimeout and the cursor is always the truth about where it is.
  useEffect(() => {
    if (!running) {
      return;
    }

    let timer: ReturnType<typeof setTimeout>;
    let cancelled = false;

    const beat = () => {
      if (cancelled) {
        return;
      }

      const entry = SCRIPT[cursor.current];

      setStep(entry.step);

      timer = setTimeout(() => {
        cursor.current = (cursor.current + 1) % SCRIPT.length;
        beat();
      }, entry.hold);
    };

    // Scheduled rather than called inline, for the same reason as above — and the
    // short lead-in also keeps a resume from snapping.
    timer = setTimeout(beat, 140);

    return () => {
      cancelled = true;
      clearTimeout(timer);
    };
  }, [running]);

  const finished = step >= Step.ESCALATED;
  const sent = step >= Step.SENT;

  return (
    <div ref={rootRef} className="dordam-stage overflow-hidden rounded-2xl">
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

        {/* An animation that starts on its own and never ends needs a way to stop it
            (WCAG 2.2.2), and the status badge was already the natural place to put
            one rather than adding a second piece of chrome beside it. */}
        {reduced ? null : (
          <button
            type="button"
            onClick={() => setPaused((value) => !value)}
            aria-label={paused ? 'Play the demo' : 'Pause the demo'}
            className="inline-flex shrink-0 items-center gap-1.5 rounded-full border border-rule bg-white/70 px-2.5 py-1 font-body text-[10px] font-semibold tracking-wide text-ink/55 transition hover:border-ink/20 hover:text-ink"
          >
            {paused ? (
              <svg viewBox="0 0 10 10" aria-hidden="true" className="size-2 fill-current">
                <path d="M2 1.2 8.4 5 2 8.8z" />
              </svg>
            ) : (
              <span className="dordam-pulse size-1.5 rounded-full bg-approve" aria-hidden="true" />
            )}
            {paused ? 'Paused' : 'Live demo'}
          </button>
        )}
      </div>

      {/* Holds the space the finished thread will occupy so the page below is not
          shoved down beat by beat as it plays. Values are the measured natural heights
          of the final state at each breakpoint — under-reserving here is a layout
          shift, and the empty room early on just reads as a thread with space left. */}
      <div className="flex min-h-[415px] flex-col gap-3.5 px-4 py-5 sm:min-h-[374px] sm:px-5 lg:min-h-[332px]">
        {step === Step.TYPING_ASK ? <Typing /> : null}

        {step >= Step.ASK ? (
          <Turn>
            <BuyerBubble>apu, last price koto?</BuyerBubble>
          </Turn>
        ) : null}

        {step === Step.DRAFTING ? (
          <p className="dordam-rise ml-auto font-body text-[11.5px] text-ink/40">
            reading the offer against your floor…
          </p>
        ) : null}

        {step >= Step.DRAFT ? (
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
        ) : null}

        {/* One Turn spans the offer and the press. Giving the press its own row put it
            in a different column and the tap looked like the button jumping sideways. */}
        {step >= Step.ACTIONS && step <= Step.SENT ? (
          <Turn note={sent ? undefined : `${taka(COUNTER)} clears your floor`}>
            <div className="flex flex-wrap items-center justify-end gap-3">
              {sent ? (
                <span
                  aria-hidden="true"
                  className="dordam-press relative inline-flex items-center gap-2 rounded-lg bg-gradient-to-b from-approve-lift to-approve px-4 py-2.5 font-body text-[13px] font-semibold text-white shadow-[0_1px_2px_rgba(19,26,23,0.12),0_6px_16px_-6px_rgba(12,92,61,0.55)]"
                >
                  <span className="dordam-ripple absolute inset-0 rounded-lg ring-2 ring-approve/50" />
                  Approve &amp; send
                  <SendArrow />
                </span>
              ) : (
                <>
                  <span className="font-body text-[12px] text-ink/50">
                    Nothing sends on its own.
                  </span>
                  <button
                    type="button"
                    onClick={() => {
                      cursor.current = SENT_INDEX;
                      setStep(Step.SENT);
                    }}
                    className="group inline-flex items-center gap-2 rounded-lg bg-gradient-to-b from-approve-lift to-approve px-4 py-2.5 font-body text-[13px] font-semibold text-white shadow-[0_1px_2px_rgba(19,26,23,0.12),0_6px_16px_-6px_rgba(12,92,61,0.55)] transition hover:brightness-110 motion-safe:duration-200 motion-safe:hover:-translate-y-px"
                  >
                    Approve &amp; send
                    <span className="transition-transform motion-safe:group-hover:translate-x-0.5">
                      <SendArrow />
                    </span>
                  </button>
                </>
              )}
            </div>
          </Turn>
        ) : null}

        {step === Step.TYPING_LOWBALL ? <Typing /> : null}

        {step >= Step.LOWBALL_SHOWN ? (
          <Turn>
            <BuyerBubble>
              na apu, <span className="dordam-numeric">{taka(LOWBALL)}</span> e diye den 🙏
            </BuyerBubble>
          </Turn>
        ) : null}

        {/* The device the page is built around: the floor is a line you can see,
            and the offer below it visibly falls under that line. */}
        {step >= Step.FLOOR_LINE ? (
          <div
            className="dordam-rise flex items-center gap-3 pt-1"
            role="separator"
            aria-label={`Your price floor is ${taka(FLOOR)}`}
          >
            <span className="dordam-numeric whitespace-nowrap font-body text-[10px] font-bold tracking-[0.14em] text-taka uppercase">
              your floor · {taka(FLOOR)}
            </span>
            <span className="dordam-draw flex-1 border-t border-dashed border-taka/50" />
          </div>
        ) : null}

        {step >= Step.ESCALATED ? (
          <Turn note="you decide this one">
            <div className="rounded-xl border border-over/25 bg-gradient-to-b from-over/[0.07] to-over/[0.03] px-4 py-3">
              <p className="flex items-center gap-2 font-body text-[12px] font-semibold text-over">
                <svg viewBox="0 0 16 16" aria-hidden="true" className="size-3.5 shrink-0">
                  <circle cx="8" cy="8" r="6.4" fill="none" stroke="currentColor" strokeWidth="1.6" />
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
        ) : null}
      </div>

      {/* Only the outcome is announced, and only once it lands. Narrating every beat
          of a loop would turn set dressing into an endless screen-reader monologue. */}
      <p aria-live="polite" className="sr-only">
        {finished
          ? `You approved a counter of ${taka(COUNTER)} and it was sent. The buyer then offered ${taka(LOWBALL)}, which is below your floor of ${taka(FLOOR)}, so it was escalated to you instead of being answered.`
          : ''}
      </p>
    </div>
  );
}
