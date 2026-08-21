'use client';

import { useEffect, useRef, useState } from 'react';

/**
 * Fades a block in the first time it crosses into view.
 *
 * Server-rendered markup starts at `data-shown="false"`, so the CSS class is what
 * hides the block and the observer is what releases it. Two escape hatches keep
 * that from stranding anyone with invisible content: `@media (scripting: none)`
 * in globals.css un-hides everything when JavaScript never runs, and the frame
 * callback below does the same on a browser old enough to lack
 * IntersectionObserver. Revealing happens once — re-animating on the way back up
 * turns a page into a slideshow.
 */
export function Reveal({
  children,
  delay = 0,
  as: Tag = 'div',
  className = '',
}: {
  children: React.ReactNode;
  /** Stagger, in ms. Kept under ~250ms total per group — past that it reads as lag. */
  delay?: number;
  as?: 'div' | 'section' | 'li' | 'header' | 'footer';
  className?: string;
}) {
  const ref = useRef<HTMLElement>(null);
  const [shown, setShown] = useState(false);

  useEffect(() => {
    const node = ref.current;

    if (!node) {
      return;
    }

    if (typeof IntersectionObserver === 'undefined') {
      const frame = requestAnimationFrame(() => setShown(true));

      return () => cancelAnimationFrame(frame);
    }

    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            setShown(true);
            observer.disconnect();
          }
        }
      },
      // Fires a little before the block reaches the fold, so it has finished
      // settling by the time it is actually being read.
      { rootMargin: '0px 0px -12% 0px', threshold: 0.05 },
    );

    observer.observe(node);

    return () => observer.disconnect();
  }, []);

  return (
    <Tag
      ref={ref as React.Ref<never>}
      data-shown={shown}
      style={{ '--reveal-delay': `${delay}ms` } as React.CSSProperties}
      className={`dordam-reveal ${className}`}
    >
      {children}
    </Tag>
  );
}
