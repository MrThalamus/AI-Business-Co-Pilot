'use client';

import { useInView } from '@/hooks/useLandingMotion';

/**
 * Fades a block in the first time it crosses into view.
 *
 * Server-rendered markup starts at `data-shown="false"`, so the CSS class is what
 * hides the block and the observer is what releases it. Two escape hatches keep
 * that from stranding anyone with invisible content: `@media (scripting: none)`
 * in globals.css un-hides everything when JavaScript never runs, and `useInView`
 * reports "visible" on a browser old enough to lack IntersectionObserver.
 */
export function Reveal({
  children,
  delay = 0,
  as: Tag = 'div',
  className = '',
  id,
}: {
  children: React.ReactNode;
  /** Stagger, in ms. Kept under ~250ms total per group — past that it reads as lag. */
  delay?: number;
  as?: 'div' | 'section' | 'li' | 'header' | 'footer' | 'article';
  className?: string;
  id?: string;
}) {
  // Fires a little before the block reaches the fold, so it has finished settling
  // by the time it is actually being read.
  const { ref, inView } = useInView<HTMLElement>({ threshold: 0.05, rootMargin: '0px 0px -12% 0px' });

  return (
    <Tag
      id={id}
      ref={ref as React.Ref<never>}
      data-shown={inView}
      style={{ '--reveal-delay': `${delay}ms` } as React.CSSProperties}
      className={`sp-reveal ${className}`}
    >
      {children}
    </Tag>
  );
}
