'use client';

import { Fragment, type ComponentType } from 'react';

/**
 * The page's one diagram of how a message becomes a reply.
 *
 * It appears three times — beside the hero simulator, under the price floor demo
 * and as the human-in-the-loop section — and it is the same component every time
 * on purpose. The claim of the page is that there is exactly one path from a
 * customer's message to a sent reply and that a human sits on it; drawing that
 * path three different ways would undercut the claim.
 *
 * Steps light in order as `active` advances. A step at or below `active` is lit;
 * everything past it is drawn unlit, so the diagram is always a position in a
 * process rather than a static row of boxes.
 *
 * The whole thing is one `role="img"` with a written-out label. Read node by
 * node a pipeline is a pile of two-word fragments; read as a sentence it is the
 * argument, so the sentence is what assistive tech is given.
 */

export type PipelineStep = {
  icon: ComponentType<{ className?: string; strokeWidth?: number }>;
  label: string;
  note?: string;
  /** `hue-*` class. Defaults to the indigo primary, which is the co-pilot's own hue. */
  hue?: string;
  /**
   * The human stage. Drawn a size larger with a green ring, because "you approve"
   * is the load-bearing step and a diagram where every node is equal would say
   * the opposite of what the section says.
   */
  emphasis?: boolean;
};

function Node({ step, lit, vertical }: { step: PipelineStep; lit: boolean; vertical: boolean }) {
  const Icon = step.icon;

  return (
    <div
      className={
        vertical
          ? 'flex items-center gap-3.5'
          : 'flex items-center gap-3.5 sm:flex-1 sm:flex-col sm:gap-2.5 sm:text-center'
      }
    >
      <span
        className={`grid ${step.emphasis ? 'size-12' : 'size-10'} shrink-0 place-items-center rounded-xl transition-all duration-500 ${
          lit
            ? `sp-tile ${step.hue ?? 'hue-blue'} ${step.emphasis ? 'ring-2 ring-approve/40' : ''}`
            : 'bg-paper/60 text-ink/35 shadow-[inset_0_0_0_1px_var(--color-rule)]'
        }`}
      >
        <Icon className={step.emphasis ? 'size-5' : 'size-[17px]'} strokeWidth={1.7} />
      </span>

      <div className="min-w-0">
        <p
          className={`text-[12.5px] leading-tight font-semibold transition-colors duration-500 ${
            lit ? 'text-ink' : 'text-ink/55'
          }`}
        >
          {step.label}
        </p>
        {step.note ? (
          <p
            className={`sp-numeric mt-1 text-[11px] leading-tight transition-colors duration-500 ${
              lit ? 'text-ink/68' : 'text-ink/45'
            }`}
          >
            {step.note}
          </p>
        ) : null}
      </div>
    </div>
  );
}

/**
 * The segment between two nodes. Dashes travel along it once the charge has
 * reached it — a still dashed line reads as a border, a moving one reads as
 * something being carried.
 *
 * A horizontal pipeline turns vertical below `sm` rather than shrinking: five
 * labelled nodes across a phone is five illegible nodes.
 */
function Connector({ lit, vertical }: { lit: boolean; vertical: boolean }) {
  const charged = lit ? 'hue-blue sp-flow-y' : 'bg-rule';

  if (vertical) {
    return <span aria-hidden="true" className={`ml-5 h-6 w-px shrink-0 ${charged}`} />;
  }

  return (
    <>
      <span aria-hidden="true" className={`ml-5 h-5 w-px shrink-0 sm:hidden ${charged}`} />
      <span
        aria-hidden="true"
        className={`mt-5 hidden h-px flex-1 self-start sm:block ${
          lit ? 'hue-blue sp-flow-x' : 'bg-rule'
        }`}
      />
    </>
  );
}

export function Pipeline({
  steps,
  active,
  orientation = 'horizontal',
  className = '',
  label,
}: {
  steps: PipelineStep[];
  /** Index of the furthest step reached. -1 leaves the whole diagram unlit. */
  active: number;
  orientation?: 'horizontal' | 'vertical';
  className?: string;
  /** Written-out summary of the whole flow. */
  label: string;
}) {
  const vertical = orientation === 'vertical';

  return (
    <div
      role="img"
      aria-label={label}
      className={`${className} flex flex-col ${vertical ? '' : 'sm:flex-row sm:items-start'}`}
    >
      {steps.map((step, index) => (
        <Fragment key={step.label}>
          <Node step={step} lit={index <= active} vertical={vertical} />
          {index < steps.length - 1 ? (
            <Connector lit={index < active} vertical={vertical} />
          ) : null}
        </Fragment>
      ))}
    </div>
  );
}
