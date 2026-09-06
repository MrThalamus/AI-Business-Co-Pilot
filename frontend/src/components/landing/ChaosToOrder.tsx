'use client';

import { ArrowRight, BellRing, Handshake, Ruler, Truck } from 'lucide-react';
import { useInView, useReducedMotion, useSequence } from '@/hooks/useLandingMotion';
import { PILE as CLOCK, accelerate } from './pileClock';

/**
 * The problem, and then the turn.
 *
 * Twelve notifications arrive on the left, one at a time and getting closer
 * together, timestamped from 11:41 PM to 1:09 AM — the pile is the argument, and
 * it is deliberately allowed to get uncomfortable before anything is offered.
 * Then it clears, and the same twelve messages are on the right sorted into four
 * intents with a draft against each.
 *
 * Nothing is destroyed and nothing is answered on its own: the count on the
 * right is the count on the left, and the line under it says how many were sent
 * without the owner, which is zero. An "organise the chaos" animation that
 * quietly made messages disappear would be selling a different product.
 */

const NOTIFICATIONS = [
  { text: 'Price?', at: '11:41 PM', x: 2, y: 0, tilt: -2 },
  { text: 'Last price?', at: '11:52 PM', x: 38, y: 11, tilt: 1.5 },
  { text: 'Delivery charge koto?', at: '12:03 AM', x: 8, y: 22, tilt: 1 },
  { text: 'Available?', at: '12:10 AM', x: 52, y: 31, tilt: -1.5 },
  { text: 'Can you give discount?', at: '12:18 AM', x: 0, y: 41, tilt: -1 },
  { text: 'Dhaka delivery?', at: '12:26 AM', x: 44, y: 50, tilt: 2 },
  { text: 'Black color ache?', at: '12:34 AM', x: 12, y: 59, tilt: -2 },
  { text: 'When will L size return?', at: '12:41 AM', x: 34, y: 68, tilt: 1 },
  { text: 'Last price??', at: '12:47 AM', x: 4, y: 76, tilt: 2 },
  { text: 'Available in L?', at: '12:55 AM', x: 46, y: 83, tilt: -1 },
  { text: 'Delivery?', at: '1:02 AM', x: 16, y: 90, tilt: 1.5 },
  { text: 'Discount hobe?', at: '1:09 AM', x: 40, y: 97, tilt: -2 },
];

const GROUPS = [
  { icon: Handshake, hue: 'hue-amber', label: 'Price & negotiation', count: 5, note: 'checked against your floor' },
  { icon: Truck, hue: 'hue-sky', label: 'Delivery', count: 3, note: 'answered from your rates' },
  { icon: Ruler, hue: 'hue-violet', label: 'Size & colour', count: 2, note: 'read off the product record' },
  { icon: BellRing, hue: 'hue-pink', label: 'Restock waitlist', count: 2, note: 'queued for when it is back' },
];

// One beat per notification, tightening as it goes — the acceleration is what
// makes the pile feel like a night rather than a list. The phase lengths come
// from the shared clock so this board and the character beside it fill up and
// clear on the same beat; only the split of the arrival window differs, because
// twelve cards land here against the character's five.
const ARRIVALS = accelerate(NOTIFICATIONS.length, CLOCK.arrive, 14);

const SCRIPT = [
  { hold: CLOCK.intro },
  ...ARRIVALS.map((hold) => ({ hold })),
  { hold: CLOCK.held }, // the full pile, held
  { hold: 700 }, // sorting
  { hold: CLOCK.resolve - 700 }, // organised
];

const FIRST_NOTE = 1;
const PILE = FIRST_NOTE + NOTIFICATIONS.length;
const SORTING = PILE + 1;
const SORTED = SORTING + 1;

