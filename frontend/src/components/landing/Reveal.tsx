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
  shown,
}: {
  children: React.ReactNode;
  /** Stagger, in ms. Kept under ~250ms total per group — past that it reads as lag. */
  delay?: number;
  as?: 'div' | 'section' | 'li' | 'header' | 'footer' | 'article';
  className?: string;
  id?: string;
  /**
   * Drives the reveal from outside instead of from this block's own position.
   * Pass the same value to two blocks and they move together, which is the only
   * way to sync blocks that sit at different heights — each would otherwise
   * cross its own trigger line at its own moment.
   */
  shown?: boolean;
}) {
  // Fires a little before the block reaches the fold, so it has finished settling
  // by the time it is actually being read.
  const { ref, inView } = useInView<HTMLElement>({ threshold: 0.05, rootMargin: '0px 0px -12% 0px' });
  const controlled = shown !== undefined;

  return (
    <Tag
      id={id}
      // Left unattached when controlled, which also keeps the hook from ever
      // building an observer it would have no use for.
      ref={controlled ? undefined : (ref as React.Ref<never>)}
      data-shown={controlled ? shown : inView}
      style={{ '--reveal-delay': `${delay}ms` } as React.CSSProperties}
      className={`sp-reveal ${className}`}
    >
      {children}
    </Tag>
  );
}
