'use client';

import { BadgeCheck, BellRing, CircleAlert, Inbox } from 'lucide-react';
import { taka } from '@/components/landing/money';

/**
 * The five demonstrations that sit inside the "How it works" story.
 *
 * None of them owns a timer. Each is handed `lit` by the story rail, which is
 * driven by the reader's own scroll, and everything inside plays out on
 * transition delays from that one boolean. Five looping demos on one page would
 * be five independent clocks competing for attention and battery; this way the
 * only thing that ever animates is the step the reader is actually at, and it
 * stops the moment they do.
 */

/** One element of a demo, arriving `delay` ms after the step lights. */
function Stage({
  lit,
  delay = 0,
  className = '',
  children,
}: {
  lit: boolean;
  delay?: number;
  className?: string;
  children: React.ReactNode;
}) {
  return (
    <div
      style={{ transitionDelay: lit ? `${delay}ms` : '0ms' }}
      className={`transition-all duration-500 ease-out ${
        lit ? 'translate-y-0 opacity-100' : 'translate-y-2 opacity-0'
      } ${className}`}
    >
      {children}
    </div>
  );
}

function Frame({ children, label }: { children: React.ReactNode; label: string }) {
  return (
    <div className="sp-card mt-4 overflow-hidden p-4">
      <p className="mb-3 text-[10px] font-bold tracking-[0.14em] text-ink/55 uppercase">{label}</p>
      {children}
    </div>
  );
}

/** 01 — a phone photo becomes a finished post, still unpublished. */
export function ContentDemo({ lit }: { lit: boolean }) {
  return (
    <Frame label="Product post">
      <div className="flex items-start gap-3">
        <div className="relative size-20 shrink-0 overflow-hidden rounded-lg">
          {/* The messy original: a busy room behind the product. */}
          <span
            aria-hidden="true"
            className="absolute inset-0 bg-[repeating-linear-gradient(135deg,#1b1233_0_8px,#120d24_8px_16px)]"
          />
          {/* The cut-out, wiped over the top once the step lights. */}
          <span
            aria-hidden="true"
            style={{ transitionDelay: lit ? '260ms' : '0ms' }}
            className={`absolute inset-0 bg-[conic-gradient(at_50%_50%,#0f2445,#173257,#0f2445)] transition-opacity duration-700 ${
              lit ? 'opacity-100' : 'opacity-0'
            }`}
          />
          <span
            aria-hidden="true"
            className="absolute inset-0 grid place-items-center text-[26px]"
          >
            👕
          </span>
          <Stage lit={lit} delay={620} className="absolute right-1 bottom-1">
            <span className="rounded bg-approve/15 px-1.5 py-0.5 text-[8.5px] font-bold tracking-wide text-approve ring-1 ring-approve/30 ring-inset">
              CUT OUT
            </span>
          </Stage>
        </div>

        {/* The skeleton and the caption share one box and cross-fade in place, so
            "generating" has a shape instead of a spinner and the row never
            changes height between the two states. */}
        <div className="relative min-h-[54px] min-w-0 flex-1">
          <div
            aria-hidden="true"
            style={{ transitionDelay: lit ? '400ms' : '0ms' }}
            className={`absolute inset-x-0 top-0 space-y-1.5 transition-opacity duration-500 ${
              lit ? 'opacity-0' : 'opacity-100'
            }`}
          >
            <span className="sp-shimmer block h-2.5 w-full rounded-full" />
            <span className="sp-shimmer block h-2.5 w-4/5 rounded-full" />
            <span className="sp-shimmer block h-2.5 w-2/3 rounded-full" />
          </div>

          <Stage lit={lit} delay={700}>
            <p className="text-[12.5px] leading-relaxed text-ink">
              Blue Panjabi, size L. Soft cotton, everyday fit.{' '}
              <span className="sp-numeric font-semibold">{taka(1800)}</span> — Dhaka delivery free.
            </p>
          </Stage>
        </div>
      </div>
    </Frame>
  );
}

