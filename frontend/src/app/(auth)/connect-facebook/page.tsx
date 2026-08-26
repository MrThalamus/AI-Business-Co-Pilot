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
    <div className="w-full max-w-[34rem]">
      <div className="sp-card p-7 text-center sm:p-9">
        <span
          aria-hidden="true"
          className="hue-blue sp-tile mx-auto grid size-14 place-items-center rounded-2xl"
        >
          <Store className="size-6" strokeWidth={1.7} />
        </span>

        <h1 className="sp-display mt-5 text-[29px] leading-tight font-semibold text-ink sm:text-[33px]">
          Connect your Facebook Page
        </h1>
        <p className="mx-auto mt-3 max-w-md text-[15.5px] leading-relaxed text-ink/70">
          Secure OAuth, handled by Facebook. This is what lets SalesPilot read your comments and
          DMs and put drafts in front of you.
        </p>

        <ul className="mt-6 flex list-none flex-col gap-2.5 text-left">
          {GUARANTEES.map((item) => {
            const Icon = item.icon;

            return (
              <li
                key={item.text}
                className="flex items-start gap-3.5 rounded-xl border border-rule bg-white/[0.03] px-4 py-3.5"
              >
                <span
                  aria-hidden="true"
                  className="hue-green sp-tile grid size-9 shrink-0 place-items-center rounded-lg"
                >
                  <Icon className="size-[18px]" strokeWidth={1.7} />
                </span>
                <span className="text-[13.5px] leading-relaxed text-ink/75">{item.text}</span>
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
          className="sp-cta mt-7 inline-flex w-full items-center justify-center gap-2 rounded-xl px-5 py-3.5 text-[15.5px] font-semibold text-canvas disabled:pointer-events-none disabled:opacity-60 motion-safe:hover:-translate-y-0.5"
        >
          {isConnecting ? 'Redirecting to Facebook…' : 'Continue with Facebook'}
        </button>

        <Link
          href="/overview"
          className="sp-cta-ghost mt-3 inline-flex w-full items-center justify-center rounded-xl px-5 py-3.5 text-[15.5px] font-semibold text-ink motion-safe:hover:-translate-y-0.5"
        >
          Skip for now
        </Link>

        {/* Skipping is genuinely fine, and saying so is what stops it reading as
            the wrong door. Without a Page there is simply nothing to read. */}
        <p className="mt-5 text-[12.5px] leading-relaxed text-ink/70">
          You can connect later from Settings — until you do, there are no comments or DMs for
          SalesPilot to work on.
        </p>
      </div>
    </div>
  );
}
