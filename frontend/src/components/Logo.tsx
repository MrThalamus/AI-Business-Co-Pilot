/**
 * The product mark, used everywhere in the app: an offer resting above the price
 * floor, reduced to two shapes.
 *
 * Inline SVG rather than a file in /public — it costs no extra request, stays
 * sharp at any size, and inherits `currentColor`, so the dashboard renders it in
 * ink and the landing page in its own palette with no second asset to keep in
 * sync.
 *
 * The dot keeps a slow hover against the line. The mark reads as an offer held
 * above the floor, so letting it breathe says the offer is live — and it never
 * travels downward, because not crossing the floor is the entire point of it.
 *
 * Decorative by default: every place it appears sits directly beside the brand
 * name in text, so giving it a label as well would just announce the name twice.
 */
export function Logo({ className }: { className?: string }) {
  return (
    <svg viewBox="0 0 24 24" className={className} aria-hidden="true" focusable="false">
      <circle className="sp-logo-dot" cx="12" cy="8" r="3.4" fill="currentColor" />
      <line
        x1="2.5"
        y1="16"
        x2="21.5"
        y2="16"
        stroke="currentColor"
        strokeWidth="1.9"
        strokeLinecap="round"
      />
    </svg>
  );
}
