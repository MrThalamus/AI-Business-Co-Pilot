'use client';

import { useEffect, useRef } from 'react';

const prefersReducedMotion = () =>
  typeof matchMedia === 'function' && matchMedia('(prefers-reduced-motion: reduce)').matches;

/**
 * Watches `ref` and calls `onEnter` once, the first time the element is at least half
 * visible. Every chart below shares this instead of animating on mount, so a chart below
 * the fold draws in when it's actually seen rather than while scrolled past it — the same
 * rule CountUp and Meter already follow on the landing and Overview pages.
 *
 * Takes the ref as a parameter rather than creating and returning one: a hook that both
 * creates a ref and hands the caller a closure over that same ref, before the ref binding
 * exists, is flagged by this project's stricter hooks lint as reading a variable before
 * its declaration is complete. Callers own the ref; this only watches it.
 */
function useRevealOnce<T extends Element>(ref: React.RefObject<T | null>, onEnter: () => void) {
  useEffect(() => {
    const node = ref.current;

    if (!node || typeof IntersectionObserver === 'undefined' || prefersReducedMotion()) {
      onEnter();
      return;
    }

    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            observer.disconnect();
            onEnter();
          }
        }
      },
      { threshold: 0.4 },
    );

    observer.observe(node);
    return () => observer.disconnect();
    // eslint-disable-next-line react-hooks/exhaustive-deps -- onEnter is a fresh closure per render by design; only mount/unmount should (re)wire the observer.
  }, [ref]);
}

export type ArcSegment = { value: number; hue: string; label: string };

type LaidOutSegment = ArcSegment & { rotation: number; arcLength: number; targetOffset: number };

/**
 * Segments in drawing order, each carrying the values its `<circle>` needs: how far around
 * the ring it starts (`rotation`), how long its arc is, and the dashoffset that reveals
 * exactly that arc. Built as one pass with a running total folded through `reduce` — not a
 * mutable variable reassigned across a `.map()` — because the segments returned from that
 * `.map()` close over whatever produced their `rotation`, and this project's hooks lint
 * treats a variable mutated behind a render-time closure as unsafe to rely on.
 */
function layoutSegments(segments: ArcSegment[], sweep: number, circumference: number): LaidOutSegment[] {
  const total = segments.reduce((sum, s) => sum + s.value, 0);

  return segments.reduce<{ rows: LaidOutSegment[]; cursor: number }>(
    (acc, segment) => {
      const share = total > 0 ? segment.value / total : 0;
      const segmentSweepDeg = sweep * share;
      const arcLength = (circumference * segmentSweepDeg) / 360;
      const row: LaidOutSegment = {
        ...segment,
        rotation: acc.cursor,
        arcLength,
        targetOffset: circumference - arcLength,
      };

      return { rows: [...acc.rows, row], cursor: acc.cursor + segmentSweepDeg };
    },
    { rows: [], cursor: 0 },
  ).rows;
}

/**
 * A ring built from real proportions, never a decorative shape: `value` on each segment is
 * an actual count, and segments are drawn to scale against their sum — a 70/30 split reads
 * as 70/30, not "roughly more."
 *
 * `sweep` controls how much of the circle the whole chart uses — 360 for a full donut, 180
 * for a gauge swept along the top half. Both are the same technique: each segment is a full
 * circle stroked with a dasharray equal to its own share of the sweep, rotated into position,
 * then drawn in by animating stroke-dashoffset from "nothing shown" to its resting value.
 * Under reduced motion every segment renders at its final length with no transition at all.
 */
