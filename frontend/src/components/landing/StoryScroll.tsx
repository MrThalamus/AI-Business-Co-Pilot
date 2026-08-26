'use client';

import type { ComponentType } from 'react';
import { useReducedMotion, useScrollProgress } from '@/hooks/useLandingMotion';

/**
 * The product story, told down a rail the reader charges by scrolling.
 *
 * The rail is the section's argument — these five moments are one connected day,
 * not five features in a list — so it is drawn as a live connection rather than
 * a hairline. A charge advances down it as the section passes through the
 * viewport, a head glows at the leading edge, and each step lights, and starts
 * its own demonstration, as the charge reaches it. Reading the section *is* the
 * day advancing.
 *
 * Scroll-linked rather than timed: a rail that filled on its own schedule would
 * be decoration, and five demos playing at once would be a fireworks display.
 * Tied to scroll, exactly one thing is moving at a time and it stops whenever
 * the reader does.
 */

export type StoryStep = {
  index: string;
  icon: ComponentType<{ className?: string; strokeWidth?: number }>;
  /** `hue-*` class, matched to this step's module in the feature grid below. */
  hue: string;
  lead: string;
  text: string;
  Demo: ComponentType<{ lit: boolean }>;
};

export function StoryScroll({ steps }: { steps: StoryStep[] }) {
  const reduced = useReducedMotion();
  // Empty while the section's top is still low in the viewport, full once its
  // bottom has risen past the middle — chosen so the rail is always moving while
  // the steps are in the comfortable reading band, and never still needs scroll
  // once the last step has been read.
  const { ref, progress } = useScrollProgress<HTMLDivElement>({
    start: 0.78,
    end: 0.42,
    disabled: reduced,
  });

  const headVisible = !reduced && progress > 0.01 && progress < 0.99;

  return (
    <div
      ref={ref}
      className="relative"
      style={{ '--loop-progress': progress } as React.CSSProperties}
    >
      {/* Unlit track: always the full height, so the charge has somewhere to go. */}
      <span
        aria-hidden="true"
        className="absolute top-[22px] bottom-[22px] left-[21px] w-px bg-rule"
      />

      {/* The charge. A full-height gradient revealed by a mask that grows with
          progress, so the colour stays anchored to the whole rail instead of
          compressing into whatever length has been drawn so far. */}
      <span
        aria-hidden="true"
        className="sp-rail-fill absolute top-[22px] bottom-[22px] left-[21px] w-px bg-gradient-to-b from-primary via-violet to-approve"
      />

      {headVisible ? (
        <span
          aria-hidden="true"
          className="sp-rail-head absolute left-[21px] size-[7px] -translate-x-1/2 -translate-y-1/2 rounded-full bg-primary-lift"
        />
      ) : null}

      <ol className="list-none">
        {steps.map((step, index) => {
          const Icon = step.icon;
          const { Demo } = step;
          // Each marker sits at its own fraction of the rail so it lights as the
          // charge arrives rather than all of them together. The small negative
          // slack lets it light as the line reaches it, not a frame after.
          const lit = progress >= index / steps.length - 0.02;

          return (
            <li key={step.lead} className="relative pb-12 pl-[62px]">
              <span
                aria-hidden="true"
                className={`absolute top-0 left-0 grid size-[43px] place-items-center rounded-xl transition-all duration-500 ${
                  lit
                    ? `sp-tile ${step.hue}`
                    : 'bg-paper/70 text-ink/35 shadow-[inset_0_0_0_1px_var(--color-rule-strong)]'
                }`}
              >
                <Icon className="size-[18px]" strokeWidth={1.7} />
              </span>

              <p
                className={`sp-numeric text-[11px] font-bold tracking-[0.18em] transition-colors duration-500 ${
                  lit ? 'text-primary' : 'text-ink/45'
                }`}
              >
                {step.index}
              </p>
              <p
                className={`sp-display mt-1.5 text-[19px] leading-snug font-semibold transition-colors duration-500 sm:text-[21px] ${
                  lit ? 'text-ink' : 'text-ink/65'
                }`}
              >
                {step.lead}
              </p>
              <p className="mt-2 max-w-xl text-[14px] leading-relaxed text-ink/68">{step.text}</p>

              <div className="max-w-xl">
                <Demo lit={lit} />
              </div>
            </li>
          );
        })}
      </ol>

      {/* The close is the point of the section, so it is drawn as a turn in the
          sequence rather than as a trailing sentence in the steps' own style. */}
      <div className="relative pl-[62px]">
        <span
          aria-hidden="true"
          className={`absolute top-0 left-0 grid size-[43px] place-items-center rounded-xl transition-all duration-500 ${
            progress >= 0.98
              ? 'sp-tile hue-green'
              : 'bg-paper/70 text-ink/35 shadow-[inset_0_0_0_1px_var(--color-rule-strong)]'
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
        <p className="pt-3 text-[14px] leading-relaxed text-ink/68">
          Then you post the next thing, and it starts again — with the analytics from this round
          already counted.
        </p>
      </div>
    </div>
  );
}
