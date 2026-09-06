'use client';

import { useCallback, useEffect, useRef, useState } from 'react';

/**
 * The three motion primitives every animated block on the landing page is built
 * from. They exist as one module because every demo on that page needs the same
 * three answers before it may move: does this visitor want motion, is the block
 * actually on screen, and where in its script is it.
 *
 * Nothing here schedules work for a demo nobody is looking at — a scrolled-past
 * loop still ticking is battery spent on an animation with no audience, and half
 * a dozen of them at once is what turns a landing page into a laptop fan.
 */

/**
 * Tracks `prefers-reduced-motion`, live.
 *
 * Read on a frame rather than during the effect body: setting state synchronously
 * in an effect cascades an extra render, and the value has to come from the client
 * anyway, so the server render always starts at `false`. Every caller treats
 * `true` as "show the finished state immediately", never as "play it slower" — a
 * slow animation is still an animation.
 */
export function useReducedMotion() {
  const [reduced, setReduced] = useState(false);

  useEffect(() => {
    const query = matchMedia('(prefers-reduced-motion: reduce)');
    const sync = () => setReduced(query.matches);

    query.addEventListener('change', sync);
    const frame = requestAnimationFrame(sync);

    return () => {
      cancelAnimationFrame(frame);
      query.removeEventListener('change', sync);
    };
  }, []);

  return reduced;
}

/**
 * Reports whether the referenced element is in the viewport.
 *
 * `once` is the difference between a reveal and a loop: a reveal fires one time
 * and disconnects, because re-animating on the way back up turns a page into a
 * slideshow, while a looping demo needs to know when it has left so it can stop
 * and rewind.
 *
 * A browser with no IntersectionObserver is told "yes, visible" rather than left
 * with a block that never arrives.
 */
export function useInView<T extends HTMLElement>({
  once = true,
  threshold = 0.25,
  rootMargin = '0px 0px -10% 0px',
}: { once?: boolean; threshold?: number; rootMargin?: string } = {}) {
  const ref = useRef<T>(null);
  const [inView, setInView] = useState(false);

  useEffect(() => {
    const node = ref.current;

    if (!node) {
      return;
    }

    if (typeof IntersectionObserver === 'undefined') {
      const frame = requestAnimationFrame(() => setInView(true));

      return () => cancelAnimationFrame(frame);
    }

    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            setInView(true);

            if (once) {
              observer.disconnect();
            }
          } else if (!once) {
            setInView(false);
          }
        }
      },
      { threshold, rootMargin },
    );

    observer.observe(node);

    return () => observer.disconnect();
  }, [once, threshold, rootMargin]);

  return { ref, inView };
}

/**
 * Maps the referenced block's travel through the viewport onto 0 → 1.
 *
 * This is what makes the two scroll-driven sections scroll-driven rather than
 * merely scroll-*triggered*: the reader's own scrolling is the transport, so the
 * animation stays still whenever they do. A sequence that played on its own
 * schedule the moment the section appeared would be a video, and would also be
 * racing whatever else is on screen.
 *
 * `start` and `end` are viewport fractions: empty while the block's top is still
 * below `start`, full once its bottom has risen past `end`. Under reduced motion
 * the caller is handed 1 and no listener is ever attached.
 */
export function useScrollProgress<T extends HTMLElement>({
  start = 0.8,
  end = 0.4,
  disabled = false,
}: { start?: number; end?: number; disabled?: boolean } = {}) {
  const ref = useRef<T>(null);
  const [progress, setProgress] = useState(0);

  useEffect(() => {
    if (disabled) {
      return;
    }

    const node = ref.current;

    if (!node) {
      return;
    }

    let frame = 0;

    const measure = () => {
      frame = 0;

      const rect = node.getBoundingClientRect();
      const from = window.innerHeight * start;
      const span = from - window.innerHeight * end + rect.height;
      const raw = (from - rect.top) / span;

      // Quantised to whole percent. Everything downstream is either a lit/unlit
      // marker or a transform the eye cannot resolve past 1%, so finer resolution
      // would only buy re-renders nobody can see.
      setProgress(Math.min(1, Math.max(0, Math.round(raw * 100) / 100)));
    };

    const onScroll = () => {
      // One measurement per frame at most — getBoundingClientRect in a raw scroll
      // handler forces layout on every event.
      if (!frame) {
        frame = requestAnimationFrame(measure);
      }
    };

    measure();
    window.addEventListener('scroll', onScroll, { passive: true });
    window.addEventListener('resize', onScroll, { passive: true });

    return () => {
      if (frame) {
        cancelAnimationFrame(frame);
      }

      window.removeEventListener('scroll', onScroll);
      window.removeEventListener('resize', onScroll);
    };
  }, [start, end, disabled]);

  return { ref, progress: disabled ? 1 : progress };
}

