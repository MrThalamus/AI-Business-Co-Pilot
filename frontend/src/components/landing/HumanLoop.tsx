'use client';

import { BadgeCheck, PenLine, Send, ShieldCheck, Sparkles } from 'lucide-react';
import { Pipeline, type PipelineStep } from '@/components/landing/Pipeline';
import { useInView, useReducedMotion, useSequence } from '@/hooks/useLandingMotion';

/**
 * "An assistant, not an autopilot," drawn as the path a reply actually takes.
 *
 * The fourth node is bigger than the others and it is the only one ringed in
 * green, because the section is not claiming that a human is involved somewhere
 * — it is claiming the human is the gate. A five-node diagram with five equal
 * nodes would say the opposite while using the same words.
 *
 * The charge runs once when the section arrives and then stops on the last node.
 * Looping it would make the send happen over and over on its own, which is
 * exactly the behaviour the section exists to deny.
 */

const STEPS: PipelineStep[] = [
  { icon: Sparkles, label: 'AI understands', note: 'intent, product, history', hue: 'hue-blue' },
  { icon: PenLine, label: 'AI drafts', note: 'in your calibrated voice', hue: 'hue-violet' },
  { icon: ShieldCheck, label: 'Rules validate', note: 'floor and discount, in code', hue: 'hue-amber' },
  { icon: BadgeCheck, label: 'You review', note: 'nothing moves without this', hue: 'hue-green', emphasis: true },
  { icon: Send, label: 'You send', note: 'your words, your tap', hue: 'hue-green' },
];

// One beat per node plus a lead-in, then a long rest on the finished diagram.
const SCRIPT = [
  { hold: 400 },
  { hold: 700 },
  { hold: 700 },
  { hold: 700 },
  { hold: 900 },
  { hold: 900 },
] as const;

export function HumanLoop() {
  const reduced = useReducedMotion();
  const { ref, inView } = useInView<HTMLDivElement>({ threshold: 0.4 });
  const { beat } = useSequence(SCRIPT, { active: inView, loop: false, reduced });

  return (
    <div ref={ref} className="sp-panel rounded-2xl p-6 sm:p-9">
      <Pipeline
        steps={STEPS}
        active={beat - 1}
        label="A customer message is understood, drafted into a reply in your voice, validated against rules held in code, reviewed by you, and sent by you."
      />

      <p className="sp-rule-top mt-8 pt-6 text-center text-[15px] leading-relaxed text-ink/70 sm:text-[16px]">
        <span className="font-semibold text-ink">AI handles the busywork.</span> You keep control.
      </p>
    </div>
  );
}
