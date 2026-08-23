'use client';

import Link from 'next/link';
import { Fraunces, IBM_Plex_Sans, Noto_Sans_Bengali } from 'next/font/google';
import { useRouter } from 'next/navigation';
import { useEffect, useState } from 'react';
import {
  ArrowRight,
  BellRing,
  ChartColumn,
  Check,
  ChevronDown,
  Handshake,
  ImagePlus,
  Inbox,
  Lock,
  MessageCircle,
  ShieldCheck,
} from 'lucide-react';
import { Logo } from '@/components/Logo';
import { ApprovalQueue } from '@/components/landing/ApprovalQueue';
import { CountUp, Meter } from '@/components/landing/CountUp';
import { DayLoop } from '@/components/landing/DayLoop';
import { NegotiationThread } from '@/components/landing/NegotiationThread';
import { Reveal } from '@/components/landing/Reveal';
import { readStoredAuth } from '@/lib/auth/token';

// Display face is a warm serif rather than the category-standard grotesque: this page
// argues for relief and human control, so the headline voice should read as a person,
// not as a system. Body face is built for dense interface text; Bengali is loaded for
// the ৳ glyph the Latin faces do not carry.
const display = Fraunces({ subsets: ['latin'], variable: '--font-fraunces', display: 'swap' });
const body = IBM_Plex_Sans({
  subsets: ['latin'],
  weight: ['400', '500', '600', '700'],
  variable: '--font-plex',
  display: 'swap',
});
const bengali = Noto_Sans_Bengali({
  subsets: ['bengali'],
  variable: '--font-bengali',
  display: 'swap',
});

// The day is a loop, not a line — you post, the comments come, it moves to DM, they
// haggle, it sells out, and you post again. Deliberately unnumbered: the sequence is
// real, but 01/02/03 would make six parallel tools look like six ordered steps.
//
// Each moment carries the icon of the module that handles it, and they are the same
// icons the grid below uses. That correspondence is the argument — these are not five
// features arranged in a row, they are one day passing through the product.
const day = [
  {
    icon: ImagePlus,
    tone: 'dordam-tile-clay',
    lead: 'You post a product.',
    text: 'Photo cleaned up, caption written in your voice. It waits in approvals until you publish it.',
  },
  {
    icon: MessageCircle,
    tone: 'dordam-tile-teal',
    lead: 'The comments start.',
    text: '“price?” “delivery ache?” — the routine ones can answer themselves, on the posts where you switched that on. Anything unusual is left alone and flagged.',
  },
  {
    icon: Inbox,
    tone: 'dordam-tile-indigo',
    lead: 'It moves to DM.',
    text: 'Every thread in one place, each with a reply already drafted the way you write.',
  },
  {
    icon: Handshake,
    tone: '',
    lead: 'They ask for last price.',
    text: 'The counter is worked out against the floor you set. Under the line it stops and asks you.',
  },
  {
    icon: BellRing,
    tone: 'dordam-tile-taka2',
    lead: 'It sells out.',
    text: 'The people who asked about that exact product hear when it is back. Only them, only once.',
  },
];

// The six modules, named the way the owner would name them rather than the way the
// codebase does. Order matches the loop above so the grid re-states the day instead of
// introducing a second, competing structure.
const modules = [
  {
    icon: ImagePlus,
    tone: 'dordam-tile-clay',
    title: 'Photo to post',
    text: 'One phone photo in, a finished post out — background removed, caption written against the voice you calibrated. It lands in approvals, never straight on the Page.',
  },
  {
    icon: MessageCircle,
    tone: 'dordam-tile-teal',
    title: 'Comment handling',
    text: 'Every comment classified. Routine ones can auto-reply when you switch it on for that post — complaints never do.',
  },
  {
    icon: Inbox,
    tone: 'dordam-tile-indigo',
    title: 'One inbox',
    text: 'Every Messenger thread in one list, each with a draft against it. Suggest-only by design — there is no setting that lets a DM send itself.',
  },
  {
    icon: Handshake,
    tone: '',
    title: 'Price negotiation',
    text: 'Offers read and priced against your floor in code. Clear it and the reply is ready to send; fall below it and nothing is drafted at all.',
  },
  {
    icon: ChartColumn,
    tone: 'dordam-tile-plum',
    title: 'Growth analytics',
    text: 'Inquiry-to-sale ratio, stale stock, negotiation patterns, volume trends. Rule-based arithmetic — no forecast, no AI guess.',
  },
  {
    icon: BellRing,
    tone: 'dordam-tile-taka2',
    title: 'Restock notify',
    text: 'A waitlist behind every product. Mark it back in stock and everyone who asked is queued — once each, and only the people who asked.',
  },
];