export function ChaosToOrder({ active }: { active?: boolean } = {}) {
  const reduced = useReducedMotion();
  const { ref, inView } = useInView<HTMLDivElement>({ once: false, threshold: 0.3 });
  // Driven from outside when the section hands down a shared trigger, so this
  // board and the character start their cycle on the very same tick.
  const controlled = active !== undefined;
  const { beat } = useSequence(SCRIPT, { active: controlled ? active : inView, reduced });

  const clearing = beat >= SORTING;
  const sorted = beat >= SORTED;
  const arrived = Math.max(0, Math.min(NOTIFICATIONS.length, beat - FIRST_NOTE + 1));

  return (
    <div ref={ref} className="sp-stage overflow-hidden">
      <div className="grid gap-6 p-4 sm:p-6 lg:grid-cols-[minmax(0,1fr)_2.5rem_minmax(0,1fr)] lg:items-center lg:gap-4">
        {/* --- The night ---------------------------------------------------- */}
        <div>
          <div className="flex items-baseline justify-between gap-3">
            <p className="text-[10.5px] font-bold tracking-[0.14em] text-ink/55 uppercase">
              Your phone, last night
            </p>
            <p
              className={`sp-numeric text-[11.5px] font-semibold transition-colors duration-500 ${
                arrived > 7 ? 'text-over' : 'text-ink/60'
              }`}
            >
              {arrived} unanswered
            </p>
          </div>

          {/* Fixed height and absolutely-placed chips: the pile grows without
              ever moving the panel beside it, and twelve overlapping cards cost
              twelve transforms rather than twelve reflows. */}
          <div className="relative mt-3 h-[290px] sm:h-[300px]" aria-hidden="true">
            {NOTIFICATIONS.map((note, index) => {
              const shown = beat >= FIRST_NOTE + index;

              return (
                <div
                  key={note.text + note.at}
                  style={{
                    left: `${note.x}%`,
                    top: `${note.y * 0.86}%`,
                    // Each card drifts on its own clock, so the pile is never
                    // quite still without anything in it actually bouncing.
                    '--float-dur': `${5.5 + (index % 4) * 0.7}s`,
                    '--float-delay': `${index * 240}ms`,
                  } as React.CSSProperties}
                  className={`absolute w-[54%] min-w-[168px] transition-all duration-500 ease-out ${
                    clearing
                      ? 'translate-x-6 scale-90 opacity-0'
                      : shown
                        ? 'translate-y-0 scale-100 opacity-100'
                        : 'translate-y-3 scale-95 opacity-0'
                  }`}
                >
                  <div className={shown && !clearing ? 'sp-float' : ''}>
                    <div
                      style={{ rotate: `${note.tilt}deg` }}
                      className="flex items-center justify-between gap-3 rounded-xl border border-rule bg-paper-lift/95 px-3 py-2 shadow-[0_10px_26px_-14px_rgba(1,5,14,0.95)]"
                    >
                      <span className="truncate text-[12.5px] font-medium text-ink">{note.text}</span>
                      <span className="sp-numeric shrink-0 text-[10px] text-ink/55">{note.at}</span>
                    </div>
                  </div>
                </div>
              );
            })}
          </div>
        </div>

        {/* --- The turn ------------------------------------------------------
            Horizontal on desktop, vertical on a phone, because the two panels
            stack there and an arrow still pointing right would point at nothing. */}
        <div className="flex items-center justify-center" aria-hidden="true">
          <span
            className={`grid size-10 place-items-center rounded-full transition-all duration-700 ${
              clearing ? 'sp-tile hue-blue' : 'bg-paper/60 text-ink/35 shadow-[inset_0_0_0_1px_var(--color-rule)]'
            }`}
          >
            <ArrowRight className="size-4 rotate-90 lg:rotate-0" strokeWidth={2} />
          </span>
        </div>

        {/* --- The workspace ------------------------------------------------ */}
        <div
          className={`rounded-xl border p-4 transition-all duration-700 sm:p-5 ${
            sorted
              ? 'border-primary/30 bg-primary-soft/40 shadow-[0_0_0_1px_rgba(74,155,255,0.08),0_24px_60px_-32px_rgba(74,155,255,0.5)]'
              : 'border-rule bg-canvas/40'
          }`}
        >
          <div className="flex items-center justify-between gap-3">
            <p className="text-[10.5px] font-bold tracking-[0.14em] text-ink/55 uppercase">
              SalesPilot workspace
            </p>
            <span
              className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-[10px] font-semibold tracking-wide transition-opacity duration-500 ${
                sorted ? 'opacity-100' : 'opacity-0'
              } bg-approve/12 text-approve ring-1 ring-approve/25 ring-inset`}
            >
              <span className="sp-pulse size-1.5 rounded-full bg-approve" aria-hidden="true" />
              sorted
            </span>
          </div>

          <ul className="mt-4 flex list-none flex-col gap-2">
            {GROUPS.map((group, index) => {
              const Icon = group.icon;

              return (
                <li
                  key={group.label}
                  style={{ transitionDelay: sorted ? `${index * 90}ms` : '0ms' }}
                  className={`flex items-center gap-3 rounded-lg border border-rule bg-white/[0.03] px-3 py-2.5 transition-all duration-500 ease-out ${
                    sorted ? 'translate-y-0 opacity-100' : 'translate-y-2 opacity-0'
                  }`}
                >
                  <span
                    aria-hidden="true"
                    className={`sp-tile ${group.hue} grid size-8 shrink-0 place-items-center rounded-lg`}
                  >
                    <Icon className="size-4" strokeWidth={1.7} />
                  </span>
                  <span className="min-w-0 flex-1">
                    <span className="block truncate text-[12.5px] font-semibold text-ink">
                      {group.label}
                    </span>
                    <span className="block truncate text-[11px] text-ink/65">{group.note}</span>
                  </span>
                  <span className="sp-numeric shrink-0 rounded-md bg-white/[0.06] px-2 py-0.5 text-[12px] font-semibold text-ink/75">
                    {group.count}
                  </span>
                </li>
              );
            })}
          </ul>

          <p
            className={`sp-rule-top mt-4 pt-3 text-[11.5px] leading-relaxed text-ink/65 transition-opacity duration-700 ${
              sorted ? 'opacity-100' : 'opacity-0'
            }`}
          >
            <span className="sp-numeric font-semibold text-ink">12 drafted</span> · 0 sent without
            you. Every one is waiting in your approval queue.
          </p>
        </div>
      </div>

      <p aria-live="polite" className="sr-only">
        {sorted
          ? 'Twelve overnight messages have been sorted into four intents: five about price, three about delivery, two about size or colour, and two waiting on a restock. All twelve are drafted and none were sent without you.'
          : ''}
      </p>
    </div>
  );
}
