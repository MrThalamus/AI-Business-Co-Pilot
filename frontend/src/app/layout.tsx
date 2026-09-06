import type { Metadata } from 'next';
import { AppProviders } from '@/components/providers/AppProviders';
import './globals.css';

export const metadata: Metadata = {
  title: 'SalesPilot | AI Business Operations',
  description: 'AI operations co-pilot for small online sellers in Bangladesh.',
};

export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return (
    <html lang="en">
      {/* Browser extensions stamp attributes onto <body> before React hydrates —
          ColorZilla's cz-shortcut-listen is the one that shows up here — and React
          reports that as a hydration mismatch the app cannot do anything about.
          suppressHydrationWarning on this element silences exactly that: it applies
          to this node's own attributes and text, one level deep, so a real mismatch
          anywhere inside the app is still reported. */}
      <body suppressHydrationWarning>
        <AppProviders>{children}</AppProviders>
      </body>
    </html>
  );
}