// Each one is a claim the codebase can actually be held to, which is why they are
// phrased as mechanics rather than as reassurance.
const guarantees = [
  {
    icon: ShieldCheck,
    title: 'The floor is code.',
    text: 'Your price floor and max discount are enforced in plain C# before the model is ever asked to phrase anything. A prompt cannot talk its way under a number it never sees as negotiable.',
  },
  {
    icon: Check,
    title: 'The tap is yours.',
    text: 'Captions, DM replies, restock blasts and below-floor offers all land in one approval queue. Nothing in that queue moves on its own, however long you leave it there.',
  },
  {
    icon: Lock,
    title: 'The token stays put.',
    text: 'Your Page access token is encrypted at rest and never sent to the browser. Every query is scoped to your business by a database filter that fails closed.',
  },
];

// Reads directly off the demo above it. Every line is the rule the backend actually
// applies, which is what makes the thread a demonstration rather than an illustration:
// the floor is C#, the model only writes the sentence, and a breach escalates no matter
// how far into the haggle it happens.
const negotiationRules = [
  {
    term: 'Your floor',
    tone: 'text-taka-ink',
    text: 'Set per product, alongside a maximum discount. The tighter of the two wins.',
  },
  {
    term: 'At or above it',
    tone: 'text-approve',
    text: 'The price is decided in code. The model is only asked to phrase the reply.',
  },
  {
    term: 'Below it',
    tone: 'text-over',
    text: 'Nothing is drafted. The offer comes to you, however many rounds in.',
  },
];

// What is sitting in the approval queue on the first screen. Three different modules,
// deliberately — the paragraph beside it lists five things the co-pilot drafts, and this
// is the evidence for that rather than decoration.
const waiting = [
  {
    icon: ImagePlus,
    hue: 'dordam-tile-clay',
    title: 'Caption for “Blue Panjabi, L”',
    detail: 'Background removed, caption written in your voice.',
  },
  {
    icon: Inbox,
    hue: 'dordam-tile-indigo',
    title: 'Reply drafted for Rima Akter',
    detail: 'Asked about delivery. Draft ready to send.',
  },
  {
    icon: BellRing,
    hue: 'dordam-tile-taka2',
    title: '9 people waiting on a restock',
    detail: 'Back in stock. Notify staged, not sent.',
  },
];

const channels = [
  { name: 'Facebook Page', status: 'Live' },
  { name: 'Messenger', status: 'Live' },
  { name: 'Instagram DM', status: 'Soon' },
  { name: 'WhatsApp', status: 'Soon' },
];

const faqs = [
  {
    q: 'Will it message my customers without me?',
    a: 'No DM ever sends itself — the co-pilot drafts and you send. The one exception is comments, and only if you switch auto-reply on for a specific post: then routine intents like price and delivery can be answered directly. Complaints, ambiguous comments and anything the classifier is unsure about are always left for you.',
  },
  {
    q: 'Can a good haggler talk it into a lower price?',
    a: 'No, because the model is never the thing deciding. It reads the offer and phrases the reply; the number itself comes from a bound held in C#. A persuasive buyer, a long back-and-forth, ten rounds of pressure — none of it reaches a limit that does not live in the prompt. The rules that follow from that are set out under the demo above.',
  },
  {
    q: 'Does it write the way I write?',
    a: 'It is calibrated to. A short set of style questions captures how formal you are, how you greet people and how you close — and that voice is what captions, DM drafts and comment replies are generated against.',
  },
  {
    q: 'What is not built yet?',
    a: 'Instagram and WhatsApp threads, and orders. No orders module means analytics counts an agreed negotiation rather than a delivered sale, which the screen says out loud instead of quietly rounding up. Everything else described on this page is running.',
  },
];

