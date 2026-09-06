'use client';

import { useInView, useReducedMotion, useSequence } from '@/hooks/useLandingMotion';
import { PILE, accelerate } from './pileClock';

/**
 * A small looping cartoon that sits in the empty space beside the problem heading.
 *
 * Deliberately not a staged panel. The page already spends full-width blocks on this
 * argument twice over (ChaosToOrder, BeforeAfter), so a third full-width telling was
 * repetitive and — at that size — a lot of furniture to say one thing. This is roughly
 * 260px square, drops into the ~640px the heading leaves unused, and reads at a glance:
 * the messages bury someone, then come back as one card they tap.
 *
 * Everything lives in a single SVG so the pills and the figure share one coordinate
 * system and it scales cleanly at any size.
 */

// Entrances overshoot and settle; exits just leave. Using the same curve for both is
// what makes canned UI motion feel mechanical — a thing arriving has weight, a thing
// leaving does not.
const SPRING = 'cubic-bezier(0.34, 1.56, 0.64, 1)';
const EASE_OUT = 'cubic-bezier(0.22, 1, 0.36, 1)';

const PILLS = [
  { w: 62, x: 22, y: 150, tilt: -7 },
  { w: 52, x: 108, y: 158, tilt: 6 },
  { w: 70, x: 16, y: 168, tilt: 4 },
  { w: 48, x: 116, y: 176, tilt: -5 },
  { w: 66, x: 30, y: 186, tilt: -3 },
];

const FIRST = 1;
const BURIED = FIRST + PILLS.length;
const LIFT = BURIED + 1;
const CARD = LIFT + 1;
const REACH = CARD + 1;
const TAP = REACH + 1;
const DONE = TAP + 1;

// Cut from the same clock as the board below: one intro, the pills landing across
// the shared arrival window, the buried hold, then the resolve — which here is
// the lift, the drafted card, the reach, the tap and the night ending. The five
// resolve beats are written out because they are five different moments, but
// together they have to fill exactly the shared resolve phase.
const RESOLVE = [720, 1150, 480, 620] as const;

const SCRIPT = [
  { hold: PILE.intro },
  ...accelerate(PILLS.length, PILE.arrive, 60).map((hold) => ({ hold })),
  { hold: PILE.held },
  ...RESOLVE.map((hold) => ({ hold })),
  { hold: PILE.resolve - RESOLVE.reduce((sum, hold) => sum + hold, 0) },
];

const CAPTIONS = [
  { at: 0, text: 'The questions never stop.', tone: 'text-ink/60' },
  { at: BURIED, text: 'Six of them, every night.', tone: 'text-over' },
  { at: LIFT, text: 'SalesPilot takes them.', tone: 'text-primary' },
  { at: CARD, text: 'Drafted in your voice.', tone: 'text-primary' },
  { at: REACH, text: 'Nothing sends itself.', tone: 'text-primary' },
  { at: DONE, text: 'Sent by you. Night over.', tone: 'text-approve' },
];

