'use client';

import { Fragment, useCallback, useEffect, useMemo, useState } from 'react';
import { useInView } from '@/hooks/useLandingMotion';

/**
 * A heading whose lines rise out from behind their own baseline, one after the next.
 *
 * The distinction this draws is against `Reveal`, which fades a whole block at once.
 * A heading that arrives line by line reads as typeset; a heading that fades in as a
 * slab reads as a page that has not finished loading. Body copy and cards keep the
 * plain fade — if everything got the treatment it would stop signalling anything.
 *
 * Lines are measured, not guessed, because where a heading wraps depends on the
 * viewport, the font that actually loaded, and the user's text size. Every word is
 * given its own clipping box; words that land on the same visual row share a delay,
 * so a row lifts as one piece without the DOM ever being re-grouped into rows.
 *
 * Accessibility: the split spans are hidden and the full string is restated as the
 * heading's `aria-label`, so a screen reader gets one clean sentence rather than a
 * stutter of inline-blocks — and any `aria-labelledby` pointing here still resolves.
 */
export function RevealText({
  text,
  accent,
  as: Tag = 'h2',
  className = '',
  delay = 0,
  id,
}: {
  text: string;
  /** Verbatim substring to render in the gradient face, e.g. "at midnight". */
  accent?: string;
  as?: 'h1' | 'h2' | 'h3' | 'p';
  className?: string;
  /** Offset before the first line lifts, in ms. */
  delay?: number;
  id?: string;
}) {
  const { ref, inView } = useInView<HTMLElement>({ threshold: 0.15, rootMargin: '0px 0px -8% 0px' });
  const [lines, setLines] = useState<number[]>([]);
  const words = useMemo(() => splitWords(text, accent), [text, accent]);

  // Words that share an offsetTop share a row. Rounding absorbs the sub-pixel
  // drift that inline-blocks of differing heights pick up on the same row.
  const measure = useCallback(() => {
    const host = ref.current;
    if (!host) return;
    const words = Array.from(host.querySelectorAll<HTMLElement>('[data-word]'));
    const tops = words.map((w) => Math.round(w.offsetTop / 4));
    const rows = [...new Set(tops)].sort((a, b) => a - b);
    const next = tops.map((t) => rows.indexOf(t));
    setLines((prev) =>
      prev.length === next.length && prev.every((v, i) => v === next[i]) ? prev : next,
    );
  }, [ref]);

  useEffect(() => {
    // Deferred a frame: measuring inside the effect body would both fight layout
    // and trip the synchronous-setState rule.
    const id = requestAnimationFrame(measure);
    const ro = new ResizeObserver(measure);
    if (ref.current) ro.observe(ref.current);
    // Rows move when the real face swaps in for the fallback, so re-measure then.
    document.fonts?.ready.then(measure).catch(() => {});
    return () => {
      cancelAnimationFrame(id);
      ro.disconnect();
    };
  }, [measure, ref]);

  return (
    <Tag
      id={id}
      ref={ref as React.Ref<never>}
      data-shown={inView}
      aria-label={text}
      style={{ '--reveal-delay': `${delay}ms` } as React.CSSProperties}
      className={`sp-lines ${className}`}
    >
      {words.map((word, index) => (
        <Fragment key={index}>
          <span
            data-word=""
            aria-hidden="true"
            className="sp-lines-mask"
            style={{ '--line': lines[index] ?? 0 } as React.CSSProperties}
          >
            <span className="sp-lines-in">
              {word.map((part, partIndex) =>
                part.accent ? (
                  <span key={partIndex} className="sp-grad">
                    {part.text}
                  </span>
                ) : (
                  <Fragment key={partIndex}>{part.text}</Fragment>
                ),
              )}
            </span>
          </span>
          {index < words.length - 1 ? ' ' : null}
        </Fragment>
      ))}
    </Tag>
  );
}

type Part = { text: string; accent: boolean };

/**
 * Splits on whitespace into words, each word a run of parts. Parts exist because the
 * accent rarely lines up with word boundaries — "at midnight." is one word carrying
 * an accented "midnight" and a plain full stop, and splitting on the accent alone
 * would strand that stop as a word of its own with a space in front of it.
 */
function splitWords(text: string, accent?: string): Part[][] {
  const from = accent ? text.indexOf(accent) : -1;
  const to = from >= 0 ? from + accent!.length : -1;
  const isAccent = (i: number) => from >= 0 && i >= from && i < to;

  const words: Part[][] = [];
  let word: Part[] = [];

  for (let i = 0; i < text.length; i += 1) {
    if (/\s/.test(text[i])) {
      if (word.length) words.push(word);
      word = [];
      continue;
    }
    const accented = isAccent(i);
    const last = word[word.length - 1];
    if (last && last.accent === accented) last.text += text[i];
    else word.push({ text: text[i], accent: accented });
  }
  if (word.length) words.push(word);
  return words;
}
