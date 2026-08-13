import type { Metadata } from 'next';
import './globals.css';

export const metadata: Metadata = {
  title: 'Co-Pilot | AI Business Operations',
  description: 'AI operations co-pilot for small online sellers in Bangladesh.',
};

export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return (
    <html lang="en">
      <body>{children}</body>
    </html>
  );
}