export function SellerVignette({ active }: { active?: boolean } = {}) {
  const reduced = useReducedMotion();
  const { ref, inView } = useInView<HTMLDivElement>({ once: false, threshold: 0.4 });
  const controlled = active !== undefined;
  const { beat } = useSequence(SCRIPT, { active: controlled ? active : inView, reduced });

  const buried = beat >= BURIED && beat < LIFT;
  const lifted = beat >= LIFT;
  const carded = beat >= CARD;
  const reaching = beat === REACH;
  const tapping = beat === TAP;
  const done = beat >= DONE;
  const happy = carded || done;

  const caption = [...CAPTIONS].reverse().find((c) => beat >= c.at) ?? CAPTIONS[0];

  // Anticipation, then the strike. The arm pulls back a few degrees past its resting
  // angle before it swings in — without it the tap reads as a teleport.
  const armAngle = tapping ? -112 : reaching ? -74 : carded ? -92 : buried ? 24 : 0;

  return (
    <div ref={ref} className="w-[236px] sm:w-[268px]">
      {/* No panel: the character sits directly on the band. The SVG clips its own
          viewBox, so the pills that fall in from above are still cut off cleanly
          without a wrapper to hide the overflow. */}
      <svg viewBox="0 0 200 210" className="w-full" aria-hidden="true">
          <defs>
            <linearGradient id="spv-skin" x1="0" y1="0" x2="0" y2="1">
              <stop offset="0%" stopColor="var(--color-paper-lift)" />
              <stop offset="100%" stopColor="var(--color-paper)" />
            </linearGradient>
            <linearGradient id="spv-shirt" x1="0" y1="0" x2="0.4" y2="1">
              <stop offset="0%" stopColor="color-mix(in srgb, var(--color-primary) 46%, var(--color-paper-lift))" />
              <stop offset="100%" stopColor="color-mix(in srgb, var(--color-primary) 20%, var(--color-paper-lift))" />
            </linearGradient>
            <linearGradient id="spv-hair" x1="0" y1="0" x2="0.3" y2="1">
              <stop offset="0%" stopColor="color-mix(in srgb, var(--color-ink) 34%, var(--color-rule-strong))" />
              <stop offset="100%" stopColor="var(--color-rule-strong)" />
            </linearGradient>
            <radialGradient id="spv-glow" cx="0.5" cy="0.5" r="0.5">
              <stop offset="0%" stopColor="var(--color-primary)" stopOpacity="0.9" />
              <stop offset="100%" stopColor="var(--color-primary)" stopOpacity="0" />
            </radialGradient>
          </defs>

          {/* Ambient light behind the figure; it swells on the beat help arrives. */}
          <circle
            cx="100" cy="120" r="66" fill="url(#spv-glow)"
            className={lifted && !done ? 'sp-story-glow' : undefined}
            style={{ opacity: lifted && !done ? undefined : 0.1, transition: 'opacity 600ms ease' }}
          />

          <ellipse cx="100" cy="196" rx="42" ry="6" fill="var(--color-primary)" opacity="0.18" />

          <g className={buried ? 'sp-story-jitter' : 'sp-story-lean'}>
            <g className="sp-story-breathe">
              {/* far arm — sleeve then forearm, so it belongs to the shirt */}
              <g
                style={{
                  transform: `rotate(${buried ? -22 : 0}deg)`,
                  transformOrigin: '78px 150px',
                  transition: `transform 520ms ${SPRING}`,
                }}
              >
                <path d="M78 147 C69 158 65 168 65 175" stroke="url(#spv-shirt)" strokeWidth="11" strokeLinecap="round" fill="none" />
                <path d="M72 160 C68 167 66 172 65 175" stroke="var(--color-paper-lift)" strokeWidth="7.5" strokeLinecap="round" fill="none" />
                <circle cx="65" cy="177" r="6.5" fill="url(#spv-skin)" stroke="var(--color-rule-strong)" strokeWidth="1.4" />
              </g>

              {/* near arm — reaches for the card, pulls back, then taps */}
              <g
                style={{
                  transform: `rotate(${armAngle}deg)`,
                  transformOrigin: '122px 150px',
                  transition: `transform ${tapping ? 260 : 520}ms ${tapping ? EASE_OUT : SPRING}`,
                }}
              >
                <path d="M122 147 C131 158 135 168 135 175" stroke="url(#spv-shirt)" strokeWidth="11" strokeLinecap="round" fill="none" />
                <path d="M128 160 C132 167 134 172 135 175" stroke="var(--color-paper-lift)" strokeWidth="7.5" strokeLinecap="round" fill="none" />
                <circle cx="135" cy="177" r="6.5" fill="url(#spv-skin)" stroke="var(--color-rule-strong)" strokeWidth="1.4" />
              </g>

              {/* shirt, with a collar and a shoulder seam so it is not a plain wedge */}
              <path d="M74 192 Q73 146 100 141 Q127 146 126 192 Z" fill="url(#spv-shirt)" stroke="var(--color-primary)" strokeWidth="1.8" strokeOpacity="0.5" />
              <path d="M91 142 L100 153 L109 142" fill="none" stroke="var(--color-primary)" strokeWidth="2" strokeOpacity="0.65" strokeLinecap="round" strokeLinejoin="round" />
              <path d="M83 148 Q80 168 81 190" fill="none" stroke="var(--color-primary)" strokeWidth="1.2" strokeOpacity="0.25" />
              <path d="M117 148 Q120 168 119 190" fill="none" stroke="var(--color-primary)" strokeWidth="1.2" strokeOpacity="0.25" />

              {/* neck */}
              <path d="M92 128 h16 v10 q-8 6 -16 0 Z" fill="url(#spv-skin)" stroke="var(--color-rule-strong)" strokeWidth="1.6" />

              <g className={buried ? 'sp-story-scan' : 'sp-story-sway'}>
                {/* ears */}
                <ellipse cx="69" cy="108" rx="5" ry="7" fill="url(#spv-skin)" stroke="var(--color-rule-strong)" strokeWidth="1.6" />
                <ellipse cx="131" cy="108" rx="5" ry="7" fill="url(#spv-skin)" stroke="var(--color-rule-strong)" strokeWidth="1.6" />

                <ellipse cx="100" cy="105" rx="32" ry="31" fill="url(#spv-skin)" stroke="var(--color-rule-strong)" strokeWidth="2.2" />

                {/* swept fringe rather than a bowl — the silhouette does most of the
                    characterisation at this size */}
                <path d="M68 102c0-19 14-31 32-31s32 12 32 31c-2-8-7-12-14-14-9 7-24 9-36 4-8 2-13 5-14 10Z" fill="url(#spv-hair)" />
                <path d="M118 73c8-2 15 3 15 10-3-5-9-8-15-10Z" fill="url(#spv-hair)" />

                <path d={buried ? 'M84 94 Q89 91 94 97' : 'M84 96 Q89 93 94 96'} stroke="var(--color-ink)" strokeWidth="2.4" strokeLinecap="round" fill="none" opacity="0.6" style={{ transition: 'all 320ms ease' }} />
                <path d={buried ? 'M116 94 Q111 91 106 97' : 'M116 96 Q111 93 106 96'} stroke="var(--color-ink)" strokeWidth="2.4" strokeLinecap="round" fill="none" opacity="0.6" style={{ transition: 'all 320ms ease' }} />

                {/* Open and happy eyes cross-fade rather than swapping, so the change
                    of expression is a movement instead of a cut. */}
                <g style={{ opacity: happy ? 0 : 1, transition: 'opacity 260ms ease' }}>
                  <g className="sp-story-blink">
                    <rect x="86" y="102" width="6.5" height={buried ? 11 : 9} rx="3.2" fill="var(--color-ink)" style={{ transition: 'height 300ms ease' }} />
                    <rect x="107.5" y="102" width="6.5" height={buried ? 11 : 9} rx="3.2" fill="var(--color-ink)" style={{ transition: 'height 300ms ease' }} />
                    {/* catchlights — the cheapest thing that makes eyes look alive */}
                    <circle cx="90.5" cy="104.5" r="1.5" fill="var(--color-paper)" opacity="0.9" />
                    <circle cx="112" cy="104.5" r="1.5" fill="var(--color-paper)" opacity="0.9" />
                  </g>
                </g>
                <g style={{ opacity: happy ? 1 : 0, transition: 'opacity 260ms ease' }}>
                  <path d="M83 109q6.5-8 13 0" stroke="var(--color-ink)" strokeWidth="3" fill="none" strokeLinecap="round" />
                  <path d="M104 109q6.5-8 13 0" stroke="var(--color-ink)" strokeWidth="3" fill="none" strokeLinecap="round" />
                </g>

                <ellipse cx="79" cy="118" rx="6" ry="3.6" fill="var(--color-primary)" opacity="0.42" />
                <ellipse cx="121" cy="118" rx="6" ry="3.6" fill="var(--color-primary)" opacity="0.42" />

                {/* mouth — three states, each fading into the next */}
                <g style={{ opacity: buried ? 1 : 0, transition: 'opacity 240ms ease' }}>
                  <ellipse cx="100" cy="122" rx="5.5" ry="6.5" fill="var(--color-ink)" opacity="0.75" />
                </g>
                <g style={{ opacity: happy ? 1 : 0, transition: 'opacity 240ms ease' }}>
                  <path d="M90 118q10 11 20 0" stroke="var(--color-ink)" strokeWidth="2.8" fill="none" strokeLinecap="round" />
                </g>
                <g style={{ opacity: !buried && !happy ? 1 : 0, transition: 'opacity 240ms ease' }}>
                  <path d="M93 120q7 5 14 0" stroke="var(--color-ink)" strokeWidth="2.8" fill="none" strokeLinecap="round" />
                </g>
              </g>
            </g>
          </g>

          {/* --- the pile ---------------------------------------------------- */}
          {PILLS.map((pill, index) => {
            const landed = beat >= FIRST + index;

            return (
              <g
                key={pill.x + '-' + pill.y}
                style={{
                  transform: lifted
                    ? 'translateY(-52px) scale(0.65)'
                    : landed
                      ? 'translateY(0) scale(1)'
                      : 'translateY(-60px) scale(0.8)',
                  opacity: lifted ? 0 : landed ? 1 : 0,
                  transformOrigin: `${pill.x + pill.w / 2}px ${pill.y}px`,
                  // Landing overshoots and settles; leaving is a clean exit.
                  transition: `transform ${lifted ? 460 : 560}ms ${lifted ? EASE_OUT : SPRING} ${
                    lifted ? index * 55 : 0
                  }ms, opacity 320ms ease ${lifted ? index * 55 : 0}ms`,
                }}
              >
                <g transform={`rotate(${pill.tilt} ${pill.x + pill.w / 2} ${pill.y + 9})`}>
                  <rect x={pill.x} y={pill.y} width={pill.w} height="18" rx="9" fill="var(--color-paper-lift)" stroke="var(--color-rule)" strokeWidth="1.6" />
                  <circle cx={pill.x + 12} cy={pill.y + 9} r="3" fill="var(--color-primary)" opacity="0.75" />
                  <rect x={pill.x + 21} y={pill.y + 7} width={pill.w - 32} height="4" rx="2" fill="var(--color-ink)" opacity="0.3" />
                </g>
              </g>
            );
          })}

          {/* --- what comes back --------------------------------------------- */}
          <g
            style={{
              transform: done
                ? 'translate(34px, -42px) rotate(11deg) scale(0.74)'
                : carded
                  ? 'translateY(0) rotate(0deg) scale(1)'
                  : 'translateY(16px) rotate(-6deg) scale(0.8)',
              opacity: carded && !done ? 1 : 0,
              transformOrigin: '100px 52px',
              transition: `transform ${done ? 620 : 560}ms ${done ? EASE_OUT : SPRING}, opacity 300ms ease`,
            }}
          >
            <rect x="52" y="30" width="96" height="44" rx="13" fill="var(--color-paper-lift)" stroke="var(--color-primary)" strokeWidth="2" strokeOpacity="0.6" />
            <circle cx="70" cy="52" r="10.5" fill="var(--color-primary)" opacity="0.2" />
            <path d="M65 52 l4 4 7-8" stroke="var(--color-primary)" strokeWidth="2.6" fill="none" strokeLinecap="round" strokeLinejoin="round" />
            <rect x="87" y="44" width="46" height="5" rx="2.5" fill="var(--color-ink)" opacity="0.45" />
            <rect x="87" y="55" width="32" height="5" rx="2.5" fill="var(--color-ink)" opacity="0.25" />
          </g>

          {/* the mark, for the one beat where it takes over */}
          <g
            style={{
              opacity: beat === LIFT ? 1 : 0,
              transform: beat === LIFT ? 'scale(1) rotate(0deg)' : 'scale(0.5) rotate(-18deg)',
              transformOrigin: '100px 52px',
              transition: `transform 520ms ${SPRING}, opacity 300ms ease`,
            }}
          >
            <circle cx="100" cy="52" r="18" fill="var(--color-primary)" opacity="0.18" />
            <circle cx="100" cy="46" r="6.5" fill="var(--color-primary)" />
            <rect x="82" y="58" width="36" height="4.5" rx="2.25" fill="var(--color-primary)" />
          </g>
      </svg>

      <p className={`mt-2.5 text-center text-[11.5px] font-medium transition-colors duration-500 ${caption.tone}`}>
        {caption.text}
      </p>

      <p className="sr-only">
        A seller is buried under the same six questions every night. SalesPilot collects them and
        hands back one drafted reply per question, which waits until the seller taps send.
      </p>
    </div>
  );
}
