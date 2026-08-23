'use client';

import { useEffect, useRef, useState } from 'react';

/**
 * The "One day, one thread" timeline, with the rail wired to the reader's own scroll.
 *
 * The rail is the section's argument — these moments are one connected day, not five
 * features in a list — so it is drawn as a live connection rather than a hairline. A
 * charged line advances down it as the section passes through the viewport, a soft head
 * glows at the leading edge, and each moment lights up as the line reaches it. Reading
 * the section *is* the day advancing.
 *
 * Progress is scroll-linked rather than looped on a timer: a line that filled on its own
 * schedule would be decoration, and would also be racing the negotiation demo further up
 * the page. Tied to scroll it stays still whenever the reader does.
 */

type Step = {
  icon: React.ComponentType<{ className?: string; strokeWidth?: number }>;
  /** The module hue class this moment belongs to, so the rail matches the grid below. */
  tone: string;
  lead: string;
  text: string;
};

// The rail charges between these two lines on screen: empty while the section's top is
// still low in the viewport, full once its bottom has risen past the middle. Chosen so
// the line is always moving while the steps are in the comfortable reading band, and
// never still needing scroll once the last step has been read.
const START_AT = 0.78;
const END_AT = 0.42;

export function DayLoop({ steps }: { steps: Step[] }) {
  const railRef = useRef<HTMLDivElement>(null);
  const [progress, setProgress] = useState(0);
  const [reduced, setReduced] = useState(false);

  useEffect(() => {
    const query = matchMedia('(prefers-reduced-motion: reduce)');
    const sync = () => setReduced(query.matches);

    query.addEventListener('change', sync);
    const frame = requestAnimationFrame(sync);

    return () => {
      cancelAnimationFrame(frame);
      query.removeEventListener('change', sync);
    };
  }, []);

  useEffect(() => {
    // With motion reduced the connection is simply already made — no travelling line,
    // every moment lit, nothing tied to scrolling.
    if (reduced) {
      return;
    }

    const node = railRef.current;

    if (!node) {
      return;
    }

    let frame = 0;

    const measure = () => {
      frame = 0;

      const rect = node.getBoundingClientRect();
      const start = window.innerHeight * START_AT;
      const span = start - window.innerHeight * END_AT + rect.height;
      const raw = (start - rect.top) / span;

      // Quantised to whole percent: the rail is a 1px line and a marker is either lit or
      // not, so finer resolution would only buy re-renders nobody can see.
      setProgress(Math.min(1, Math.max(0, Math.round(raw * 100) / 100)));
    };

    const onScroll = () => {
      // One measurement per frame at most — getBoundingClientRect in a raw scroll
      // handler forces layout on every event.
      if (!frame) {
        frame = requestAnimationFrame(measure);
      }
    };

    measure();
    window.addEventListener('scroll', onScroll, { passive: true });
    window.addEventListener('resize', onScroll, { passive: true });

    return () => {
      if (frame) {
        cancelAnimationFrame(frame);
      }

      window.removeEventListener('scroll', onScroll);
      window.removeEventListener('resize', onScroll);
    };
  }, [reduced]);

  const filled = reduced ? 1 : progress;

  // Each marker sits at its own fraction of the rail, so it lights the moment the line
  // arrives rather than all of them together. The small negative slack lets a marker
  // light as the line reaches it rather than a frame after.
  const litThrough = (index: number) => filled >= index / steps.length - 0.02;
  const headVisible = !reduced && filled > 0.01 && filled < 0.99;

  return (
    <div
      ref={railRef}
      className="relative"
      style={{ '--loop-progress': filled } as React.CSSProperties}
    >
      {/* Unlit track: always the full height, so the line has somewhere to travel to. */}
      <span
        aria-hidden="true"
        className="absolute top-[22px] bottom-[22px] left-[21px] w-px bg-rule"
      />

      {/* The charge itself. Full-height gradient revealed by a mask that grows with
          progress, so the colour stays anchored to the rail instead of compressing into
          whatever length has been drawn so far. */}
      <span
        aria-hidden="true"
        className="dordam-rail-fill absolute top-[22px] bottom-[22px] left-[21px] w-px bg-gradient-to-b from-approve via-taka/70 to-taka"
      />

      {headVisible ? (
        <span
          aria-hidden="true"
          className="dordam-rail-head absolute left-[21px] size-[7px] -translate-x-1/2 -translate-y-1/2 rounded-full bg-approve"
        />
      ) : null}

      <ol className="list-none">
        {steps.map((step, index) => {
          const Icon = step.icon;
          const lit = litThrough(index);

          return (
            <li key={step.lead} className="relative pb-10 pl-[62px]">
              <span
                aria-hidden="true"
                className={`dordam-corner-sm absolute top-0 left-0 grid size-[43px] place-items-center transition-all duration-500 ${
                  lit
                    ? `dordam-tile ${step.tone}`
                    : 'bg-paper/70 text-ink/25 shadow-[inset_0_0_0_1px_var(--color-rule-strong)]'
                }`}
              >
                <Icon className="size-[18px]" strokeWidth={1.7} />
              </span>
              <p
                className={`pt-1.5 font-body text-[16px] font-semibold transition-colors duration-500 ${
                  lit ? 'text-ink' : 'text-ink/70'
                }`}
              >
                {step.lead}
              </p>
              <p className="mt-2 max-w-xl font-body text-[14.5px] leading-relaxed text-ink/65">
                {step.text}
              </p>
            </li>
          );
        })}
      </ol>

      {/* The close is the point of the section, so it is drawn as a turn in the sequence
          rather than a trailing sentence in the steps' own style — dashed and in taka,
          because it is the hand-off, not a sixth step. */}
      <div className="relative pl-[62px]">
        <span
          aria-hidden="true"
          className={`dordam-corner-sm absolute top-0 left-0 grid size-[43px] place-items-center transition-all duration-500 ${
            filled >= 0.98
              ? 'dordam-tile-taka'
              : 'bg-paper/70 text-ink/25 shadow-[inset_0_0_0_1px_var(--color-rule-strong)]'
          }`}
        >
          <svg viewBox="0 0 24 24" className="size-[18px]" fill="none" stroke="currentColor">
            <path
              d="M3 12a9 9 0 1 0 2.6-6.4M3 4.5V10h5.5"
              strokeWidth="1.7"
              strokeLinecap="round"
              strokeLinejoin="round"
            />
          </svg>
        </span>
        <p className="pt-3 font-body text-[14.5px] leading-relaxed text-ink/65">
          Then you post the next thing, and it starts again.
        </p>
      </div>
    </div>
  );
}
