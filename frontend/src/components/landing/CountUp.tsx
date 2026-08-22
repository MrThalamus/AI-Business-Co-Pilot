'use client';

import { useEffect, useRef } from 'react';

/**
 * The analytics card's figures and meter, wound back to zero and run up when the card
 * is scrolled to.
 *
 * Both write straight to the DOM through a ref rather than through state. A counter
 * ticking through state would re-render on every animation frame — around 350 renders
 * per figure for a number nobody can read mid-flight — and none of those renders exist
 * to change anything React needs to know about.
 *
 * The value rendered on the server is the *final* one, and JavaScript winds it back to
 * zero on mount. Rendering a zero and counting up from it would leave the real figure
 * missing entirely if the script never ran; this way the honest number is what the
 * markup contains, and the animation is decoration layered over it.
 */

// Quartic ease-out: most of the distance is covered early and the last stretch settles
// slowly, so it reads as a counter landing on a figure rather than a clock ticking.
const easeOut = (t: number) => 1 - (1 - t) ** 4;

// Each digit is boxed at the width of the widest one — see .dordam-digit in globals.css
// for why the font cannot be trusted to do this itself.
const DIGIT_CLASS = 'dordam-digit';

const prefersReducedMotion = () =>
  typeof matchMedia === 'function' && matchMedia('(prefers-reduced-motion: reduce)').matches;

/**
 * Runs a whole number up from zero. `to` is also rendered as the accessible value, so
 * assistive tech is given the figure once and never the intermediate ticks.
 */
export function CountUp({
  to,
  duration = 1400,
  delay = 0,
  className = '',
}: {
  to: number;
  duration?: number;
  /** Stagger against the other figures in the same group, in ms. */
  delay?: number;
  className?: string;
}) {
  const ref = useRef<HTMLSpanElement>(null);

  useEffect(() => {
    const node = ref.current;

    if (!node || typeof IntersectionObserver === 'undefined' || prefersReducedMotion()) {
      // Leave the server-rendered figure exactly as it is.
      return;
    }

    // Rewrites the digit cells in place, adding or removing one only when the number
    // actually changes length. Reusing the nodes keeps a 60fps counter from churning
    // three elements per frame.
    const paint = (n: number) => {
      const text = String(n);

      while (node.childElementCount < text.length) {
        const cell = document.createElement('span');

        cell.className = DIGIT_CLASS;
        node.appendChild(cell);
      }

      while (node.childElementCount > text.length) {
        node.lastElementChild?.remove();
      }

      for (let i = 0; i < text.length; i += 1) {
        const cell = node.children[i];

        if (cell.textContent !== text[i]) {
          cell.textContent = text[i];
        }
      }
    };

    // Wound back on mount rather than when the observer fires: the card sits well below
    // the fold, so this happens long before anyone can see it. Doing it at intersection
    // would show the real figure snapping to zero in front of the reader.
    paint(0);

    let raf = 0;
    let startedAt = 0;

    const frame = (now: number) => {
      if (!startedAt) {
        startedAt = now;
      }

      const elapsed = now - startedAt - delay;

      if (elapsed < 0) {
        raf = requestAnimationFrame(frame);
        return;
      }

      const t = Math.min(1, elapsed / duration);

      paint(Math.round(easeOut(t) * to));

      if (t < 1) {
        raf = requestAnimationFrame(frame);
      }
    };

    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            observer.disconnect();
            raf = requestAnimationFrame(frame);
          }
        }
      },
      { threshold: 0.5 },
    );

    observer.observe(node);

    return () => {
      observer.disconnect();
      cancelAnimationFrame(raf);
    };
  }, [to, duration, delay]);

  return (
    <>
      <span ref={ref} aria-hidden="true" className={className}>
        {String(to)
          .split('')
          .map((digit, index) => (
            <span key={index} className={DIGIT_CLASS}>
              {digit}
            </span>
          ))}
      </span>
      <span className="sr-only">{to}</span>
    </>
  );
}

/** The ratio bar, drawn out to `percent` on the same trigger as the figures. */
export function Meter({ percent }: { percent: number }) {
  const ref = useRef<HTMLSpanElement>(null);

  useEffect(() => {
    const node = ref.current;

    if (!node || typeof IntersectionObserver === 'undefined' || prefersReducedMotion()) {
      return;
    }

    node.style.width = '0%';

    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            observer.disconnect();
            // Transition is declared in the class list, so setting the width is the
            // whole animation.
            node.style.width = `${percent}%`;
          }
        }
      },
      { threshold: 0.5 },
    );

    observer.observe(node);

    return () => observer.disconnect();
  }, [percent]);

  return (
    <span
      ref={ref}
      style={{ width: `${percent}%` }}
      className="block h-full rounded-full bg-gradient-to-r from-approve-lift to-approve transition-[width] duration-[1500ms] ease-out"
    />
  );
}