export type Beat = {
  /** How long this beat holds before the next one, in ms. */
  hold: number;
};

/**
 * Runs a scripted sequence of beats on a loop while the block is being watched,
 * and returns the index of the beat currently playing.
 *
 * Written as durations rather than absolute offsets because a cycle has to be
 * stoppable and resumable anywhere in it — a timeline of fixed times cannot be
 * paused halfway without re-basing every entry after it. One chained timeout
 * rather than a set of parallel ones, so stopping is a single clearTimeout and
 * the cursor is always the truth about where the sequence is.
 *
 * Under reduced motion the sequence is not slowed, it is skipped: the caller is
 * handed the final beat and it stays there.
 */
export function useSequence(
  beats: readonly Beat[],
  { active = true, loop = true, reduced = false }: { active?: boolean; loop?: boolean; reduced?: boolean } = {},
) {
  const [index, setIndex] = useState(0);
  const [tabVisible, setTabVisible] = useState(true);
  // Bumped by jumpTo purely to re-run the engine effect: moving the cursor alone
  // would be ignored by the timeout chain already in flight.
  const [nonce, setNonce] = useState(0);
  const cursor = useRef(0);

  useEffect(() => {
    const sync = () => setTabVisible(document.visibilityState === 'visible');

    document.addEventListener('visibilitychange', sync);

    return () => document.removeEventListener('visibilitychange', sync);
  }, []);

  // Leaving the viewport rewinds, so coming back always opens on the first beat
  // rather than dropping into the middle of a sequence that ran unseen.
  useEffect(() => {
    if (!active) {
      cursor.current = 0;
    }
  }, [active]);

  useEffect(() => {
    if (reduced) {
      const frame = requestAnimationFrame(() => setIndex(beats.length - 1));

      return () => cancelAnimationFrame(frame);
    }

    if (!active || !tabVisible || beats.length === 0) {
      return;
    }

    let timer: ReturnType<typeof setTimeout>;
    let cancelled = false;
    // The moment the current beat is due to end, carried forward across the whole
    // cycle. Each hop is scheduled against this deadline rather than against its
    // own nominal hold, because a timeout only ever fires late: asking for 300ms
    // repeatedly yields a cycle a little longer than the sum of its beats, and by
    // an amount that grows with the number of beats. Two sequences written to the
    // same total then run at measurably different speeds purely because one was
    // cut into more pieces, which is exactly what pulls the character and the
    // board beside it out of step.
    let due = 0;

    const beat = () => {
      if (cancelled) {
        return;
      }

      const at = cursor.current;

      setIndex(at);

      due += beats[at].hold;
      const wait = due - performance.now();

      // Far behind means the page was stalled, not that the beats are slow.
      // Racing through the backlog would replay a chunk of the sequence at once,
      // so the deadline is re-based and normal time resumes from here.
      if (wait < -1000) {
        due = performance.now();
      }

      timer = setTimeout(() => {
        const next = at + 1;

        if (next >= beats.length && !loop) {
          return;
        }

        cursor.current = next % beats.length;
        beat();
      }, Math.max(0, wait));
    };

    // Scheduled rather than called inline, for the same reason as the media query
    // above — and the short lead-in also keeps a resume from snapping.
    timer = setTimeout(() => {
      due = performance.now();
      beat();
    }, 120);

    return () => {
      cancelled = true;
      clearTimeout(timer);
    };
  }, [beats, active, loop, reduced, tabVisible, nonce]);

  /**
   * Drops the sequence onto a given beat and carries on from there.
   *
   * This is what lets a visitor press a demo's approve button and have the demo
   * actually send, rather than watch a control that does nothing — which on a
   * page whose whole argument is "you are the one who taps send" would be a
   * particularly bad thing to ship.
   */
  const jumpTo = useCallback((to: number) => {
    cursor.current = to;
    setIndex(to);
    setNonce((value) => value + 1);
  }, []);

  return { beat: reduced ? beats.length - 1 : index, jumpTo };
}
