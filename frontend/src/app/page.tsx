"use client";

import Link from "next/link";
import { Inter, Noto_Sans_Bengali } from "next/font/google";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import {
  ArrowRight,
  BadgeCheck,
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
  Sparkles,
} from "lucide-react";
import { Logo } from "@/components/Logo";
import { Wordmark } from "@/components/Wordmark";
import { BeforeAfter } from "@/components/landing/BeforeAfter";
import { ChaosToOrder } from "@/components/landing/ChaosToOrder";
import { CountUp, Meter } from "@/components/landing/CountUp";
import { DashboardDemo } from "@/components/landing/DashboardDemo";
import { HeroDemo } from "@/components/landing/HeroDemo";
import { HumanLoop } from "@/components/landing/HumanLoop";
import { Reveal } from "@/components/landing/Reveal";
import { useInView } from "@/hooks/useLandingMotion";
import { AmbientField } from "@/components/landing/AmbientField";
import { RevealText } from "@/components/landing/RevealText";
import { SellerVignette } from "@/components/landing/SellerVignette";
import { StoryScroll, type StoryStep } from "@/components/landing/StoryScroll";
import {
  CommentsDemo,
  ContentDemo,
  InboxDemo,
  NegotiationDemo,
  RestockDemo,
} from "@/components/landing/story-demos";
import { readStoredAuth } from "@/lib/auth/token";

// One face, two roles. A grotesque built for interface text holds a 60px headline
// at a tight track as well as it holds an 11px label, which is what lets the page
// look like the product rather than like a brochure about it — and one family is
// one download instead of two. Bengali is loaded for the ৳ glyph the Latin face
// does not carry; there is no Bengali copy on the page.
const inter = Inter({
  subsets: ["latin"],
  variable: "--font-inter",
  display: "swap",
});
const bengali = Noto_Sans_Bengali({
  subsets: ["bengali"],
  variable: "--font-bengali",
  display: "swap",
});

// The five moments of a selling day, each carrying the module that handles it and
// a working miniature of that module. The icons are the same ones the feature grid
// uses further down: that correspondence is the argument — these are not five
// features in a row, they are one day passing through one product.
const story: StoryStep[] = [
  {
    index: "01",
    icon: ImagePlus,
    hue: "hue-blue",
    lead: "You post a product.",
    text: "Photo cleaned up, caption written in your voice. It waits in approvals until you publish it.",
    Demo: ContentDemo,
  },
  {
    index: "02",
    icon: MessageCircle,
    hue: "hue-violet",
    lead: "The comments start.",
    text: "Every comment classified the moment it lands. Routine intents can answer themselves on the posts where you switched that on; anything unusual is left alone and flagged.",
    Demo: CommentsDemo,
  },
  {
    index: "03",
    icon: Inbox,
    hue: "hue-sky",
    lead: "It moves to DM.",
    text: "Every thread in one place, each with a reply already drafted the way you write — and none of them able to send itself.",
    Demo: InboxDemo,
  },
  {
    index: "04",
    icon: Handshake,
    hue: "hue-amber",
    lead: "They ask for last price.",
    text: "The counter is worked out against the floor you set, in code. Under the line it stops and asks you.",
    Demo: NegotiationDemo,
  },
  {
    index: "05",
    icon: BellRing,
    hue: "hue-pink",
    lead: "It sells out.",
    text: "The people who asked about that exact product hear when it is back. Only them, only once, and only when you send it.",
    Demo: RestockDemo,
  },
];

// The six modules, named the way an owner would name them. Used on the first
// screen as a one-line contents page, so nobody reads the headline, sees a
// negotiation demo underneath it and concludes the product is a haggling tool.
const modules = [
  { icon: ImagePlus, hue: "hue-blue", title: "Content" },
  { icon: MessageCircle, hue: "hue-violet", title: "Comments" },
  { icon: Inbox, hue: "hue-sky", title: "Inbox" },
  { icon: Handshake, hue: "hue-amber", title: "Negotiation" },
  { icon: ChartColumn, hue: "hue-teal", title: "Analytics" },
  { icon: BellRing, hue: "hue-pink", title: "Restock" },
];