export function Donut({
  segments,
  size = 132,
  strokeWidth = 16,
  sweep = 360,
  centerLabel,
  centerValue,
}: {
  segments: ArcSegment[];
  size?: number;
  strokeWidth?: number;
  /** Degrees of the ring the chart draws across — 360 for a donut, 180 for a gauge. */
  sweep?: number;
  centerLabel?: string;
  centerValue?: React.ReactNode;
}) {
  const radius = (size - strokeWidth) / 2;
  const circumference = 2 * Math.PI * radius;
  const laidOut = layoutSegments(segments, sweep, circumference);
  const svgRef = useRef<SVGSVGElement>(null);

  useRevealOnce(svgRef, () => {
    const svg = svgRef.current;
    if (!svg) return;
    svg.querySelectorAll<SVGCircleElement>('[data-arc]').forEach((circle) => {
      circle.style.strokeDashoffset = circle.dataset.targetOffset ?? '0';
    });
  });

  // -90deg (plus the sweep's own centring for a partial gauge) so the ring opens at 12
  // o'clock for a full donut, or across the top for a half gauge, rather than at 3 o'clock —
  // SVG circles otherwise start their path there.
  const baseRotation = -90 - (360 - sweep) / 2;

  return (
    <div style={{ position: 'relative', width: size, height: size }}>
      <svg ref={svgRef} width={size} height={size} viewBox={`0 0 ${size} ${size}`}>
        {/* The unfilled track, so a segment covering a small share still reads as part of a
            whole ring rather than a stray arc floating in empty space. */}
        <circle
          cx={size / 2}
          cy={size / 2}
          r={radius}
          fill="none"
          stroke="var(--color-rule)"
          strokeWidth={strokeWidth}
          strokeDasharray={`${(circumference * sweep) / 360} ${circumference}`}
          transform={`rotate(${baseRotation} ${size / 2} ${size / 2})`}
        />
        {laidOut.map((segment, index) => (
          <circle
            key={index}
            data-arc
            data-target-offset={segment.targetOffset}
            cx={size / 2}
            cy={size / 2}
            r={radius}
            fill="none"
            stroke={segment.hue}
            strokeWidth={strokeWidth}
            strokeLinecap="round"
            strokeDasharray={circumference}
            strokeDashoffset={circumference}
            transform={`rotate(${baseRotation + segment.rotation} ${size / 2} ${size / 2})`}
            style={{ transition: 'stroke-dashoffset 1.1s cubic-bezier(0.16, 1, 0.3, 1)', transitionDelay: `${index * 120}ms` }}
          />
        ))}
      </svg>
      {(centerLabel || centerValue) && (
        <div
          style={{
            position: 'absolute',
            inset: 0,
            display: 'flex',
            flexDirection: 'column',
            alignItems: 'center',
            justifyContent: sweep >= 360 ? 'center' : 'flex-end',
            paddingBottom: sweep >= 360 ? 0 : strokeWidth / 2,
            pointerEvents: 'none',
          }}
        >
          {centerValue}
          {centerLabel && <span style={{ fontSize: 10, color: 'var(--color-ink)', opacity: 0.55, marginTop: 2 }}>{centerLabel}</span>}
        </div>
      )}
    </div>
  );
}

/**
 * One labelled row, one bar, scaled against the largest value in its group — so five products
 * compared side by side read as a comparison (tallest bar is always full width) rather than
 * five independent percentages that all happen to be small.
 */
export function BarRow({
  label,
  value,
  displayValue,
  max,
  hue,
  delay = 0,
}: {
  label: string;
  value: number;
  displayValue: React.ReactNode;
  max: number;
  hue: string;
  delay?: number;
}) {
  const rowRef = useRef<HTMLDivElement>(null);

  useRevealOnce(rowRef, () => {
    const bar = rowRef.current?.querySelector<HTMLDivElement>('[data-fill]');
    if (bar) bar.style.width = `${max > 0 ? Math.max((value / max) * 100, 3) : 0}%`;
  });

  return (
    <div ref={rowRef}>
      <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 11, marginBottom: 4 }}>
        <span style={{ fontWeight: 600, color: 'var(--color-ink)' }}>{label}</span>
        <span className="sp-numeric" style={{ color: 'var(--color-ink)', opacity: 0.65 }}>
          {displayValue}
        </span>
      </div>
      <div style={{ height: 8, borderRadius: 999, background: 'var(--color-rule)', overflow: 'hidden' }}>
        <div
          data-fill
          style={{
            height: '100%',
            width: 0,
            borderRadius: 999,
            background: hue,
            transition: 'width 0.9s cubic-bezier(0.16, 1, 0.3, 1)',
            transitionDelay: `${delay}ms`,
          }}
        />
      </div>
    </div>
  );
}