export default function LandingPage() {
  const router = useRouter();
  const [stuck, setStuck] = useState(false);

  // Already signed in? Skip the pitch and go straight to the right place.
  useEffect(() => {
    const stored = readStoredAuth();

    if (stored) {
      router.replace(stored.business.role === 'Admin' ? '/admin' : '/overview');
    }
  }, [router]);

  // Nav only earns its background once the hero has scrolled under it.
  useEffect(() => {
    const onScroll = () => setStuck(window.scrollY > 12);

    onScroll();
    window.addEventListener('scroll', onScroll, { passive: true });

    return () => window.removeEventListener('scroll', onScroll);
  }, []);

  return (
    <div
      className={`${display.variable} ${body.variable} ${bengali.variable} dordam-landing min-h-screen`}
    >
      <nav
        data-stuck={stuck}
        className="dordam-nav sticky top-0 z-50"
        aria-label="Primary"
      >
        <div className="mx-auto flex max-w-6xl items-center justify-between px-5 py-4 sm:px-8">
          <span className="inline-flex items-center gap-2.5">
            <Logo className="size-5 shrink-0 text-ink" />
            <span className="dordam-display text-[20px] font-semibold whitespace-nowrap text-ink">
              Sales Pilot
            </span>
          </span>

          <div className="hidden items-center gap-8 md:flex">
            <a
              href="#day"
              className="font-body text-[13px] font-medium text-ink/70 transition hover:text-ink"
            >
              How a day goes
            </a>
            <a
              href="#modules"
              className="font-body text-[13px] font-medium text-ink/70 transition hover:text-ink"
            >
              What it does
            </a>
            <a
              href="#control"
              className="font-body text-[13px] font-medium text-ink/70 transition hover:text-ink"
            >
              Control
            </a>
          </div>

          <div className="flex items-center gap-2 sm:gap-4">
            <Link
              href="/login"
              className="rounded-lg px-2.5 py-2 font-body text-[13px] font-medium text-ink/70 transition hover:text-ink"
            >
              Log in
            </Link>
            <Link
              href="/register"
              className="rounded-lg bg-gradient-to-b from-ink/95 to-ink px-4 py-2 font-body text-[13px] font-semibold text-canvas shadow-[inset_0_1px_0_rgba(255,255,255,0.18),0_1px_2px_rgba(0,0,0,0.2),0_8px_18px_-8px_rgba(0,0,0,0.7)] transition hover:brightness-125 motion-safe:hover:-translate-y-px"
            >
              Start free
            </Link>
          </div>
        </div>
      </nav>

      <header className="mx-auto max-w-6xl px-5 pt-14 pb-6 sm:px-8 sm:pt-24 xl:max-w-[84rem] 2xl:max-w-[92rem]">
        {/* Two columns from lg up. The right half of the first screen used to be empty
            on any wide display, which is the worst place on the page to waste. */}
        <div className="grid items-start gap-12 lg:grid-cols-[minmax(0,1fr)_minmax(0,25rem)] lg:gap-14 xl:grid-cols-[minmax(0,1fr)_minmax(0,27rem)] xl:gap-16">
          <div>
        <Reveal>
          <span className="inline-flex items-center gap-2 rounded-full border border-rule bg-paper/80 py-1.5 pr-3.5 pl-2 font-body text-[11.5px] font-semibold tracking-wide text-ink/65 shadow-[0_1px_2px_rgba(0,0,0,0.04)] backdrop-blur">
            <span className="dordam-pulse size-1.5 rounded-full bg-approve" aria-hidden="true" />
            An operations co-pilot for online sellers in Bangladesh
          </span>
        </Reveal>

        <Reveal delay={70}>
          <h1 className="dordam-display mt-6 max-w-3xl text-[40px] leading-[1.04] font-semibold text-ink sm:text-[56px] lg:text-[46px] xl:text-[60px]">
            You are still answering <span className="dordam-mark">at midnight</span>.
          </h1>
        </Reveal>

        <Reveal delay={140}>
          <p className="mt-6 max-w-xl font-body text-[16px] leading-relaxed text-ink/70 sm:text-[18px]">
            Sales Pilot drafts the captions, the comment replies, the DM answers, the price counters
            and the restock notes — all in your voice, all held until you tap send. The floor under
            every price is enforced in code, not by a model.
          </p>
        </Reveal>

        <Reveal delay={200}>
          <div className="mt-8 flex flex-wrap items-center gap-3">
            <Link
              href="/register"
              className="dordam-cta group inline-flex items-center gap-2 rounded-xl px-6 py-3.5 font-body text-[14.5px] font-semibold text-canvas motion-safe:hover:-translate-y-0.5"
            >
              Start free
              <ArrowRight
                aria-hidden="true"
                className="size-4 transition-transform motion-safe:group-hover:translate-x-0.5"
              />
            </Link>
            <Link
              href="/login"
              className="dordam-cta-ghost inline-flex items-center rounded-xl px-6 py-3.5 font-body text-[14.5px] font-semibold text-ink backdrop-blur motion-safe:hover:-translate-y-0.5"
            >
              I have an account
            </Link>
          </div>

          <p className="mt-5 flex flex-wrap items-center gap-x-5 gap-y-2 font-body text-[12.5px] text-ink/65">
            <span className="inline-flex items-center gap-1.5">
              <Check aria-hidden="true" className="size-3.5 text-approve" />
              No card
            </span>
            <span className="inline-flex items-center gap-1.5">
              <Check aria-hidden="true" className="size-3.5 text-approve" />
              Connect your Page in a couple of clicks
            </span>
          </p>
        </Reveal>

        {/* The six modules named on the first screen. The grid further down explains
            them; this is only here so nobody reads the headline, sees a negotiation
            demo underneath it, and concludes the product is a haggling tool. */}
        <Reveal delay={260}>
          <ul className="dordam-rule-top mt-10 flex flex-wrap items-center gap-x-7 gap-y-3.5 pt-6">
            {modules.map((module) => {
              const Icon = module.icon;

              return (
                <li key={module.title} className="inline-flex items-center gap-2">
                  <span
                    aria-hidden="true"
                    className={`dordam-tile dordam-corner-xs ${module.tone} grid size-6 place-items-center`}
                  >
                    <Icon className="size-3.5" strokeWidth={1.8} />
                  </span>
                  <span className="font-body text-[13px] font-medium text-ink/70">
                    {module.title}
                  </span>
                </li>
              );
            })}
          </ul>
        </Reveal>
          </div>

          <Reveal delay={220} className="lg:pt-2">
            <ApprovalQueue items={waiting} />
          </Reveal>
        </div>
      </header>

      {/* The demo is negotiation-only, so it now says so. Left unlabelled directly under
          a broad headline it read as "this is what the product does" rather than as the
          one moment of the day that is worth watching in full. */}
      <section
        className="mx-auto max-w-6xl xl:max-w-[84rem] 2xl:max-w-[92rem] px-5 pt-10 pb-6 sm:px-8"
        aria-label="How a negotiation works"
      >
        <Reveal>
          <p className="dordam-eyebrow dordam-eyebrow-taka font-body">A moment from that day</p>
          <h2 className="dordam-display mt-3 mb-7 max-w-lg text-[24px] leading-tight font-semibold text-ink sm:text-[30px]">
            They will always ask for last price.
          </h2>
        </Reveal>

        <Reveal delay={120}>
          <NegotiationThread />
        </Reveal>

        <Reveal delay={60}>
          <dl className="dordam-grid-lines dordam-panel mt-6 grid gap-px overflow-hidden rounded-xl sm:grid-cols-3">
            {negotiationRules.map((rule) => (
              <div key={rule.term} className="bg-gradient-to-b from-paper/95 to-paper/80 px-5 py-4 backdrop-blur">
                <dt
                  className={`font-body text-[10.5px] font-bold tracking-[0.14em] uppercase ${rule.tone}`}
                >
                  {rule.term}
                </dt>
                <dd className="mt-2 font-body text-[13px] leading-relaxed text-ink/65">
                  {rule.text}
                </dd>
              </div>
            ))}
          </dl>
        </Reveal>
      </section>

      {/* Channel state, stated plainly. Two of these are not built, and saying so here
          costs less than a visitor finding out after they connect. */}
      <section className="mx-auto max-w-6xl xl:max-w-[84rem] 2xl:max-w-[92rem] px-5 py-10 sm:px-8" aria-label="Channels">
        <Reveal>
          <div className="dordam-rule-y flex flex-wrap items-center gap-x-8 gap-y-4 py-5">
            <span className="font-body text-[10.5px] font-bold tracking-[0.16em] text-ink/65 uppercase">
              Works with
            </span>
            {channels.map((channel) => (
              <span key={channel.name} className="inline-flex items-center gap-2">
                <span className="font-body text-[13.5px] font-semibold text-ink/75">
                  {channel.name}
                </span>
                <span
                  className={
                    channel.status === 'Live'
                      ? 'rounded-full bg-gradient-to-b from-approve/15 to-approve/5 px-2.5 py-0.5 font-body text-[10px] font-bold tracking-wide text-approve uppercase ring-1 ring-approve/20 ring-inset'
                      : 'rounded-full bg-gradient-to-b from-taka-soft to-taka-soft/50 px-2.5 py-0.5 font-body text-[10px] font-bold tracking-wide text-taka-ink/90 uppercase ring-1 ring-taka/20 ring-inset'
                  }
                >
                  {channel.status}
                </span>
              </span>
            ))}
          </div>
        </Reveal>
      </section>

      <section id="day" className="mx-auto max-w-6xl xl:max-w-[84rem] 2xl:max-w-[92rem] scroll-mt-24 px-5 py-16 sm:px-8 sm:py-24">
        {/* Two columns on wide screens: the heading stays put while the day scrolls past
            it, which both fills the dead right-hand margin the old single column left and
            keeps the framing on screen for the whole sequence. */}
        <div className="grid gap-12 lg:grid-cols-[minmax(0,290px)_minmax(0,1fr)] lg:gap-20">
          <Reveal className="lg:sticky lg:top-28 lg:self-start">
            <p className="dordam-eyebrow font-body">The loop</p>
            <h2 className="dordam-display mt-3 text-[30px] leading-tight font-semibold text-ink sm:text-[38px]">
              One day, one thread.
            </h2>
            <p className="mt-5 max-w-sm font-body text-[14.5px] leading-relaxed text-ink/65">
              One customer and one product record, moving through five moments of the same
              day — not five separate tools you switch between.
            </p>
          </Reveal>

          <DayLoop steps={day} />
        </div>
      </section>

      {/* What it does and how you stay in charge share a ground, so the two read as
          one movement of the page rather than two more entries in a list. */}
      <div className="dordam-band-cool">
      <section id="modules" className="mx-auto max-w-6xl xl:max-w-[84rem] 2xl:max-w-[92rem] scroll-mt-24 px-5 pb-16 sm:px-8 sm:pb-24">
        <Reveal>
          <p className="dordam-eyebrow font-body">The modules</p>
          <h2 className="dordam-display mt-3 max-w-xl text-[30px] leading-tight font-semibold text-ink sm:text-[38px]">
            Six jobs, one screen.
          </h2>
          <p className="mt-4 max-w-xl font-body text-[15px] leading-relaxed text-ink/65">
            Not six tools bolted together — the same product record, the same customer and the same
            approval queue, seen from six angles.
          </p>
        </Reveal>

        <div className="mt-11 grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {modules.map((module, index) => {
            const Icon = module.icon;

            return (
              <Reveal
                key={module.title}
                delay={(index % 3) * 70}
                className={`dordam-card dordam-card-hover dordam-corner ${module.tone} p-6`}
              >
                <span className="dordam-tile dordam-corner-sm grid size-11 place-items-center">
                  <Icon aria-hidden="true" className="size-[19px]" strokeWidth={1.7} />
                </span>
                <h3 className="mt-5 font-body text-[15px] font-semibold text-ink">{module.title}</h3>
                <p className="mt-2 font-body text-[13.5px] leading-relaxed text-ink/65">
                  {module.text}
                </p>
              </Reveal>
            );
          })}
        </div>
      </section>

      <section id="control" className="mx-auto max-w-6xl xl:max-w-[84rem] 2xl:max-w-[92rem] scroll-mt-24 px-5 pb-16 sm:px-8 sm:pb-24">
        <Reveal>
          <p className="dordam-eyebrow dordam-eyebrow-taka font-body">Control</p>
          <h2 className="dordam-display mt-3 max-w-xl text-[30px] leading-tight font-semibold text-ink sm:text-[38px]">
            An assistant, not an autopilot.
          </h2>
          <p className="mt-4 max-w-xl font-body text-[15px] leading-relaxed text-ink/65">
            The haggling is the job; everything around it is admin. Sales Pilot takes the admin
            and leaves every decision that costs money with you — enforced three ways.
          </p>
        </Reveal>

        <div className="dordam-grid-lines dordam-panel mt-11 grid gap-px overflow-hidden rounded-2xl sm:grid-cols-3">
          {guarantees.map((guarantee, index) => {
            const Icon = guarantee.icon;

            return (
              <Reveal
                key={guarantee.title}
                delay={index * 80}
                className="bg-gradient-to-b from-paper/95 to-paper/78 p-7 backdrop-blur"
              >
                <span aria-hidden="true" className="dordam-tile dordam-corner-sm grid size-10 place-items-center">
                  <Icon className="size-[18px]" strokeWidth={1.7} />
                </span>
                <h3 className="dordam-display mt-5 text-[19px] font-semibold text-ink">
                  {guarantee.title}
                </h3>
                <p className="mt-2.5 font-body text-[13.5px] leading-relaxed text-ink/65">
                  {guarantee.text}
                </p>
              </Reveal>
            );
          })}
        </div>
      </section>
      </div>

      <div className="dordam-band-warm">
      {/* Analytics is the one module that is not a step in the loop, so it is not drawn
          as one. */}
      <section className="mx-auto max-w-6xl xl:max-w-[84rem] 2xl:max-w-[92rem] px-5 pb-16 sm:px-8 sm:pb-24">
        <Reveal>
          <div className="dordam-card dordam-corner grid items-center gap-10 p-8 sm:p-11 lg:grid-cols-[1.05fr_0.95fr]">
            <div>
              <h2 className="dordam-display text-[26px] font-semibold text-ink sm:text-[30px]">
                Analytics is not a step.
              </h2>
              <p className="mt-4 max-w-md font-body text-[14.5px] leading-relaxed text-ink/65">
                It is the ledger you open when the day is done — what sold, what went quiet, and what
                people kept asking for and could not get.
              </p>
              <p className="mt-4 max-w-md font-body text-[13px] leading-relaxed text-ink/65">
                Plain arithmetic over your own comments, DMs and negotiations. No forecast, no model
                call, and a “sale” means an agreed negotiation — which the screen says out loud
                rather than rounding up.
              </p>
            </div>

            {/* A ledger, not a dashboard: four counts and one bar row, because that is
                genuinely all the module computes. */}
            <div className="rounded-xl border border-olive/25 bg-gradient-to-br from-olive/[0.07] to-paper/85 p-6 shadow-[inset_0_1px_0_rgba(255,255,255,0.9),0_10px_24px_-14px_rgba(95,106,14,0.45)]">
              <p className="font-body text-[10.5px] font-bold tracking-[0.16em] text-ink/65 uppercase">
                This week
              </p>
              <dl className="mt-5 grid grid-cols-2 gap-x-6 gap-y-5">
                {[
                  { label: 'Inquiries', value: 128 },
                  { label: 'Agreed', value: 41 },
                  { label: 'Below floor', value: 17 },
                  { label: 'Stale stock', value: 3 },
                ].map((stat, index) => (
                  <div key={stat.label}>
                    <dt className="font-body text-[11.5px] text-ink/65">{stat.label}</dt>
                    <dd className="dordam-numeric dordam-display mt-1 text-[26px] font-semibold text-ink">
                      {/* Staggered so the four figures settle in sequence rather than
                          snapping together, which reads as four separate readings
                          arriving rather than one block switching on. */}
                      <CountUp to={stat.value} delay={index * 90} />
                    </dd>
                  </div>
                ))}
              </dl>

              <div className="dordam-rule-top mt-6 pt-5">
                <p className="font-body text-[11.5px] text-ink/65">Inquiry to agreement</p>
                <div
                  className="mt-2.5 h-2 overflow-hidden rounded-full bg-ink/[0.08] shadow-[inset_0_1px_2px_rgba(0,0,0,0.12)]"
                  role="img"
                  aria-label="32 percent of inquiries reached an agreed price"
                >
                  <Meter percent={32} />
                </div>
                <p className="dordam-numeric mt-2 font-body text-[11.5px] text-ink/65">
                  32% · sample figures
                </p>
              </div>
            </div>
          </div>
        </Reveal>
      </section>

      <section className="mx-auto max-w-6xl px-5 pb-16 sm:px-8 sm:pb-24 xl:max-w-[84rem] 2xl:max-w-[92rem]">
        {/* Two columns, the same shape as the loop section: the framing stays put on the
            left while the questions scroll past it. As a single narrow column this was
            the flattest block on the page and left most of the width unused. */}
        <div className="grid gap-12 lg:grid-cols-[minmax(0,300px)_minmax(0,1fr)] lg:gap-20">
          <Reveal className="lg:sticky lg:top-28 lg:self-start">
            <p className="dordam-eyebrow font-body">Straight answers</p>
            <h2 className="dordam-display mt-3 text-[30px] leading-tight font-semibold text-ink sm:text-[38px]">
              Before you connect a Page.
            </h2>
            <p className="mt-5 max-w-sm font-body text-[14.5px] leading-relaxed text-ink/65">
              The four things worth knowing up front — including the one place the co-pilot
              can act without you, and what is not built yet.
            </p>
          </Reveal>

          <div className="space-y-3">
            {faqs.map((faq, index) => (
              <Reveal key={faq.q} delay={index * 50}>
                <details className="dordam-card dordam-faq dordam-corner group">
                  <summary className="flex cursor-pointer list-none items-center justify-between gap-6 p-5 font-body text-[15.5px] font-semibold text-ink transition group-open:text-approve hover:text-approve [&::-webkit-details-marker]:hidden">
                    {faq.q}
                    {/* The chevron sits in a well of its own so the row has a visible
                        target rather than a 16px glyph floating at the edge. */}
                    <span
                      aria-hidden="true"
                      className="grid size-8 shrink-0 place-items-center rounded-full border border-rule bg-canvas/50 text-ink/65 transition-all duration-300 group-hover:border-approve/40 group-hover:text-approve group-open:rotate-180 group-open:border-approve/40 group-open:text-approve"
                    >
                      <ChevronDown className="size-4" />
                    </span>
                  </summary>
                  <p className="px-5 pb-5 font-body text-[14px] leading-relaxed text-ink/65">
                    {faq.a}
                  </p>
                </details>
              </Reveal>
            ))}
          </div>
        </div>
      </section>
      </div>

      <section className="mx-auto max-w-6xl xl:max-w-[84rem] 2xl:max-w-[92rem] px-5 pb-20 sm:px-8 sm:pb-28">
        <Reveal>
          <div className="dordam-pitch relative overflow-hidden rounded-3xl px-8 py-14 text-center sm:px-14 sm:py-20">
            {/* One warm and one green wash inside the panel, so the dark block has the
                same light on it as the rest of the page. */}
            <span
              aria-hidden="true"
              className="pointer-events-none absolute inset-0 opacity-70"
              style={{
                background:
                  'radial-gradient(34rem 20rem at 14% -12%, rgba(78,224,164,0.45), transparent 62%), radial-gradient(26rem 18rem at 50% -10%, rgba(224,160,32,0.36), transparent 60%), radial-gradient(24rem 16rem at 88% 4%, rgba(168,26,110,0.34), transparent 62%), radial-gradient(30rem 20rem at 92% 108%, rgba(177,63,40,0.34), transparent 60%), radial-gradient(26rem 18rem at 18% 112%, rgba(117,38,168,0.3), transparent 62%)',
              }}
            />
            <div className="relative">
              <h2 className="dordam-display mx-auto max-w-xl text-[32px] leading-tight font-semibold text-ink sm:text-[44px]">
                Your floor. Your words. Your tap.
              </h2>
              <p className="mx-auto mt-5 max-w-md font-body text-[15px] leading-relaxed text-ink/70">
                Connect your Page and the drafts start appearing. Send the ones you like.
              </p>
              <Link
                href="/register"
                className="group mt-9 inline-flex items-center gap-2 rounded-xl bg-paper px-7 py-3.5 font-body text-[14.5px] font-semibold text-ink shadow-[0_12px_30px_-12px_rgba(0,0,0,0.7)] transition hover:bg-paper motion-safe:duration-200 motion-safe:hover:-translate-y-0.5"
              >
                Start free
                <ArrowRight
                  aria-hidden="true"
                  className="size-4 transition-transform motion-safe:group-hover:translate-x-0.5"
                />
              </Link>
              <p className="mt-5 font-body text-[12px] text-ink/55">
                No card. Cancel by disconnecting the Page.
              </p>
            </div>
          </div>
        </Reveal>
      </section>

      <footer className="dordam-band-foot dordam-rule-top">
        <div className="mx-auto max-w-6xl xl:max-w-[84rem] 2xl:max-w-[92rem] px-5 py-12 sm:px-8">
          <div className="flex flex-col gap-10 sm:flex-row sm:justify-between">
            <div className="max-w-xs">
              <span className="inline-flex items-center gap-2.5">
                <Logo className="size-5 shrink-0 text-ink" />
                <span className="dordam-display text-[19px] font-semibold whitespace-nowrap text-ink">
                  Sales Pilot
                </span>
              </span>
              <p className="mt-3 font-body text-[12.5px] leading-relaxed text-ink/65">
                Comments, DMs, price negotiation and restock in one place — with your approval
                on every send.
              </p>
            </div>

            <div className="flex gap-14">
              <div>
                <p className="font-body text-[10.5px] font-bold tracking-[0.16em] text-ink/65 uppercase">
                  Product
                </p>
                <div className="mt-4 flex flex-col gap-2.5">
                  <a
                    href="#day"
                    className="font-body text-[13px] text-ink/70 transition hover:text-ink"
                  >
                    How a day goes
                  </a>
                  <a
                    href="#modules"
                    className="font-body text-[13px] text-ink/70 transition hover:text-ink"
                  >
                    What it does
                  </a>
                  <a
                    href="#control"
                    className="font-body text-[13px] text-ink/70 transition hover:text-ink"
                  >
                    Control
                  </a>
                </div>
              </div>

              <div>
                <p className="font-body text-[10.5px] font-bold tracking-[0.16em] text-ink/65 uppercase">
                  Account
                </p>
                <div className="mt-4 flex flex-col gap-2.5">
                  <Link
                    href="/login"
                    className="font-body text-[13px] text-ink/70 transition hover:text-ink"
                  >
                    Log in
                  </Link>
                  <Link
                    href="/register"
                    className="font-body text-[13px] text-ink/70 transition hover:text-ink"
                  >
                    Register
                  </Link>
                </div>
              </div>
            </div>
          </div>

          <div className="mt-12 border-t border-rule pt-6">
            <p className="font-body text-[12px] text-ink/65">
              © {new Date().getFullYear()} Sales Pilot
            </p>
          </div>
        </div>
      </footer>
    </div>
  );
}
