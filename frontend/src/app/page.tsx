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
const day = [
  {
    lead: 'You post a product.',
    text: 'Photo cleaned up, caption written in your voice. It waits in approvals until you publish it.',
  },
  {
    lead: 'The comments start.',
    text: '“price?” “delivery ache?” — the routine ones get answered. Anything unusual is left alone and flagged for you.',
  },
  {
    lead: 'It moves to DM.',
    text: 'Every thread in one place, each with a reply already drafted the way you write.',
  },
  {
    lead: 'They ask for last price.',
    text: 'The counter is worked out against the floor you set. Under the line it stops and asks you.',
  },
  {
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
    title: 'Photo to post',
    text: 'Drop a phone photo. Background cleaned, caption drafted in your voice, held for approval before anything publishes.',
  },
  {
    icon: MessageCircle,
    title: 'Comment handling',
    text: 'Every comment classified. Routine ones can auto-reply when you switch it on for that post — complaints never do.',
  },
  {
    icon: Inbox,
    title: 'One inbox',
    text: 'Messenger threads in a single list, each with a draft ready. Suggest-only: the reply waits for you to send it.',
  },
  {
    icon: Handshake,
    title: 'Price negotiation',
    text: 'Offers read, counters priced against your floor. At or above it closes; below it escalates to you, every time.',
  },
  {
    icon: ChartColumn,
    title: 'Growth analytics',
    text: 'Inquiry-to-sale ratio, stale stock, negotiation patterns, volume trends. Rule-based arithmetic — no forecast, no AI guess.',
  },
  {
    icon: BellRing,
    title: 'Restock notify',
    text: 'A waitlist per product. Mark it back in stock and the people who asked are staged — you press send.',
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

const channels = [
  { name: 'Facebook Page', status: 'Connected' },
  { name: 'Messenger', status: 'Connected' },
  { name: 'Instagram DM', status: 'Soon' },
  { name: 'WhatsApp', status: 'Soon' },
];

const faqs = [
  {
    q: 'Will it message my customers without me?',
    a: 'No DM ever sends itself — the co-pilot drafts and you send. The one exception is comments, and only if you switch auto-reply on for a specific post: then routine intents like price and delivery can be answered directly. Complaints, ambiguous comments and anything the classifier is unsure about are always left for you.',
  },
  {
    q: 'Who decides the price?',
    a: 'You do, per product. You set a floor and a maximum discount, and the tighter of the two wins. The model only reads what the buyer offered and phrases a price that has already been decided in code. At or above your floor it can close; below it, it stops and asks you — no matter how many rounds in you are.',
  },
  {
    q: 'What does it connect to today?',
    a: 'A Facebook Page and its Messenger inbox, over the normal Meta OAuth flow. Instagram and WhatsApp threads share the same model underneath but are not wired up yet, so they are marked as coming rather than promised.',
  },
  {
    q: 'Does it write the way I write?',
    a: 'It is calibrated to. A short set of style questions captures how formal you are, how you greet people and how you close — and that voice is what captions, DM drafts and comment replies are generated against.',
  },
  {
    q: 'What counts as a sale in the analytics?',
    a: 'An agreed negotiation, not a delivered order. There is no orders module yet, so the inquiry-to-sale ratio uses agreement as its proxy. That is stated on the screen too rather than quietly rounded up.',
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
            <span className="dordam-display text-[20px] font-semibold text-ink">Dordam</span>
          </span>

          <div className="hidden items-center gap-8 md:flex">
            <a
              href="#day"
              className="font-body text-[13px] font-medium text-ink/60 transition hover:text-ink"
            >
              How a day goes
            </a>
            <a
              href="#modules"
              className="font-body text-[13px] font-medium text-ink/60 transition hover:text-ink"
            >
              What it does
            </a>
            <a
              href="#control"
              className="font-body text-[13px] font-medium text-ink/60 transition hover:text-ink"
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
              className="rounded-lg bg-ink px-4 py-2 font-body text-[13px] font-semibold text-paper shadow-[0_1px_2px_rgba(19,26,23,0.18),0_6px_14px_-8px_rgba(19,26,23,0.6)] transition hover:bg-ink/90 motion-safe:hover:-translate-y-px"
            >
              Start free
            </Link>
          </div>
        </div>
      </nav>

      <header className="mx-auto max-w-6xl px-5 pt-14 pb-6 sm:px-8 sm:pt-24">
        <Reveal>
          <span className="inline-flex items-center gap-2 rounded-full border border-rule bg-white/70 py-1.5 pr-3.5 pl-2 font-body text-[11.5px] font-semibold tracking-wide text-ink/65 shadow-[0_1px_2px_rgba(19,26,23,0.04)] backdrop-blur">
            <span className="dordam-pulse size-1.5 rounded-full bg-approve" aria-hidden="true" />
            An operations co-pilot for online sellers in Bangladesh
          </span>
        </Reveal>

        <Reveal delay={70}>
          <h1 className="dordam-display mt-6 max-w-3xl text-[40px] leading-[1.04] font-semibold text-ink sm:text-[56px] lg:text-[68px]">
            They will always ask for <span className="dordam-mark">last price</span>.
          </h1>
        </Reveal>

        <Reveal delay={140}>
          <p className="mt-6 max-w-xl font-body text-[16px] leading-relaxed text-ink/70 sm:text-[18px]">
            Dordam drafts the reply, holds the floor you set, and waits for your tap. No price goes
            out under your line, and no DM sends itself.
          </p>
        </Reveal>

        <Reveal delay={200}>
          <div className="mt-8 flex flex-wrap items-center gap-3">
            <Link
              href="/register"
              className="group inline-flex items-center gap-2 rounded-xl bg-gradient-to-b from-approve-lift to-approve px-6 py-3.5 font-body text-[14.5px] font-semibold text-white shadow-[0_1px_2px_rgba(19,26,23,0.14),0_10px_26px_-10px_rgba(12,92,61,0.7)] transition hover:brightness-110 motion-safe:duration-200 motion-safe:hover:-translate-y-0.5"
            >
              Start free
              <ArrowRight
                aria-hidden="true"
                className="size-4 transition-transform motion-safe:group-hover:translate-x-0.5"
              />
            </Link>
            <Link
              href="/login"
              className="inline-flex items-center rounded-xl border border-rule bg-white/70 px-6 py-3.5 font-body text-[14.5px] font-semibold text-ink shadow-[0_1px_2px_rgba(19,26,23,0.04)] backdrop-blur transition hover:border-ink/25 hover:bg-white motion-safe:hover:-translate-y-0.5"
            >
              I have an account
            </Link>
          </div>

          <p className="mt-5 flex flex-wrap items-center gap-x-5 gap-y-2 font-body text-[12.5px] text-ink/50">
            <span className="inline-flex items-center gap-1.5">
              <Check aria-hidden="true" className="size-3.5 text-approve" />
              No card
            </span>
            <span className="inline-flex items-center gap-1.5">
              <Check aria-hidden="true" className="size-3.5 text-approve" />
              Connect your Page in a couple of clicks
            </span>
            <span className="inline-flex items-center gap-1.5">
              <Check aria-hidden="true" className="size-3.5 text-approve" />
              Nothing publishes without you
            </span>
          </p>
        </Reveal>
      </header>

      {/* The thesis is the mechanic, so it sits directly under the headline rather than
          as a screenshot beside it. */}
      <section
        className="mx-auto max-w-6xl px-5 pt-8 pb-6 sm:px-8"
        aria-label="How a negotiation works"
      >
        <Reveal delay={120}>
          <NegotiationThread />
        </Reveal>

        <Reveal delay={60}>
          <p className="mt-5 max-w-xl font-body text-[13.5px] leading-relaxed text-ink/55">
            <span className="font-bangla text-ink/80">দরদাম</span> is the haggle itself — the back
            and forth over price. It is the part of the day that eats the most time, so it is the
            part the co-pilot is built around.
          </p>
        </Reveal>
      </section>

      {/* Channel state, stated plainly. Two of these are not built, and saying so here
          costs less than a visitor finding out after they connect. */}
      <section className="mx-auto max-w-6xl px-5 py-10 sm:px-8" aria-label="Channels">
        <Reveal>
          <div className="flex flex-wrap items-center gap-x-8 gap-y-4 border-y border-rule py-5">
            <span className="font-body text-[10.5px] font-bold tracking-[0.16em] text-ink/40 uppercase">
              Works with
            </span>
            {channels.map((channel) => (
              <span key={channel.name} className="inline-flex items-center gap-2">
                <span className="font-body text-[13.5px] font-semibold text-ink/75">
                  {channel.name}
                </span>
                <span
                  className={
                    channel.status === 'Connected'
                      ? 'rounded-full bg-approve/10 px-2 py-0.5 font-body text-[10px] font-bold tracking-wide text-approve uppercase'
                      : 'rounded-full bg-ink/[0.06] px-2 py-0.5 font-body text-[10px] font-bold tracking-wide text-ink/45 uppercase'
                  }
                >
                  {channel.status}
                </span>
              </span>
            ))}
          </div>
        </Reveal>
      </section>

      <section id="day" className="mx-auto max-w-6xl scroll-mt-24 px-5 py-16 sm:px-8 sm:py-24">
        <Reveal>
          <p className="font-body text-[10.5px] font-bold tracking-[0.16em] text-approve uppercase">
            The loop
          </p>
          <h2 className="dordam-display mt-3 max-w-lg text-[30px] leading-tight font-semibold text-ink sm:text-[38px]">
            One day, one thread.
          </h2>
        </Reveal>

        <ol className="relative mt-12 max-w-2xl list-none pl-8">
          {/* The rail fades out at the bottom because the day does not end there — it
              starts over, which is what the line under the list says. */}
          <span
            aria-hidden="true"
            className="absolute top-2 bottom-0 left-0 w-px bg-gradient-to-b from-approve/40 via-rule to-transparent"
          />
          {day.map((step, index) => (
            <Reveal as="li" key={step.lead} delay={index * 60} className="relative pb-9 last:pb-0">
              <span
                aria-hidden="true"
                className="absolute top-[6px] -left-8 grid size-[15px] -translate-x-1/2 place-items-center rounded-full border border-approve/25 bg-paper"
              >
                <span className="size-[7px] rounded-full bg-approve" />
              </span>
              <p className="font-body text-[15.5px] font-semibold text-ink">{step.lead}</p>
              <p className="mt-1.5 font-body text-[14px] leading-relaxed text-ink/65">{step.text}</p>
            </Reveal>
          ))}
        </ol>

        <Reveal delay={80}>
          <p className="mt-5 max-w-2xl pl-8 font-body text-[14px] text-ink/45">
            Then you post the next thing, and it starts again.
          </p>
        </Reveal>
      </section>

      <section id="modules" className="mx-auto max-w-6xl scroll-mt-24 px-5 pb-16 sm:px-8 sm:pb-24">
        <Reveal>
          <p className="font-body text-[10.5px] font-bold tracking-[0.16em] text-approve uppercase">
            The modules
          </p>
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
                className="dordam-card dordam-card-hover rounded-2xl p-6"
              >
                <span className="grid size-10 place-items-center rounded-xl border border-approve/15 bg-gradient-to-br from-approve/[0.12] to-approve/[0.04] text-approve">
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

      <section id="control" className="mx-auto max-w-6xl scroll-mt-24 px-5 pb-16 sm:px-8 sm:pb-24">
        <Reveal>
          <p className="font-body text-[10.5px] font-bold tracking-[0.16em] text-taka uppercase">
            Control
          </p>
          <h2 className="dordam-display mt-3 max-w-xl text-[30px] leading-tight font-semibold text-ink sm:text-[38px]">
            An assistant, not an autopilot.
          </h2>
        </Reveal>

        <div className="mt-11 grid gap-px overflow-hidden rounded-2xl border border-rule bg-rule sm:grid-cols-3">
          {guarantees.map((guarantee, index) => {
            const Icon = guarantee.icon;

            return (
              <Reveal
                key={guarantee.title}
                delay={index * 80}
                className="bg-gradient-to-b from-white/90 to-white/60 p-7 backdrop-blur"
              >
                <Icon aria-hidden="true" className="size-5 text-approve" strokeWidth={1.7} />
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

      {/* Analytics is the one module that is not a step in the loop, so it is not drawn
          as one. */}
      <section className="mx-auto max-w-6xl px-5 pb-16 sm:px-8 sm:pb-24">
        <Reveal>
          <div className="grid items-center gap-10 rounded-2xl border border-rule bg-gradient-to-br from-white/85 to-white/50 p-8 backdrop-blur sm:p-11 lg:grid-cols-[1.05fr_0.95fr]">
            <div>
              <h2 className="dordam-display text-[26px] font-semibold text-ink sm:text-[30px]">
                Analytics is not a step.
              </h2>
              <p className="mt-4 max-w-md font-body text-[14.5px] leading-relaxed text-ink/65">
                It is the ledger you open when the day is done — what sold, what went quiet, and what
                people kept asking for and could not get.
              </p>
              <p className="mt-4 max-w-md font-body text-[13px] leading-relaxed text-ink/45">
                Plain arithmetic over your own comments, DMs and negotiations. No forecast, no model
                call, and a “sale” means an agreed negotiation — which the screen says out loud
                rather than rounding up.
              </p>
            </div>

            {/* A ledger, not a dashboard: four counts and one bar row, because that is
                genuinely all the module computes. */}
            <div className="rounded-xl border border-rule bg-white/80 p-6">
              <p className="font-body text-[10.5px] font-bold tracking-[0.16em] text-ink/40 uppercase">
                This week
              </p>
              <dl className="mt-5 grid grid-cols-2 gap-x-6 gap-y-5">
                {[
                  { label: 'Inquiries', value: '128' },
                  { label: 'Agreed', value: '41' },
                  { label: 'Below floor', value: '17' },
                  { label: 'Stale stock', value: '3' },
                ].map((stat) => (
                  <div key={stat.label}>
                    <dt className="font-body text-[11.5px] text-ink/50">{stat.label}</dt>
                    <dd className="dordam-numeric dordam-display mt-1 text-[26px] font-semibold text-ink">
                      {stat.value}
                    </dd>
                  </div>
                ))}
              </dl>

              <div className="mt-6 border-t border-rule pt-5">
                <p className="font-body text-[11.5px] text-ink/50">Inquiry to agreement</p>
                <div
                  className="mt-2.5 h-1.5 overflow-hidden rounded-full bg-ink/[0.07]"
                  role="img"
                  aria-label="32 percent of inquiries reached an agreed price"
                >
                  <span className="block h-full w-[32%] rounded-full bg-gradient-to-r from-approve-lift to-approve" />
                </div>
                <p className="dordam-numeric mt-2 font-body text-[11.5px] text-ink/45">
                  32% · sample figures
                </p>
              </div>
            </div>
          </div>
        </Reveal>
      </section>

      <section className="mx-auto max-w-6xl px-5 pb-16 sm:px-8 sm:pb-24">
        <Reveal>
          <div className="mx-auto max-w-3xl text-center">
            <span
              aria-hidden="true"
              className="mx-auto block h-px w-16 bg-gradient-to-r from-transparent via-taka/50 to-transparent"
            />
            <p className="dordam-display mt-8 text-[26px] leading-snug font-semibold text-balance text-ink sm:text-[32px]">
              The haggling is the job. Everything around it is admin.
            </p>
            <p className="mt-6 font-body text-[13px] leading-relaxed text-ink/55">
              That premise came out of building this with{' '}
              <span className="font-semibold text-ink/75">TechMart</span> — the demo client, an
              actual business rather than a logo on a wall.
            </p>
          </div>
        </Reveal>
      </section>

      <section className="mx-auto max-w-3xl px-5 pb-16 sm:px-8 sm:pb-24">
        <Reveal>
          <h2 className="dordam-display text-[26px] leading-tight font-semibold text-ink sm:text-[32px]">
            Straight answers.
          </h2>
        </Reveal>

        <div className="mt-8 divide-y divide-rule border-y border-rule">
          {faqs.map((faq, index) => (
            <Reveal key={faq.q} delay={index * 40}>
              <details className="group">
                <summary className="flex cursor-pointer list-none items-center justify-between gap-6 py-5 font-body text-[15px] font-semibold text-ink transition hover:text-approve [&::-webkit-details-marker]:hidden">
                  {faq.q}
                  <ChevronDown
                    aria-hidden="true"
                    className="size-4 shrink-0 text-ink/40 transition-transform duration-300 group-open:rotate-180"
                  />
                </summary>
                <p className="pr-10 pb-5 font-body text-[14px] leading-relaxed text-ink/65">
                  {faq.a}
                </p>
              </details>
            </Reveal>
          ))}
        </div>
      </section>

      <section className="mx-auto max-w-6xl px-5 pb-20 sm:px-8 sm:pb-28">
        <Reveal>
          <div className="relative overflow-hidden rounded-3xl bg-pitch px-8 py-14 text-center sm:px-14 sm:py-20">
            {/* One warm and one green wash inside the panel, so the dark block has the
                same light on it as the rest of the page. */}
            <span
              aria-hidden="true"
              className="pointer-events-none absolute inset-0 opacity-70"
              style={{
                background:
                  'radial-gradient(38rem 22rem at 20% -10%, rgba(18,128,90,0.35), transparent 62%), radial-gradient(32rem 20rem at 88% 110%, rgba(184,115,10,0.28), transparent 60%)',
              }}
            />
            <div className="relative">
              <h2 className="dordam-display mx-auto max-w-xl text-[32px] leading-tight font-semibold text-paper sm:text-[44px]">
                Your floor. Your words. Your tap.
              </h2>
              <p className="mx-auto mt-5 max-w-md font-body text-[15px] leading-relaxed text-paper/65">
                Connect your Page and the drafts start appearing. Send the ones you like.
              </p>
              <Link
                href="/register"
                className="group mt-9 inline-flex items-center gap-2 rounded-xl bg-paper px-7 py-3.5 font-body text-[14.5px] font-semibold text-ink shadow-[0_12px_30px_-12px_rgba(0,0,0,0.7)] transition hover:bg-white motion-safe:duration-200 motion-safe:hover:-translate-y-0.5"
              >
                Start free
                <ArrowRight
                  aria-hidden="true"
                  className="size-4 transition-transform motion-safe:group-hover:translate-x-0.5"
                />
              </Link>
              <p className="mt-5 font-body text-[12px] text-paper/45">
                No card. Cancel by disconnecting the Page.
              </p>
            </div>
          </div>
        </Reveal>
      </section>

      <footer className="border-t border-rule">
        <div className="mx-auto max-w-6xl px-5 py-12 sm:px-8">
          <div className="flex flex-col gap-10 sm:flex-row sm:justify-between">
            <div className="max-w-xs">
              <span className="inline-flex items-center gap-2.5">
                <Logo className="size-5 shrink-0 text-ink" />
                <span className="dordam-display text-[19px] font-semibold text-ink">Dordam</span>
              </span>
              <p className="mt-3 font-body text-[12.5px] leading-relaxed text-ink/50">
                <span className="font-bangla">দরদাম</span> — the bargaining the negotiation module
                is named for.
              </p>
            </div>

            <div className="flex gap-14">
              <div>
                <p className="font-body text-[10.5px] font-bold tracking-[0.16em] text-ink/40 uppercase">
                  Product
                </p>
                <div className="mt-4 flex flex-col gap-2.5">
                  <a
                    href="#day"
                    className="font-body text-[13px] text-ink/60 transition hover:text-ink"
                  >
                    How a day goes
                  </a>
                  <a
                    href="#modules"
                    className="font-body text-[13px] text-ink/60 transition hover:text-ink"
                  >
                    What it does
                  </a>
                  <a
                    href="#control"
                    className="font-body text-[13px] text-ink/60 transition hover:text-ink"
                  >
                    Control
                  </a>
                </div>
              </div>

              <div>
                <p className="font-body text-[10.5px] font-bold tracking-[0.16em] text-ink/40 uppercase">
                  Account
                </p>
                <div className="mt-4 flex flex-col gap-2.5">
                  <Link
                    href="/login"
                    className="font-body text-[13px] text-ink/60 transition hover:text-ink"
                  >
                    Log in
                  </Link>
                  <Link
                    href="/register"
                    className="font-body text-[13px] text-ink/60 transition hover:text-ink"
                  >
                    Register
                  </Link>
                </div>
              </div>
            </div>
          </div>

          <div className="mt-12 border-t border-rule pt-6">
            <p className="font-body text-[12px] text-ink/45">
              © {new Date().getFullYear()} Dordam
            </p>
          </div>
        </div>
      </footer>
    </div>
  );
}
