import Link from 'next/link';
import { Inter, Noto_Sans_Bengali } from 'next/font/google';
import { ArrowLeft } from 'lucide-react';
import { Logo } from '@/components/Logo';
import { Wordmark } from '@/components/Wordmark';

/**
 * Shared chrome for the Privacy Policy and Terms of Service pages — plain and
 * light, like the auth screens, since these are read for their text rather than
 * their design. See `(auth)/layout.tsx` for why the font variables live on this
 * wrapper rather than the root layout.
 */

const inter = Inter({ subsets: ['latin'], variable: '--font-inter', display: 'swap' });
const bengali = Noto_Sans_Bengali({
  subsets: ['bengali'],
  variable: '--font-bengali',
  display: 'swap',
});

export default function LegalLayout({ children }: { children: React.ReactNode }) {
  return (
    <div className={`${inter.variable} ${bengali.variable} flex min-h-screen flex-col bg-canvas`}>
      <header className="flex items-center justify-between gap-4 px-5 py-5 sm:px-8">
        <Link href="/" className="inline-flex items-center gap-2.5">
          <Logo className="size-6 shrink-0 text-primary" />
          <Wordmark className="sp-display text-[21px] leading-snug font-semibold" />
        </Link>

        <Link
          href="/"
          className="inline-flex items-center gap-1.5 rounded-lg px-2.5 py-2 text-[14px] font-medium text-ink/70 transition hover:text-ink"
        >
          <ArrowLeft aria-hidden="true" className="size-4" />
          Back to site
        </Link>
      </header>

      <main className="flex-1 px-5 py-10 sm:px-8 sm:py-14">
        <div className="mx-auto max-w-[42rem]">{children}</div>
      </main>

      <footer className="px-5 py-6 text-center sm:px-8">
        <p className="text-[12.5px] text-ink/60">
          <Link href="/privacy" className="transition hover:text-ink">
            Privacy Policy
          </Link>
          <span className="mx-2.5">·</span>
          <Link href="/terms" className="transition hover:text-ink">
            Terms of Service
          </Link>
        </p>
      </footer>
    </div>
  );
}