const COMMENTS = [
  { text: 'price koto?', tag: 'Price', hue: 'text-taka-ink', ring: 'ring-taka/30 bg-taka/12' },
  { text: 'Dhaka delivery hobe?', tag: 'Delivery', hue: 'text-sky', ring: 'ring-sky/30 bg-sky/12' },
  { text: 'L size ache?', tag: 'Stock', hue: 'text-violet', ring: 'ring-violet/30 bg-violet/12' },
  {
    text: 'last order ta kharap chilo',
    tag: 'Complaint · left for you',
    hue: 'text-over',
    ring: 'ring-over/30 bg-over/12',
  },
];

/** 02 — comments land under the post and are sorted, complaints excepted. */
export function CommentsDemo({ lit }: { lit: boolean }) {
  return (
    <Frame label="Comments on the post">
      <ul className="flex list-none flex-col gap-2">
        {COMMENTS.map((comment, index) => (
          <li key={comment.text}>
            <Stage
              lit={lit}
              delay={index * 140}
              className="flex items-center justify-between gap-3 rounded-lg border border-rule bg-white/[0.03] px-3 py-2"
            >
              <span className="truncate text-[12.5px] text-ink">{comment.text}</span>
              <span
                style={{ transitionDelay: lit ? `${420 + index * 140}ms` : '0ms' }}
                className={`shrink-0 rounded-full px-2 py-0.5 text-[10px] font-semibold whitespace-nowrap ring-1 ring-inset transition-all duration-500 ${comment.hue} ${comment.ring} ${
                  lit ? 'scale-100 opacity-100' : 'scale-90 opacity-0'
                }`}
              >
                {comment.tag}
              </span>
            </Stage>
          </li>
        ))}
      </ul>
    </Frame>
  );
}

/** 03 — the thread moves to the inbox with a draft already against it. */
export function InboxDemo({ lit }: { lit: boolean }) {
  return (
    <Frame label="Inbox">
      <Stage lit={lit} className="flex items-center gap-3 rounded-lg border border-primary/30 bg-primary-soft/50 px-3 py-2.5">
        <span
          aria-hidden="true"
          className="grid size-8 shrink-0 place-items-center rounded-full bg-white/[0.07] text-[10px] font-semibold text-ink/70 ring-1 ring-white/10"
        >
          RA
        </span>
        <span className="min-w-0 flex-1">
          <span className="block text-[12.5px] font-semibold text-ink">Rima Akter</span>
          <span className="block truncate text-[11.5px] text-ink/65">
            apu, last price? ar delivery charge koto?
          </span>
        </span>
        <Inbox className="size-4 shrink-0 text-primary" aria-hidden="true" />
      </Stage>

      <Stage lit={lit} delay={300} className="mt-2.5 ml-auto w-fit max-w-[92%]">
        <div className="rounded-2xl rounded-tr-md border border-dashed border-primary/45 bg-primary-soft/60 px-3.5 py-2.5">
          <p className="text-[12.5px] leading-relaxed text-ink">
            <span className="sp-numeric font-semibold">{taka(1800)}</span> apu. Dhaka delivery free,
            baire {taka(120)}.
          </p>
        </div>
      </Stage>

      <Stage lit={lit} delay={620} className="mt-2 flex items-center justify-end">
        <span className="inline-flex items-center gap-1.5 rounded-md bg-approve/15 px-2.5 py-1 text-[11px] font-semibold text-approve ring-1 ring-approve/30 ring-inset">
          <BadgeCheck className="size-3.5" aria-hidden="true" />
          Draft ready
        </span>
      </Stage>
    </Frame>
  );
}

const PRICE = 1800;
const FLOOR = 1650;
const OFFER = 1400;

