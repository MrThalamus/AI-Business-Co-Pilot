/**
 * The one clock the problem section's two animations are cut from.
 *
 * The character and the board beneath it show the same night from two angles, so
 * they have to pile up and clear together — two loops of different lengths drift
 * apart within seconds and then read as unrelated widgets rather than as one
 * argument. The phases live here, not in either component, so the two cannot be
 * retimed independently by accident.
 *
 *      0 ──── intro ────┐
 *    700 ──── arrive ───┤  cards land in both at once
 *   3700 ──── held ─────┤  the full pile, no movement
 *   5200 ──── resolve ──┤  each clears in its own way
 *  10000 ──── loop
 */
export const PILE = {
  intro: 700,
  arrive: 3000,
  held: 1500,
  resolve: 4800,
} as const;

/**
 * Splits `total` into `count` holds that shorten by `step` each time, summing to
 * exactly `total`.
 *
 * The acceleration is what makes an arriving pile feel like a night closing in
 * rather than a list being printed. Exactness matters more than it looks: the
 * two sequences only stay in phase if both cycles are the same length, so the
 * rounding error is absorbed by the last hold instead of being left to
 * accumulate a frame of drift on every loop.
 */
export function accelerate(count: number, total: number, step: number): number[] {
  const base = (total + (step * count * (count - 1)) / 2) / count;
  const holds = Array.from({ length: count }, (_, i) => Math.round(base - i * step));
  holds[count - 1] += total - holds.reduce((sum, hold) => sum + hold, 0);
  return holds;
}
