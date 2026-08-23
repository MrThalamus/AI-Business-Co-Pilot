'use client';

/**
 * The hero's right-hand column: three things sitting in the approval queue, waiting.
 *
 * The hero copy promises that everything is "held until you tap send" and then showed
 * nothing at all — the right half of the first screen was empty. This is that sentence
 * made visible, and it earns the space better than a decorative image would: three
 * different modules are represented, so the breadth claim in the paragraph beside it is
 * demonstrated rather than asserted.
 *
 * Static by design. The negotiation thread further down is the page's one moving demo,
 * and a second animation competing with it in the first screen would split attention.
 */

type Item = {
  icon: React.ComponentType<{ className?: string; strokeWidth?: number }>;
  hue: string;
  title: string;
  detail: string;
};

export function ApprovalQueue({ items }: { items: Item[] }) {
  return (
    <div className="dordam-card dordam-corner p-5 sm:p-6">
      <div className="flex items-center justify-between gap-3">
        <p className="font-body text-[10.5px] font-bold tracking-[0.16em] text-ink/62 uppercase">
          Waiting for you
        </p>
        <span className="dordam-numeric inline-flex items-center gap-1.5 rounded-full border border-rule px-2.5 py-1 font-body text-[10.5px] font-semibold text-ink/70">
          <span className="dordam-pulse size-1.5 rounded-full bg-approve" aria-hidden="true" />
          {items.length}
        </span>
      </div>

      <ul className="mt-5 space-y-2.5">
        {items.map((item) => {
          const Icon = item.icon;

          return (
            <li
              key={item.title}
              className={`${item.hue} flex items-start gap-3 rounded-xl border border-rule/70 bg-canvas/40 p-3.5`}
            >
              <span
                aria-hidden="true"
                className="dordam-tile dordam-corner-sm grid size-9 shrink-0 place-items-center"
              >
                <Icon className="size-[17px]" strokeWidth={1.7} />
              </span>
              <div className="min-w-0">
                <p className="font-body text-[13px] font-semibold text-ink">{item.title}</p>
                <p className="mt-0.5 font-body text-[12px] leading-relaxed text-ink/65">
                  {item.detail}
                </p>
              </div>
            </li>
          );
        })}
      </ul>

      <p className="mt-4 font-body text-[11.5px] leading-relaxed text-ink/62">
        Nothing here goes out until you say so.
      </p>
    </div>
  );
}
