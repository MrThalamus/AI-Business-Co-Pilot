'use client';

import Link from 'next/link';
import { Fraunces, IBM_Plex_Sans, Noto_Sans_Bengali } from 'next/font/google';
import { useRouter } from 'next/navigation';
import { useEffect } from 'react';
import { Logo } from '@/components/Logo';
import { NegotiationThread } from '@/components/landing/NegotiationThread';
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

export default function LandingPage() {
  const router = useRouter();

  // Already signed in? Skip the pitch and go straight to the right place.
  useEffect(() => {
    const stored = readStoredAuth();

    if (stored) {
      router.replace(stored.business.role === 'Admin' ? '/admin' : '/overview');
    }
  }, [router]);

  return (
    <div
      className={`${display.variable} ${body.variable} ${bengali.variable} dordam-landing min-h-screen`}
    >
      <nav className="mx-auto flex max-w-5xl items-center justify-between px-5 py-6 sm:px-8">
        <span className="inline-flex items-center gap-2.5">
          <Logo className="size-5 shrink-0 text-ink" />
          <span className="font-display text-[20px] font-semibold tracking-tight text-ink">
            Dordam
          </span>
        </span>
        <div className="flex items-center gap-5">
          <Link
            href="/login"
            className="font-body text-[13px] font-medium text-ink/70 transition hover:text-ink"
          >
            Log in
          </Link>
          <Link
            href="/register"
            className="rounded-lg bg-ink px-4 py-2 font-body text-[13px] font-semibold text-paper transition hover:bg-ink/90"
          >
            Start free
          </Link>
        </div>
      </nav>

      <header className="mx-auto max-w-5xl px-5 pt-10 pb-4 sm:px-8 sm:pt-16">
        <h1 className="max-w-2xl font-display text-[34px] leading-[1.1] font-semibold tracking-tight text-ink sm:text-[48px]">
          They will always ask for last price.
        </h1>
        <p className="mt-5 max-w-xl font-body text-[15px] leading-relaxed text-ink/70 sm:text-[17px]">
          Dordam drafts the reply, holds the floor you set, and waits for your tap. No message
          reaches a customer until you send it.
        </p>

        <div className="mt-7 flex flex-wrap items-center gap-3">
          <Link
            href="/register"
            className="rounded-lg bg-approve px-5 py-3 font-body text-[14px] font-semibold text-white transition hover:bg-approve/90"
          >
            Start free
          </Link>
          <Link
            href="/login"
            className="rounded-lg border border-rule px-5 py-3 font-body text-[14px] font-semibold text-ink transition hover:border-ink/30"
          >
            I have an account
          </Link>
        </div>
        <p className="mt-4 font-body text-[12px] text-ink/45">
          No card. Connect your Facebook Page in a couple of clicks.
        </p>
      </header>

      {/* The thesis is the mechanic, so it sits directly under the headline rather than
          as a screenshot beside it. */}
      <section className="mx-auto max-w-5xl px-5 pt-8 pb-4 sm:px-8" aria-label="How a negotiation works">
        <NegotiationThread />
        <p className="mt-4 max-w-xl font-body text-[13px] leading-relaxed text-ink/55">
          <span className="font-bangla text-ink/80">দরদাম</span> is the haggle itself — the back and
          forth over price. It is the part of the day that eats the most time, so it is the part the
          co-pilot is built around.
        </p>
      </section>

      <section className="mx-auto max-w-5xl px-5 py-16 sm:px-8 sm:py-24">
        <h2 className="max-w-lg font-display text-[26px] leading-tight font-semibold tracking-tight text-ink sm:text-[32px]">
          One day, one thread.
        </h2>

        <ol className="mt-9 max-w-2xl list-none border-l border-rule pl-6">
          {day.map((step) => (
            <li key={step.lead} className="relative pb-8 last:pb-0">
              <span
                aria-hidden="true"
                className="absolute top-[7px] -left-[25px] size-2 rounded-full bg-approve"
              />
              <p className="font-body text-[15px] font-semibold text-ink">{step.lead}</p>
              <p className="mt-1.5 font-body text-[14px] leading-relaxed text-ink/65">{step.text}</p>
            </li>
          ))}
        </ol>

        <p className="mt-7 max-w-2xl border-l border-rule pl-6 font-body text-[14px] text-ink/45">
          Then you post the next thing, and it starts again.
        </p>
      </section>

      {/* Analytics is the one module that is not a step in the loop, so it is not drawn
          as one. */}
      <section className="mx-auto max-w-5xl px-5 pb-16 sm:px-8 sm:pb-24">
        <div className="max-w-2xl border-t border-rule pt-8">
          <h2 className="font-display text-[22px] font-semibold tracking-tight text-ink sm:text-[26px]">
            Analytics is not a step.
          </h2>
          <p className="mt-3 font-body text-[14px] leading-relaxed text-ink/65">
            It is the ledger you open when the day is done — what sold, what went quiet, and what
            people kept asking for and could not get.
          </p>
        </div>
      </section>

      <section className="mx-auto max-w-5xl px-5 pb-16 sm:px-8 sm:pb-24">
        <div className="max-w-2xl border-t border-rule pt-8">
          <h2 className="font-display text-[22px] font-semibold tracking-tight text-ink sm:text-[26px]">
            Built with a real shop.
          </h2>
          <p className="mt-3 font-body text-[14px] leading-relaxed text-ink/65">
            TechMart is the demo client — an actual business, not a logo on a wall.
          </p>
        </div>
      </section>

      <section className="mx-auto max-w-5xl px-5 pb-20 sm:px-8 sm:pb-28">
        <div className="border-t border-rule pt-10">
          <h2 className="max-w-lg font-display text-[26px] leading-tight font-semibold tracking-tight text-ink sm:text-[32px]">
            Your floor. Your words. Your tap.
          </h2>
          <p className="mt-4 max-w-lg font-body text-[15px] leading-relaxed text-ink/65">
            Connect your Page and the drafts start appearing. Send the ones you like.
          </p>
          <Link
            href="/register"
            className="mt-7 inline-flex rounded-lg bg-approve px-5 py-3 font-body text-[14px] font-semibold text-white transition hover:bg-approve/90"
          >
            Start free
          </Link>
        </div>
      </section>

      <footer className="mx-auto flex max-w-5xl flex-wrap items-center justify-between gap-4 border-t border-rule px-5 py-7 sm:px-8">
        <span className="font-body text-[12px] text-ink/45">
          © {new Date().getFullYear()} Dordam
        </span>
        <div className="flex gap-5">
          <Link href="/login" className="font-body text-[12px] text-ink/45 transition hover:text-ink">
            Log in
          </Link>
          <Link
            href="/register"
            className="font-body text-[12px] text-ink/45 transition hover:text-ink"
          >
            Register
          </Link>
        </div>
      </footer>
    </div>
  );
}
