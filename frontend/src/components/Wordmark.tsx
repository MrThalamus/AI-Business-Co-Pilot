/**
 * The product name, carrying the three channels it runs on.
 *
 * Facebook blue into Instagram magenta into WhatsApp green, left to right — the
 * same three brands the whole palette is derived from, so the name states the
 * colour code rather than sitting outside it.
 *
 * The stops are tokens rather than literals because the word appears on both a
 * near-black ground and a white one, and a green that reads at 10:1 on the
 * landing page reads at 1.8:1 on a white card. `.sp-wordmark` in globals.css
 * holds a light set by default and a lifted set inside `.sp-landing`.
 *
 * Size, weight and tracking are deliberately not set here: this is a piece of
 * text that appears at 13px in a demo sidebar and 20px in the nav, and it should
 * inherit both from whatever is around it.
 */
export function Wordmark({ className = '' }: { className?: string }) {
  return <span className={`sp-wordmark ${className}`}>SalesPilot</span>;
}