/** 04 — the haggle, drawn as a line the offer visibly falls under. */
export function NegotiationDemo({ lit }: { lit: boolean }) {
  // The scale runs from a little under the offer to a little over the price, so
  // both markers sit inside the track rather than against its ends.
  const low = 1300;
  const high = 1900;
  const at = (value: number) => `${((value - low) / (high - low)) * 100}%`;

  return (
    <Frame label="Negotiation">
      <div className="relative pt-7 pb-8">
        <div className="h-1.5 rounded-full bg-white/[0.07]" aria-hidden="true" />

        {/* The band between the floor and the list price: everything in here is
            yours to sell in, and it is the only green on the diagram. */}
        <span
          aria-hidden="true"
          style={{ left: at(FLOOR), right: `${100 - Number.parseFloat(at(PRICE))}%` }}
          className={`absolute top-7 h-1.5 rounded-full bg-gradient-to-r from-approve/50 to-approve transition-opacity duration-700 ${
            lit ? 'opacity-100' : 'opacity-0'
          }`}
        />

        {/* The floor itself. */}
        <span
          style={{ left: at(FLOOR), transitionDelay: lit ? '200ms' : '0ms' }}
          className={`absolute top-4 h-8 w-px -translate-x-1/2 bg-taka transition-opacity duration-500 ${
            lit ? 'opacity-100' : 'opacity-0'
          }`}
          aria-hidden="true"
        />
        <span
          style={{ left: at(FLOOR), transitionDelay: lit ? '200ms' : '0ms' }}
          className={`sp-numeric absolute top-0 -translate-x-1/2 text-[10.5px] font-bold whitespace-nowrap text-taka-ink transition-opacity duration-500 ${
            lit ? 'opacity-100' : 'opacity-0'
          }`}
        >
          floor {taka(FLOOR)}
        </span>

        {/* The offer, sliding in from the low end and stopping short. */}
        <span
          style={{ left: lit ? at(OFFER) : '0%', transitionDelay: lit ? '520ms' : '0ms' }}
          className="absolute top-[26px] size-3 -translate-x-1/2 rounded-full bg-over shadow-[0_0_0_4px_rgba(255,77,109,0.2)] transition-all duration-700 ease-out"
          aria-hidden="true"
        />
        <span
          style={{ left: lit ? at(OFFER) : '0%', transitionDelay: lit ? '520ms' : '0ms' }}
          className="sp-numeric absolute bottom-0 -translate-x-1/2 text-[10.5px] font-semibold whitespace-nowrap text-over transition-all duration-700 ease-out"
        >
          offer {taka(OFFER)}
        </span>

        <span
          style={{ left: at(PRICE) }}
          className="sp-numeric absolute bottom-0 -translate-x-1/2 text-[10.5px] text-ink/55"
        >
          {taka(PRICE)}
        </span>
      </div>

      <Stage lit={lit} delay={1000}>
        <div className="flex items-center gap-2 rounded-lg border border-over/25 bg-over-soft/60 px-3 py-2.5">
          <CircleAlert className="size-3.5 shrink-0 text-over" aria-hidden="true" />
          <p className="text-[11.5px] font-semibold text-over">Under your line. Nothing drafted.</p>
        </div>
      </Stage>
    </Frame>
  );
}

/** 05 — sold out, and the people who asked are queued rather than blasted. */
export function RestockDemo({ lit }: { lit: boolean }) {
  const waiting = ['RA', 'SH', 'NI', 'TH', 'MK', 'FA', 'JU', 'RK', 'AB'];

  return (
    <Frame label="Restock waitlist">
      <div className="flex items-center justify-between gap-3">
        <div className="flex -space-x-2">
          {waiting.map((initials, index) => (
            <span
              key={initials}
              style={{ transitionDelay: lit ? `${index * 55}ms` : '0ms' }}
              className={`grid size-7 place-items-center rounded-full bg-paper-lift text-[9px] font-semibold text-ink/70 ring-2 ring-canvas transition-all duration-500 ease-out ${
                lit ? 'scale-100 opacity-100' : 'scale-75 opacity-0'
              }`}
              aria-hidden="true"
            >
              {initials}
            </span>
          ))}
        </div>
        <Stage lit={lit} delay={620}>
          <span className="inline-flex items-center gap-1.5 rounded-full bg-approve/15 px-2.5 py-1 text-[10.5px] font-semibold text-approve ring-1 ring-approve/30 ring-inset">
            <span className="sp-pulse size-1.5 rounded-full bg-approve" aria-hidden="true" />
            Back in stock
          </span>
        </Stage>
      </div>

      <Stage
        lit={lit}
        delay={820}
        className="mt-4 flex items-center gap-3 rounded-lg border border-pink/25 bg-white/[0.03] px-3 py-2.5"
      >
        <span className="hue-pink sp-tile grid size-8 shrink-0 place-items-center rounded-lg">
          <BellRing className="size-4" strokeWidth={1.7} aria-hidden="true" />
        </span>
        <p className="sp-numeric text-[11.5px] font-semibold text-ink">9 notifications staged</p>
      </Stage>
    </Frame>
  );
}
