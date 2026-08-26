'use client';

import {
  BellRing,
  Calculator,
  ChartColumn,
  Handshake,
  ImagePlus,
  Inbox,
  MessageCircle,
  NotebookPen,
  Package,
  Store,
  Table2,
} from 'lucide-react';
import { Logo } from '@/components/Logo';
import { Wordmark } from '@/components/Wordmark';
import { useInView, useReducedMotion, useSequence } from '@/hooks/useLandingMotion';

/**
 * "Six jobs. One screen." — argued by actually collapsing the six.
 *
 * Seven tools orbit the seller, each tethered to them by a line, because that is
 * what the arrangement really is: not a workflow, a person being pulled at from
 * seven directions. The orbit then pulls in and shrinks away while one SalesPilot
 * window comes up to meet it — one thing zooming out as the other zooms in, in
 * the space it vacates.
 *
 * It cycles on its own for as long as the panel is on screen, and stops dead the
 * moment it is not. Deliberately *not* scrubbed by scroll position: a reader who
 * stops moving mid-scroll would be left with a half-collapsed diagram frozen
 * between two states, which means nothing on its own. On a loop the argument
 * makes itself however long they look at it and from wherever they arrived.
 *
 * All of it runs off one boolean. Each tool's offset from the centre is authored
 * in px and multiplied by a spread of 1 or 0, so both ends of the animation are
 * `translate() translate()` over resolved lengths and the browser interpolates
 * between them on the compositor. That is also what lets the whole orbit shrink
 * on a phone by changing one custom property rather than re-authoring positions.
 */

const ORBIT = [
  { icon: Store, label: 'Facebook', dx: -196, dy: -96 },
  { icon: MessageCircle, label: 'Comments', dx: 4, dy: -132 },
  { icon: Inbox, label: 'Messenger', dx: 200, dy: -92 },
  { icon: Calculator, label: 'Calculator', dx: 236, dy: 34 },
  { icon: NotebookPen, label: 'Notes', dx: 118, dy: 128 },
  { icon: Table2, label: 'Spreadsheet', dx: -122, dy: 130 },
  { icon: Package, label: 'Stock list', dx: -238, dy: 30 },
];

// Six, because the headline says six. Comments and Inbox are separate modules in
// the product and separate items in the app's own sidebar; folding them into one
// tile here to make the picture tidier is exactly the kind of thing that makes a
// landing page stop matching the thing it is selling.
const TABS = [
  { icon: ImagePlus, label: 'Content', hue: 'hue-violet' },
  { icon: MessageCircle, label: 'Comments', hue: 'hue-blue' },
  { icon: Inbox, label: 'Inbox', hue: 'hue-sky' },
  { icon: Handshake, label: 'Pricing', hue: 'hue-amber' },
  { icon: ChartColumn, label: 'Analytics', hue: 'hue-teal' },
  { icon: BellRing, label: 'Restock', hue: 'hue-pink' },
];

/**
 * Two beats on a loop while the panel is on screen: seven apps, then one screen,
 * then back. The "before" beat is the shorter of the two — it is a situation the
 * reader recognises in a second, where the "after" is the one they are being
 * asked to take in. Both are long enough that the panel is at rest for most of
 * the time it is being looked at; a picture that is permanently mid-transition
 * never lets either state land.
 */
const SCRIPT = [
  { hold: 2400 }, // seven apps, one person
  { hold: 3600 }, // one screen
] as const;

