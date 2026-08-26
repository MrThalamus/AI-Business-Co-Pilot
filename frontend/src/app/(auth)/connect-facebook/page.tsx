'use client';

import Link from 'next/link';
import { useState } from 'react';
import { CircleAlert, Lock, Server, ShieldCheck, Store } from 'lucide-react';
import { ApiError } from '@/lib/api/client';
import * as integrationsApi from '@/lib/api/integrations';

// Three mechanics, not three reassurances — each one is something the codebase
// can be held to, which is the only kind of promise worth making on the screen
// where someone hands over access to their Page.
const GUARANTEES = [
  {
    icon: Lock,
    text: 'Your password stays with Facebook. SalesPilot never sees it.',
  },
  {
    icon: Server,
    text: 'The Page token is encrypted at rest and never sent to the browser.',
  },
  {
    icon: ShieldCheck,
    text: 'Only the permissions the features you enabled actually need.',
  },
];

export default function ConnectFacebook() {
  const [error, setError] = useState<string | null>(null);
  const [isConnecting, setIsConnecting] = useState(false);

  async function handleConnect() {
    setError(null);
    setIsConnecting(true);

    try {
      const { authorizationUrl } = await integrationsApi.getConnectUrl();
      window.location.href = authorizationUrl;
    } catch (err) {
      if (err instanceof ApiError && err.status === 503) {
        setError('Facebook connect is not configured on the server yet. Ask the developer to set Meta:AppId/AppSecret.');
      } else if (err instanceof ApiError && err.status === 409) {
        setError('A Page is already connected. Manage it from Settings instead.');
      } else {
        setError(err instanceof ApiError ? err.message : 'Could not start the Facebook connection.');
      }
      setIsConnecting(false);
    }
  }

  return (
    <div className="w-full max-w-[32rem]">
      <div className="sp-card p-6 text-center sm:p-8">
        <span
          aria-hidden="true"
          className="hue-blue sp-tile mx-auto grid size-12 place-items-center rounded-xl"
        >
          <Store className="size-5" strokeWidth={1.7} />
        </span>

        <h1 className="sp-display mt-5 text-[24px] leading-tight font-semibold text-ink sm:text-[26px]">
          Connect your Facebook Page
        </h1>
        <p className="mx-auto mt-2.5 max-w-sm text-[13.5px] leading-relaxed text-ink/60">
          Secure OAuth, handled by Facebook. This is what lets SalesPilot read your comments and
          DMs and put drafts in front of you.
        </p>

        <ul className="mt-6 flex list-none flex-col gap-2.5 text-left">
          {GUARANTEES.map((item) => {
            const Icon = item.icon;

            return (
              <li
                key={item.text}
                className="flex items-start gap-3 rounded-xl border border-rule bg-white/[0.03] px-3.5 py-3"
              >
                <span
                  aria-hidden="true"
                  className="hue-green sp-tile grid size-8 shrink-0 place-items-center rounded-lg"
                >
                  <Icon className="size-4" strokeWidth={1.7} />
                </span>
                <span className="text-[12.5px] leading-relaxed text-ink/70">{item.text}</span>
              </li>
            );
          })}
        </ul>

        <div aria-live="polite">
          {error ? (
            <p className="sp-notice mt-5 text-left">
              <CircleAlert aria-hidden="true" className="mt-px size-4 shrink-0 text-over" />
              {error}
            </p>
          ) : null}
        </div>

        <button
          type="button"
          onClick={handleConnect}
          disabled={isConnecting}
          className="sp-cta mt-6 inline-flex w-full items-center justify-center gap-2 rounded-xl px-5 py-3 text-[14px] font-semibold text-canvas disabled:pointer-events-none disabled:opacity-60 motion-safe:hover:-translate-y-0.5"
        >
          {isConnecting ? 'Redirecting to Facebook…' : 'Continue with Facebook'}
        </button>

        <Link
          href="/overview"
          className="sp-cta-ghost mt-3 inline-flex w-full items-center justify-center rounded-xl px-5 py-3 text-[14px] font-semibold text-ink motion-safe:hover:-translate-y-0.5"
        >
          Skip for now
        </Link>

        {/* Skipping is genuinely fine, and saying so is what stops it reading as
            the wrong door. Without a Page there is simply nothing to read. */}
        <p className="mt-4 text-[11.5px] leading-relaxed text-ink/60">
          You can connect later from Settings — until you do, there are no comments or DMs for
          SalesPilot to work on.
        </p>
      </div>
    </div>
  );
}