// Each one is a claim the codebase can be held to, which is why they are phrased
// as mechanics rather than as reassurance.
const guarantees = [
  {
    icon: ShieldCheck,
    hue: "hue-amber",
    title: "The floor is code.",
    text: "AI can talk. It cannot break your rules. Your price floor and max discount are enforced in plain C# before the model is asked to phrase anything — a prompt cannot talk its way under a number it never sees as negotiable.",
  },
  {
    icon: BadgeCheck,
    hue: "hue-green",
    title: "The tap is yours.",
    text: "Captions, DM replies, restock blasts and below-floor offers all land in one approval queue. Nothing in that queue moves on its own, however long you leave it there.",
  },
  {
    icon: Lock,
    hue: "hue-blue",
    title: "The token stays put.",
    text: "Your Page access token is encrypted at rest and never sent to the browser. Every query is scoped to your business by a database filter that fails closed.",
  },
];

const channels = [
  { name: "Facebook Page", status: "Live" },
  { name: "Messenger", status: "Live" },
  { name: "Instagram DM", status: "Soon" },
  { name: "WhatsApp", status: "Soon" },
];

const metrics = [
  { label: "Inquiries", value: 128, note: "comments and DMs read" },
  { label: "Agreed", value: 41, note: "negotiations that landed" },
  { label: "Below floor", value: 17, note: "escalated to you, not answered" },
  { label: "Stale products", value: 3, note: "no inquiry in 14 days" },
];

// Restock and Price Negotiation are Pro-only in their entirety, not just capped — the two
// modules the backend refuses outright on Free (see PlanGate.RequirePro). Comments, Marketing
// and Inbox stay available on Free but metered, since those are the calls that cost real money
// on every use regardless of plan.
const plans = [
  {
    name: "Free",
    price: "৳0",
    period: "forever",
    hue: "hue-sky",
    tagline: "Everything you need to try the co-pilot end to end.",
    cta: "Start free",
    highlight: false,
    features: [
      { text: "Comment classification — 50 a month", included: true },
      { text: "Inbox drafts — 50 a month", included: true },
      { text: "Marketing generation — 10 a month", included: true },
      { text: "Growth summary", included: true },
      { text: "1 connected Facebook Page", included: true },
      { text: "Price negotiation", included: false },
      { text: "Restock waitlist & back-in-stock alerts", included: false },
      { text: "Per-product analytics", included: false },
    ],
  },
  {
    name: "Pro",
    price: "৳500",
    period: "/month",
    hue: "hue-amber",
    tagline: "Everything unlocked, including the two modules Free doesn't get.",
    cta: "Get Pro",
    highlight: true,
    features: [
      { text: "Comment classification, unlimited", included: true },
      { text: "Inbox drafts, unlimited", included: true },
      { text: "Marketing generation, unlimited", included: true },
      { text: "Full growth analytics, per product", included: true },
      { text: "Price negotiation, floor enforced in code", included: true },
      { text: "Restock waitlist & back-in-stock alerts", included: true },
      { text: "1 connected Facebook Page", included: true },
    ],
  },
];

const faqs = [
  {
    q: "Will it message my customers without me?",
    a: "No DM ever sends itself — the co-pilot drafts and you send. The one exception is comments, and only if you switch auto-reply on for a specific post: then routine intents like price and delivery can be answered directly. Complaints, ambiguous comments and anything the classifier is unsure about are always left for you.",
  },
  {
    q: "Does it write the way I write?",
    a: "It is calibrated to. A short set of style questions captures how formal you are, how you greet people and how you close — and that voice is what captions, DM drafts and comment replies are generated against.",
  },
  {
    q: "What is not built yet?",
    a: "Instagram and WhatsApp threads, and orders. No orders module means analytics counts an agreed negotiation rather than a delivered sale, which the screen says out loud instead of quietly rounding up. Everything else described on this page is running.",
  },
];

const SHELL = "mx-auto max-w-6xl px-5 sm:px-8 xl:max-w-[84rem]";