export function BeforeAfter() {
  const reduced = useReducedMotion();
  // Half the panel has to be on screen: the collapse happens at its centre, and
  // running the loop while a sliver is showing plays it where nobody can see it.
  const { ref, inView } = useInView<HTMLDivElement>({
    once: false,
    threshold: 0.5,
    rootMargin: '0px',
  });
  // Under reduced motion useSequence hands back the last beat and stays there,
  // so the reader is simply given the answer — never the same loop run slower.
  const { beat } = useSequence(SCRIPT, { active: inView, reduced });

  const collapsed = beat === 1;
  const spread = collapsed ? 0 : 1;

  return (
    <div
      ref={ref}
      // --k scales the whole orbit down rather than reflowing it, so a phone gets
      // the same picture at a size that fits instead of a different one.
      className="sp-stage relative h-[440px] overflow-hidden [--k:0.46] sm:h-[480px] sm:[--k:0.7] lg:h-[540px] lg:[--k:1]"
    >
      {/* --- Before: seven tools, one person ------------------------------- */}
      <div
        aria-hidden="true"
        style={{
          opacity: collapsed ? 0 : 1,
          transform: `scale(${collapsed ? 0.82 : 1})`,
          transition: collapsed
            ? 'opacity 700ms cubic-bezier(0.4, 0, 0.2, 1), transform 1100ms cubic-bezier(0.65, 0, 0.35, 1)'
            : 'opacity 600ms cubic-bezier(0.4, 0, 0.2, 1) 260ms, transform 1000ms cubic-bezier(0.16, 1, 0.3, 1) 180ms',
        }}
        className="absolute inset-0"
      >
        <p className="absolute top-4 left-4 text-[10.5px] font-bold tracking-[0.14em] text-ink/55 uppercase sm:top-5 sm:left-6">
          Before
        </p>

        {ORBIT.map((tool) => {
          const Icon = tool.icon;
          const length = Math.hypot(tool.dx, tool.dy);
          const angle = (Math.atan2(tool.dy, tool.dx) * 180) / Math.PI;

          return (
            <div
              key={tool.label}
              style={{
                transform: `translate(-50%, -50%) translate(calc(${tool.dx} * 1px * var(--k) * ${spread}), calc(${tool.dy} * 1px * var(--k) * ${spread}))`,
                transition: 'transform 1100ms cubic-bezier(0.65, 0, 0.35, 1)',
              }}
              className="absolute top-1/2 left-1/2 flex flex-col items-center gap-1.5"
            >
              {/* The tether, drawn from the tool back towards the centre and
                  reeled in on scaleX, so it stays a compositor job rather than a
                  width animation that relayouts on every frame. */}
              <span
                style={{
                  width: `calc(${length} * 1px * var(--k))`,
                  transform: `rotate(${angle + 180}deg) scaleX(${spread})`,
                  transition: 'transform 1100ms cubic-bezier(0.65, 0, 0.35, 1)',
                }}
                className="absolute top-5 left-1/2 h-px origin-left bg-gradient-to-r from-over/45 to-transparent"
              />
              <span className="relative grid size-10 place-items-center rounded-xl border border-rule bg-paper-lift/90 text-ink/70 shadow-[0_10px_24px_-14px_rgba(1,5,14,0.9)] sm:size-11">
                <Icon className="size-[18px]" strokeWidth={1.6} />
              </span>
              <span className="relative text-[10.5px] font-medium whitespace-nowrap text-ink/60">
                {tool.label}
              </span>
            </div>
          );
        })}

        {/* The seller. Stays put while everything else moves, because they are
            the fixed point of both pictures. */}
        <div className="absolute top-1/2 left-1/2 flex -translate-x-1/2 -translate-y-1/2 flex-col items-center gap-2">
          <span className="hue-rose sp-tile grid size-14 place-items-center rounded-2xl text-[13px] font-bold">
            You
          </span>
          <span className="sp-numeric rounded-full bg-over/12 px-2.5 py-0.5 text-[10.5px] font-semibold text-over ring-1 ring-over/25 ring-inset">
            7 tabs, 1 a.m.
          </span>
        </div>
      </div>

      {/* --- After: one window --------------------------------------------- */}
      <div
        style={{
          opacity: collapsed ? 1 : 0,
          transform: `scale(${collapsed ? 1 : 0.86})`,
          transition: collapsed
            ? 'opacity 700ms cubic-bezier(0.4, 0, 0.2, 1) 320ms, transform 1000ms cubic-bezier(0.16, 1, 0.3, 1) 260ms'
            : 'opacity 450ms cubic-bezier(0.4, 0, 0.2, 1), transform 700ms cubic-bezier(0.65, 0, 0.35, 1)',
          // Kept out of hit-testing and the a11y tree until it is actually the
          // thing on screen, so the two layers never both answer a tap.
          pointerEvents: collapsed ? 'auto' : 'none',
        }}
        aria-hidden={!collapsed}
        className="absolute inset-0 grid place-items-center p-4 sm:p-6"
      >
        <div className="w-full max-w-lg">
          <p className="mb-3 text-[10.5px] font-bold tracking-[0.14em] text-primary uppercase">
            After
          </p>

          <div className="sp-card overflow-hidden">
            <div className="flex items-center gap-2.5 border-b border-rule px-4 py-3">
              <Logo className="size-4 shrink-0 text-primary" />
              <Wordmark className="sp-display text-[14px] leading-snug font-semibold" />
              <span className="ml-auto inline-flex items-center gap-1.5 rounded-full bg-approve/12 px-2.5 py-1 text-[10px] font-semibold text-approve ring-1 ring-approve/25 ring-inset">
                <span className="sp-pulse size-1.5 rounded-full bg-approve" aria-hidden="true" />
                Page connected
              </span>
            </div>

            {/* Three across on a phone, six across from sm — six labelled tiles
                on a 380px screen is six unreadable tiles. */}
            <div className="grid grid-cols-3 gap-1 p-3 sm:grid-cols-6">
              {TABS.map((tab, index) => {
                const Icon = tab.icon;

                return (
                  <div
                    key={tab.label}
                    style={{ transitionDelay: collapsed ? `${520 + index * 70}ms` : '0ms' }}
                    className={`flex flex-col items-center gap-2 rounded-lg px-1 py-3 transition-all duration-500 ease-out ${
                      collapsed ? 'translate-y-0 opacity-100' : 'translate-y-2 opacity-0'
                    }`}
                  >
                    <span
                      className={`sp-tile ${tab.hue} grid size-9 place-items-center rounded-lg`}
                      aria-hidden="true"
                    >
                      <Icon className="size-4" strokeWidth={1.7} />
                    </span>
                    <span className="text-[10px] font-medium text-ink/70">{tab.label}</span>
                  </div>
                );
              })}
            </div>
          </div>
        </div>
      </div>

      {/* The picture is the argument, so the argument is written out once for
          anyone who cannot see it, rather than left implicit in thirteen labels. */}
      <p className="sr-only">
        Before: Facebook, comments, Messenger, a calculator, notes, a spreadsheet and a stock list,
        each pulling at the seller separately. After: one SalesPilot window with Content, Comments,
        Inbox, Pricing, Analytics and Restock in it.
      </p>
    </div>
  );
}
