import Link from 'next/link';
import { Inter, Noto_Sans_Bengali } from 'next/font/google';
import { ArrowLeft } from 'lucide-react';
import { Logo } from '@/components/Logo';
import { Wordmark } from '@/components/Wordmark';

/**
 * The ground the sign-in, register and connect screens stand on.
 *
 * Light, because the signed-in app past these screens is light: this is the one
 * place the ground changes, at the point where marketing ends and the product
 * begins, rather than a dark detour in the middle of signing up. The palette is
 * still the landing's — Facebook blue, WhatsApp green, Instagram magenta — just
 * at the values those brands need on white. See `.sp-auth` in globals.css.
 *
 * The fonts are declared here rather than in the root layout for the same reason
 * they are on the landing page: `--font-inter` has to be defined on the element
 * the next/font class is attached to, and `.sp-auth` resolves the stack off it.
 */

const inter = Inter({ subsets: ['latin'], variable: '--font-inter', display: 'swap' });
const bengali = Noto_Sans_Bengali({
  subsets: ['bengali'],
  variable: '--font-bengali',
  display: 'swap',
});

export default function AuthLayout({ children }: { children: React.ReactNode }) {
  return (
    <div className={`${inter.variable} ${bengali.variable} sp-auth flex min-h-screen flex-col`}>
      {/* The way back out. A signup screen with no exit is a trap, and the mark
          doubles as the only branding these pages need above the card. */}
      <header className="flex items-center justify-between gap-4 px-5 py-5 sm:px-8">
        <Link href="/" className="inline-flex items-center gap-2.5">
          <Logo className="size-5 shrink-0 text-primary" />
          <Wordmark className="sp-display text-[18px] leading-snug font-semibold" />
        </Link>

        <Link
          href="/"
          className="inline-flex items-center gap-1.5 rounded-lg px-2.5 py-2 text-[13px] font-medium text-ink/60 transition hover:text-ink"
        >
          <ArrowLeft aria-hidden="true" className="size-3.5" />
          Back to site
        </Link>
      </header>

      <main className="flex flex-1 items-center justify-center px-5 py-8 sm:px-8 sm:py-12">
        {children}
      </main>

      <footer className="px-5 py-6 text-center sm:px-8">
        <p className="text-[11.5px] text-ink/60">
          Your Page token is encrypted at rest and never sent to the browser.
        </p>
      </footer>
    </div>
  );
}
