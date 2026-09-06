'use client';

import { useEffect } from 'react';
import { useReducedMotion } from '@/hooks/useLandingMotion';

/**
 * Publishes the reader's progress through the page as `--sp-scroll` (0 → 1) and
 * carries the warm half of the ambient wash that fades in against it.
 *
 * The page opens cool — blue and violet blooms high on a near-black ground — and
 * warms as the reader descends, so arriving at the closing pitch feels like a
 * different time of day from the hero. It is the same argument the copy makes,
 * made by the room rather than by the words.
 *
 * Deliberately stateless: a `useState` quantised to whole percent would re-render
 * the entire landing tree a hundred times per full scroll to move a background
 * nobody is looking straight at. Writing the custom property to the document
 * element instead keeps the whole effect on the compositor — opacity and
 * transform only, no repaint, no React work per frame.
 */
export function AmbientField() {
  const reduced = useReducedMotion();

  useEffect(() => {
    // Left unset under reduced motion, so both layers resolve to their 0 state —
    // which is exactly how the page looked before any of this existed.
    if (reduced) return;

    const root = document.documentElement;
    let frame = 0;
    let last = -1;

    const measure = () => {
      frame = 0;

      const span = root.scrollHeight - window.innerHeight;
      // Half-percent steps. The field is a soft wash several rem across; finer
      // resolution buys style invalidations the eye cannot resolve.
      const next = span > 0 ? Math.round((window.scrollY / span) * 200) / 200 : 0;

      if (next === last) return;
      last = next;
      root.style.setProperty('--sp-scroll', String(next));
    };

    const onScroll = () => {
      // One write per frame at most.
      if (!frame) frame = requestAnimationFrame(measure);
    };

    measure();
    window.addEventListener('scroll', onScroll, { passive: true });
    window.addEventListener('resize', onScroll, { passive: true });

    return () => {
      if (frame) cancelAnimationFrame(frame);
      window.removeEventListener('scroll', onScroll);
      window.removeEventListener('resize', onScroll);
      // The property lives on the document element, which outlives this page.
      root.style.removeProperty('--sp-scroll');
    };
  }, [reduced]);

  return <div aria-hidden="true" className="sp-ambient" />;
}