export default function LandingPage() {
  const router = useRouter();
  const [stuck, setStuck] = useState(false);

  // Drives the character and the board beneath it from a single crossing, so the
  // two arrive as one movement rather than as two blocks each taking its cue.
  const { ref: problemRef, inView: problemInView } = useInView<HTMLDivElement>({
    threshold: 0.05,
    rootMargin: "0px 0px -12% 0px",
  });

  // A second, looser watch over the character and the board together. It stays
  // true while any part of the pair is on screen, which is what lets one of them
  // be read while the other is off the top without stopping the clock they share
  // — `useSequence` rewinds to beat 0 whenever its trigger goes false.
  const { ref: pairRef, inView: pairActive } = useInView<HTMLDivElement>({
    once: false,
    threshold: 0,
    rootMargin: "0px",
  });

  // Already signed in? Skip the pitch and go straight to the right place.
  useEffect(() => {
    const stored = readStoredAuth();

    if (stored) {
      router.replace(stored.business.role === "Admin" ? "/admin" : "/overview");
    }
  }, [router]);

  // Nav only earns its background once the hero has scrolled under it.
  useEffect(() => {
    const onScroll = () => setStuck(window.scrollY > 12);

    onScroll();
    window.addEventListener("scroll", onScroll, { passive: true });

    return () => window.removeEventListener("scroll", onScroll);
  }, []);

  return (
    <div
      className={`${inter.variable} ${bengali.variable} sp-landing min-h-screen`}
    >
      <AmbientField />

      <a
        href="#hero"
        className="sr-only focus:not-sr-only focus:absolute focus:top-3 focus:left-3 focus:z-[60] focus:rounded-lg focus:bg-paper focus:px-4 focus:py-2 focus:text-[13px] focus:font-semibold focus:text-ink"
      >
        Skip to content
      </a>

      <nav
        data-stuck={stuck}
        className="sp-nav sticky top-0 z-50"
        aria-label="Primary"
      >
        <div className={`${SHELL} flex items-center justify-between py-4`}>
          <span className="inline-flex items-center gap-2.5">
            <Logo className="size-5 shrink-0 text-primary" />
            <Wordmark className="sp-display text-[19px] font-semibold whitespace-nowrap" />
          </span>

          <div className="hidden items-center gap-8 md:flex">
            <a
              href="#how"
              className="text-[13px] font-medium text-ink/68 transition hover:text-ink"
            >
              How it works
            </a>
            <a
              href="#control"
              className="text-[13px] font-medium text-ink/68 transition hover:text-ink"
            >
              Control
            </a>
            <a
              href="#workspace"
              className="text-[13px] font-medium text-ink/68 transition hover:text-ink"
            >
              The workspace
            </a>
            <a
              href="#pricing"
              className="text-[13px] font-medium text-ink/68 transition hover:text-ink"
            >
              Pricing
            </a>
          </div>

          <div className="flex items-center gap-2 sm:gap-4">
            {/* The pair reads as a pair: same geometry, same sheen, one filled
                and one not. Only the primary carries the idle pass — two
                buttons catching the light in the same corner would read as a
                glitch rather than as emphasis. */}
            <Link
              href="/login"
              className="sp-cta-ghost inline-flex items-center rounded-lg px-4 py-2 text-[13px] font-semibold text-ink motion-safe:hover:-translate-y-px"
            >
              Log in
            </Link>
            <Link
              href="/register"
              className="sp-cta sp-cta-idle group inline-flex items-center gap-1.5 rounded-lg px-4 py-2 text-[13px] font-semibold text-canvas motion-safe:hover:-translate-y-px"
            >
              Start free
              <ArrowRight
                aria-hidden="true"
                className="size-3.5 transition-transform motion-safe:group-hover:translate-x-0.5"
              />
            </Link>
          </div>
        </div>
      </nav>

      {/* ================= HERO ================= */}
      <header id="hero" className={`${SHELL} scroll-mt-24 pt-12 pb-8 sm:pt-20`}>
        <div className="grid grid-cols-[minmax(0,1fr)] items-center gap-12 lg:grid-cols-[minmax(0,0.9fr)_minmax(0,1.1fr)] lg:gap-14">
          <div>
            <Reveal>
              <span className="sp-eyebrow hue-green">
                <span
                  className="sp-pulse size-1.5 rounded-full bg-approve"
                  aria-hidden="true"
                />
                An operations co-pilot for online sellers in Bangladesh
              </span>
            </Reveal>

            <RevealText
              as="h1"
              delay={70}
              text="You are still answering at midnight."
              accent="at midnight"
              className="sp-display mt-6 text-[42px] leading-[1.04] sm:text-[58px] lg:text-[52px] xl:text-[62px]"
            />

            <Reveal delay={140}>
              <p className="mt-6 max-w-lg text-[16.5px] leading-relaxed text-ink/70 sm:text-[18px]">
                Your customers keep asking. Your business shouldn&apos;t have
                to. SalesPilot reads every comment and DM, drafts the reply in
                your voice, checks the price against a floor held in code — and
                waits for your tap.
              </p>
            </Reveal>

            <Reveal delay={200}>
              <div className="mt-8 flex flex-wrap items-center gap-3">
                <Link
                  href="/register"
                  className="sp-cta group inline-flex items-center gap-2 rounded-xl px-6 py-3.5 text-[14.5px] font-semibold text-canvas motion-safe:hover:-translate-y-0.5"
                >
                  Start free
                  <ArrowRight
                    aria-hidden="true"
                    className="size-4 transition-transform motion-safe:group-hover:translate-x-0.5"
                  />
                </Link>
                <a
                  href="#how"
                  className="sp-cta-ghost inline-flex items-center gap-2 rounded-xl px-6 py-3.5 text-[14.5px] font-semibold text-ink motion-safe:hover:-translate-y-0.5"
                >
                  See how it works
                  <ChevronDown aria-hidden="true" className="size-4" />
                </a>
              </div>

              <p className="mt-5 flex flex-wrap items-center gap-x-5 gap-y-2 text-[12.5px] text-ink/65">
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

            <Reveal delay={260}>
              <ul className="sp-rule-top mt-10 flex list-none flex-wrap items-center gap-x-6 gap-y-3.5 pt-6">
                {modules.map((module) => {
                  const Icon = module.icon;

                  return (
                    <li
                      key={module.title}
                      className="inline-flex items-center gap-2"
                    >
                      <span
                        aria-hidden="true"
                        className={`sp-tile ${module.hue} grid size-6 place-items-center rounded-md`}
                      >
                        <Icon className="size-3.5" strokeWidth={1.8} />
                      </span>
                      <span className="text-[13px] font-medium text-ink/70">
                        {module.title}
                      </span>
                    </li>
                  );
                })}
              </ul>
            </Reveal>
          </div>

          <Reveal delay={180}>
            <HeroDemo />
          </Reveal>
        </div>
      </header>

      {/* Channel state, stated plainly. Two of these are not built, and saying so
          here costs less than a visitor finding out after they connect. */}
      <section className={`${SHELL} py-8`} aria-label="Channels">
        <Reveal>
          <div className="sp-rule-y flex flex-wrap items-center gap-x-8 gap-y-4 py-5">
            <span className="text-[10.5px] font-bold tracking-[0.16em] text-ink/55 uppercase">
              Works with
            </span>
            {channels.map((channel) => (
              <span
                key={channel.name}
                className="inline-flex items-center gap-2"
              >
                <span className="text-[13.5px] font-semibold text-ink/75">
                  {channel.name}
                </span>
                <span
                  className={
                    channel.status === "Live"
                      ? "rounded-full bg-approve/12 px-2.5 py-0.5 text-[10px] font-bold tracking-wide text-approve uppercase ring-1 ring-approve/25 ring-inset"
                      : "rounded-full bg-white/[0.05] px-2.5 py-0.5 text-[10px] font-bold tracking-wide text-ink/60 uppercase ring-1 ring-rule-strong ring-inset"
                  }
                >
                  {channel.status}
                </span>
              </span>
            ))}
          </div>
        </Reveal>
      </section>

      {/* ================= PROBLEM ================= */}
      <div className="sp-band-deep">
        <section
          className={`${SHELL} py-16 sm:py-24`}
          aria-labelledby="problem-heading"
        >
          <div ref={pairRef}>
            <div
              ref={problemRef}
              className="grid grid-cols-[minmax(0,1fr)] items-center gap-10 lg:grid-cols-[minmax(0,42rem)_minmax(0,1fr)]"
            >
              <Reveal>
                <span className="sp-eyebrow hue-rose">The problem</span>
                <RevealText
                  id="problem-heading"
                  text="Running a social-commerce business shouldn’t mean answering messages all night."
                  className="sp-display mt-4 text-[30px] leading-[1.08] sm:text-[42px]"
                />
                <p className="mt-5 text-[15px] leading-relaxed text-ink/68 sm:text-[16px]">
                  Every one of these is a real question with a real answer. None
                  of them needs you awake at one in the morning to give it.
                </p>
              </Reveal>

              <Reveal
                shown={problemInView}
                delay={100}
                className="justify-self-start lg:justify-self-end"
              >
                <SellerVignette active={pairActive} />
              </Reveal>
            </div>

            {/* Same trigger, same delay as the character above: the two are one
              beat, so they must not each wait for their own turn. */}
            <Reveal shown={problemInView} delay={100} className="mt-12">
              <ChaosToOrder active={pairActive} />
            </Reveal>
          </div>

          <Reveal delay={80}>
            <p className="sp-display mt-8 text-center text-[24px] leading-[1.15] text-ink sm:text-[30px]">
              SalesPilot organises the chaos.
            </p>
          </Reveal>
        </section>
      </div>

      {/* ================= BEFORE → AFTER ================= */}
      <section
        className={`${SHELL} py-16 sm:py-24`}
        aria-labelledby="collapse-heading"
      >
        <Reveal className="max-w-xl">
          <span className="sp-eyebrow hue-blue">Before and after</span>
          <RevealText
            id="collapse-heading"
            text="Six jobs. One screen."
            className="sp-display mt-4 text-[32px] leading-[1.06] sm:text-[44px]"
          />
          <p className="mt-5 text-[15px] leading-relaxed text-ink/68 sm:text-[16px]">
            Not six tools bolted together — the same product record, the same
            customer and the same approval queue, seen from six angles.
          </p>
        </Reveal>

        <div className="mt-10">
          <BeforeAfter />
        </div>
      </section>

      {/* ================= HOW IT WORKS ================= */}
      <div className="sp-band-cool">
        <section id="how" className={`${SHELL} scroll-mt-24 py-16 sm:py-24`}>
          {/* Two columns on wide screens: the framing stays put while the day
              scrolls past it, so the argument is on screen for the whole story. */}
          <div className="grid grid-cols-[minmax(0,1fr)] gap-12 lg:grid-cols-[minmax(0,300px)_minmax(0,1fr)] lg:gap-16">
            <Reveal className="lg:sticky lg:top-28 lg:self-start">
              <span className="sp-eyebrow hue-violet">How it works</span>
              <RevealText
                text="One day, one thread."
                className="sp-display mt-4 text-[30px] leading-[1.08] sm:text-[38px]"
              />
              <p className="mt-5 max-w-sm text-[14.5px] leading-relaxed text-ink/68">
                One customer and one product record, moving through five moments
                of the same day — not five separate tools you switch between.
                Scroll, and the day runs.
              </p>
            </Reveal>

            <StoryScroll steps={story} />
          </div>
        </section>
      </div>

      {/* ================= HUMAN IN THE LOOP ================= */}
      <div className="sp-band-cool">
        <section
          id="control"
          className={`${SHELL} scroll-mt-24 py-16 sm:py-24`}
        >
          <Reveal className="max-w-2xl">
            <span className="sp-eyebrow hue-green">Control</span>
            <RevealText
              text="An assistant, not an autopilot."
              className="sp-display mt-4 text-[32px] leading-[1.06] sm:text-[44px]"
            />
            <p className="mt-5 text-[15px] leading-relaxed text-ink/68 sm:text-[16px]">
              The haggling is the job; everything around it is admin. SalesPilot
              takes the admin and leaves every decision that costs money with
              you — enforced three ways.
            </p>
          </Reveal>

          <Reveal delay={120} className="mt-10">
            <HumanLoop />
          </Reveal>

          <div className="sp-grid-lines sp-panel mt-6 grid gap-px overflow-hidden rounded-2xl sm:grid-cols-3">
            {guarantees.map((guarantee, index) => {
              const Icon = guarantee.icon;

              return (
                <Reveal
                  key={guarantee.title}
                  delay={index * 80}
                  className={`${guarantee.hue} bg-canvas-cool/90 p-6`}
                >
                  <span
                    aria-hidden="true"
                    className="sp-tile grid size-10 place-items-center rounded-lg"
                  >
                    <Icon className="size-[18px]" strokeWidth={1.7} />
                  </span>
                  <h3 className="sp-display mt-5 text-[17px] leading-snug font-semibold text-ink">
                    {guarantee.title}
                  </h3>
                  <p className="mt-2.5 text-[13.5px] leading-relaxed text-ink/68">
                    {guarantee.text}
                  </p>
                </Reveal>
              );
            })}
          </div>
        </section>
      </div>

      {/* ================= THE PRODUCT ================= */}
      <div className="sp-band-deep">
        <section
          id="workspace"
          className={`${SHELL} scroll-mt-24 py-16 sm:py-24`}
          aria-labelledby="dashboard-heading"
        >
          <Reveal className="max-w-xl">
            <span className="sp-eyebrow hue-blue">The workspace</span>
            <RevealText
              id="dashboard-heading"
              text="This is the whole screen."
              className="sp-display mt-4 text-[32px] leading-[1.06] sm:text-[42px]"
            />
            <p className="mt-5 text-[15px] leading-relaxed text-ink/68 sm:text-[16px]">
              Not a mockup — this is the Overview you land on after you connect
              a Page, with the same sidebar, the same four counts and the same
              two panels. Watch an inquiry arrive, wait for you, and clear.
            </p>
          </Reveal>

          <Reveal delay={120} className="mt-10">
            <DashboardDemo />
          </Reveal>
        </section>
      </div>

      {/* ================= ANALYTICS ================= */}
      <section
        className={`${SHELL} py-16 sm:py-24`}
        aria-labelledby="analytics-heading"
      >
        <div className="grid grid-cols-[minmax(0,1fr)] items-center gap-10 lg:grid-cols-[minmax(0,0.9fr)_minmax(0,1.1fr)] lg:gap-14">
          <Reveal>
            <span className="sp-eyebrow hue-teal">Analytics</span>
            <RevealText
              id="analytics-heading"
              text="Analytics is not a step."
              className="sp-display mt-4 text-[30px] leading-[1.08] sm:text-[38px]"
            />
            <p className="mt-5 max-w-md text-[15px] leading-relaxed text-ink/68">
              It is the ledger you open when the day is done — what sold, what
              went quiet, and what people kept asking for and could not get.
            </p>
            <p className="mt-4 max-w-md text-[13.5px] leading-relaxed text-ink/65">
              Plain arithmetic over your own comments, DMs and negotiations. No
              forecast, no model call, and a “sale” means an agreed negotiation
              — which the screen says out loud rather than rounding up.
            </p>
          </Reveal>

          <Reveal delay={120}>
            <div className="sp-card p-6 sm:p-8">
              <p className="text-[10.5px] font-bold tracking-[0.16em] text-ink/55 uppercase">
                This week
              </p>

              <dl className="mt-6 grid grid-cols-2 gap-x-6 gap-y-6">
                {metrics.map((metric, index) => (
                  <div key={metric.label}>
                    <dt className="text-[11.5px] text-ink/60">
                      {metric.label}
                    </dt>
                    <dd className="sp-numeric sp-display mt-1 text-[30px] leading-none font-semibold text-ink sm:text-[34px]">
                      {/* Staggered so the four figures settle in sequence rather
                          than snapping together, which reads as four separate
                          readings arriving rather than one block switching on. */}
                      <CountUp to={metric.value} delay={index * 90} />
                    </dd>
                    <p className="mt-1 text-[11px] leading-snug text-ink/55">
                      {metric.note}
                    </p>
                  </div>
                ))}
              </dl>

              <div className="sp-rule-top mt-7 pt-5">
                <div className="flex items-baseline justify-between gap-3">
                  <p className="text-[11.5px] text-ink/60">
                    Inquiry to agreement
                  </p>
                  <p className="sp-numeric text-[13px] font-semibold text-approve">
                    32%
                  </p>
                </div>
                <div
                  className="mt-2.5 h-2 overflow-hidden rounded-full bg-white/[0.07]"
                  role="img"
                  aria-label="32 percent of inquiries reached an agreed price"
                >
                  <Meter percent={32} />
                </div>
                <p className="mt-2 text-[11px] text-ink/55">
                  Sample figures from a live Page.
                </p>
              </div>
            </div>
          </Reveal>
        </div>
      </section>

      {/* ================= PRICING ================= */}
      <div className="sp-band-cool">
        <section
          id="pricing"
          className={`${SHELL} scroll-mt-24 py-16 sm:py-24`}
          aria-labelledby="pricing-heading"
        >
          <Reveal className="mx-auto max-w-xl text-center">
            <span className="sp-eyebrow hue-amber">Pricing</span>
            <RevealText
              id="pricing-heading"
              text="Free to start. ৳500 to unlock everything."
              className="sp-display mt-4 text-[30px] leading-[1.08] sm:text-[42px]"
            />
            <p className="mt-5 text-[15px] leading-relaxed text-ink/68 sm:text-[16px]">
              Restock and Price Negotiation are Pro-only, not capped — the rest of the co-pilot
              is free to run, metered on the two calls that cost real money.
            </p>
          </Reveal>

          <div className="mt-12 grid grid-cols-[minmax(0,1fr)] gap-6 sm:grid-cols-2 sm:items-start">
            {plans.map((plan, index) => (
              <Reveal key={plan.name} delay={index * 90}>
                <div
                  className={`sp-card relative h-full p-7 sm:p-8 ${
                    plan.highlight ? "sm:-translate-y-2" : ""
                  }`}
                  style={
                    plan.highlight
                      ? {
                          boxShadow:
                            "var(--lift-3), 0 32px 64px -30px color-mix(in srgb, var(--color-taka-ink) 55%, transparent)",
                          borderImage:
                            "linear-gradient(180deg, color-mix(in srgb, var(--color-taka-ink) 55%, transparent), rgba(255,255,255,0.06) 40%) 1",
                        }
                      : undefined
                  }
                >
                  {plan.highlight && (
                    <span className="sp-eyebrow hue-amber absolute -top-3.5 left-1/2 -translate-x-1/2">
                      <Sparkles aria-hidden="true" className="size-3" />
                      Most popular
                    </span>
                  )}

                  <p className="text-[13.5px] font-bold tracking-wide text-ink/70 uppercase">
                    {plan.name}
                  </p>

                  <div className="mt-3 flex items-baseline gap-1.5">
                    <span className="sp-display sp-numeric text-[40px] leading-none font-semibold text-ink sm:text-[46px]">
                      {plan.price}
                    </span>
                    <span className="text-[13px] text-ink/55">{plan.period}</span>
                  </div>

                  <p className="mt-3 text-[13.5px] leading-relaxed text-ink/68">
                    {plan.tagline}
                  </p>

                  <Link
                    href="/register"
                    className={
                      plan.highlight
                        ? "sp-cta group mt-7 inline-flex w-full items-center justify-center gap-2 rounded-xl px-6 py-3 text-[14px] font-semibold text-canvas motion-safe:hover:-translate-y-0.5"
                        : "sp-cta-ghost group mt-7 inline-flex w-full items-center justify-center gap-2 rounded-xl px-6 py-3 text-[14px] font-semibold text-ink motion-safe:hover:-translate-y-0.5"
                    }
                  >
                    {plan.cta}
                    <ArrowRight
                      aria-hidden="true"
                      className="size-3.5 transition-transform motion-safe:group-hover:translate-x-0.5"
                    />
                  </Link>

                  <ul className="sp-rule-top mt-7 flex list-none flex-col gap-3 pt-6">
                    {plan.features.map((feature) => (
                      <li
                        key={feature.text}
                        className={`flex items-start gap-2.5 text-[13.5px] leading-snug ${
                          feature.included ? "text-ink/80" : "text-ink/40"
                        }`}
                      >
                        {feature.included ? (
                          <Check
                            aria-hidden="true"
                            className="mt-0.5 size-4 shrink-0 text-approve"
                          />
                        ) : (
                          <Lock
                            aria-hidden="true"
                            className="mt-0.5 size-4 shrink-0 text-ink/30"
                          />
                        )}
                        {feature.text}
                      </li>
                    ))}
                  </ul>
                </div>
              </Reveal>
            ))}
          </div>

          <p className="mt-8 text-center text-[12px] text-ink/55">
            No card to start free. Prices in Bangladeshi Taka.
          </p>
        </section>
      </div>

      {/* ================= FAQ ================= */}
      <div className="sp-band-cool">
        <section
          className={`${SHELL} py-16 sm:py-24`}
          aria-labelledby="faq-heading"
        >
          <div className="grid grid-cols-[minmax(0,1fr)] gap-12 lg:grid-cols-[minmax(0,300px)_minmax(0,1fr)] lg:gap-16">
            <Reveal className="lg:sticky lg:top-28 lg:self-start">
              <span className="sp-eyebrow hue-sky">Straight answers</span>
              <RevealText
                id="faq-heading"
                text="Before you connect a Page."
                className="sp-display mt-4 text-[30px] leading-[1.08] sm:text-[38px]"
              />
              <p className="mt-5 max-w-sm text-[14.5px] leading-relaxed text-ink/68">
                The three things worth knowing up front — including the one
                place the co-pilot can act without you, and what is not built
                yet.
              </p>
            </Reveal>

            <div className="flex flex-col gap-3">
              {faqs.map((faq, index) => (
                <Reveal key={faq.q} delay={index * 50}>
                  <details className="sp-card group transition-shadow duration-300 open:shadow-[var(--lift-3)]">
                    <summary className="flex cursor-pointer list-none items-center justify-between gap-6 p-5 text-[15.5px] font-semibold text-ink transition group-open:text-primary-lift hover:text-primary-lift [&::-webkit-details-marker]:hidden">
                      {faq.q}
                      {/* The chevron sits in a well of its own so the row has a
                          visible target rather than a 16px glyph at the edge. */}
                      <span
                        aria-hidden="true"
                        className="grid size-8 shrink-0 place-items-center rounded-full border border-rule bg-canvas/50 text-ink/65 transition-all duration-300 group-hover:border-primary/40 group-hover:text-primary-lift group-open:rotate-180 group-open:border-primary/40 group-open:text-primary-lift"
                      >
                        <ChevronDown className="size-4" />
                      </span>
                    </summary>
                    <p className="px-5 pb-5 text-[14px] leading-relaxed text-ink/68">
                      {faq.a}
                    </p>
                  </details>
                </Reveal>
              ))}
            </div>
          </div>
        </section>
      </div>

      {/* ================= FINAL CTA ================= */}
      <section className={`${SHELL} pb-20 sm:pb-28`}>
        <Reveal>
          <div className="sp-pitch overflow-hidden rounded-3xl px-8 py-14 text-center sm:px-14 sm:py-20">
            <span
              aria-hidden="true"
              className="pointer-events-none absolute inset-0 opacity-80"
              style={{
                background:
                  "radial-gradient(32rem 20rem at 16% -14%, rgba(74,155,255,0.4), transparent 62%), radial-gradient(26rem 18rem at 84% 2%, rgba(176,108,242,0.32), transparent 60%), radial-gradient(30rem 20rem at 50% 116%, rgba(37,211,102,0.22), transparent 62%)",
              }}
            />
            <div className="relative">
              <RevealText
                text="Your floor. Your words. Your tap."
                className="sp-display mx-auto max-w-2xl text-[34px] leading-[1.05] sm:text-[48px]"
              />
              <p className="mx-auto mt-5 max-w-md text-[15.5px] leading-relaxed text-ink/70">
                Let SalesPilot handle the repetitive work while you stay in
                control.
              </p>
              <Link
                href="/register"
                className="sp-cta group mt-9 inline-flex items-center gap-2 rounded-xl px-7 py-3.5 text-[14.5px] font-semibold text-canvas motion-safe:hover:-translate-y-0.5"
              >
                Start free
                <ArrowRight
                  aria-hidden="true"
                  className="size-4 transition-transform motion-safe:group-hover:translate-x-0.5"
                />
              </Link>
              <p className="mt-5 text-[12px] text-ink/55">
                No card. Cancel by disconnecting the Page.
              </p>
            </div>
          </div>
        </Reveal>
      </section>

      <footer className="sp-band-foot sp-rule-top">
        <div className={`${SHELL} py-12`}>
          <div className="flex flex-col gap-10 sm:flex-row sm:justify-between">
            <div className="max-w-xs">
              <span className="inline-flex items-center gap-2.5">
                <Logo className="size-5 shrink-0 text-primary" />
                <Wordmark className="sp-display text-[18px] font-semibold whitespace-nowrap" />
              </span>
              <p className="mt-3 text-[12.5px] leading-relaxed text-ink/65">
                Comments, DMs, price negotiation and restock in one place — with
                your approval on every send.
              </p>
            </div>

            <div className="flex gap-14">
              <div>
                <p className="text-[10.5px] font-bold tracking-[0.16em] text-ink/55 uppercase">
                  Product
                </p>
                <div className="mt-4 flex flex-col gap-2.5">
                  <a
                    href="#how"
                    className="text-[13px] text-ink/68 transition hover:text-ink"
                  >
                    How it works
                  </a>
                  <a
                    href="#control"
                    className="text-[13px] text-ink/68 transition hover:text-ink"
                  >
                    Control
                  </a>
                  <a
                    href="#workspace"
                    className="text-[13px] text-ink/68 transition hover:text-ink"
                  >
                    The workspace
                  </a>
                  <a
                    href="#pricing"
                    className="text-[13px] text-ink/68 transition hover:text-ink"
                  >
                    Pricing
                  </a>
                </div>
              </div>

              <div>
                <p className="text-[10.5px] font-bold tracking-[0.16em] text-ink/55 uppercase">
                  Account
                </p>
                <div className="mt-4 flex flex-col gap-2.5">
                  <Link
                    href="/login"
                    className="text-[13px] text-ink/68 transition hover:text-ink"
                  >
                    Log in
                  </Link>
                  <Link
                    href="/register"
                    className="text-[13px] text-ink/68 transition hover:text-ink"
                  >
                    Register
                  </Link>
                </div>
              </div>
            </div>
          </div>

          <div className="mt-12 flex flex-col gap-3 border-t border-rule pt-6 sm:flex-row sm:items-center sm:justify-between">
            <p className="text-[12px] text-ink/60">
              © {new Date().getFullYear()} SalesPilot
            </p>
            <p className="text-[12px] text-ink/60">
              <Link href="/privacy" className="transition hover:text-ink">
                Privacy Policy
              </Link>
              <span className="mx-2.5">·</span>
              <Link href="/terms" className="transition hover:text-ink">
                Terms of Service
              </Link>
            </p>
          </div>
        </div>
      </footer>
    </div>
    //TEst
  );
}
