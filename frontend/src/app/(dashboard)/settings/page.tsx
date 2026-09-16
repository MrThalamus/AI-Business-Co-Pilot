'use client';

import { useMutation, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Badge, Card, PageIntro } from '@/components/UI';
import { LanguageSelect } from '@/components/LanguageSelect';
import { ApiError } from '@/lib/api/client';
import * as authApi from '@/lib/api/auth';
import * as integrationsApi from '@/lib/api/integrations';
import { useAuth } from '@/lib/auth/AuthProvider';
import type { AiLanguage } from '@/types/api';

export default function Settings() {
  const { business, refreshBusiness } = useAuth();
  const [reconnectError, setReconnectError] = useState<string | null>(null);
  const [isReconnecting, setIsReconnecting] = useState(false);
  const [language, setLanguage] = useState<AiLanguage>(business?.preferredLanguage ?? 'banglish');
  const [languageSaved, setLanguageSaved] = useState(false);

  const [dmAutoReplyEnabled, setDmAutoReplyEnabled] = useState(business?.dmAutoReplyEnabled ?? false);
  const [dmAutoReplyThresholdPct, setDmAutoReplyThresholdPct] = useState(
    Math.round((business?.dmAutoReplyConfidenceThreshold ?? 0.95) * 100),
  );
  const [dmAutoReplySaved, setDmAutoReplySaved] = useState(false);

  // Reset the local selection if the business profile itself changes underneath us (e.g. a
  // refresh) — during render, same pattern as elsewhere in this app.
  const [syncedLanguage, setSyncedLanguage] = useState(business?.preferredLanguage);
  if (business && business.preferredLanguage !== syncedLanguage) {
    setSyncedLanguage(business.preferredLanguage);
    setLanguage(business.preferredLanguage);
  }

  const [syncedDmAutoReplyEnabled, setSyncedDmAutoReplyEnabled] = useState(business?.dmAutoReplyEnabled);
  if (business && business.dmAutoReplyEnabled !== syncedDmAutoReplyEnabled) {
    setSyncedDmAutoReplyEnabled(business.dmAutoReplyEnabled);
    setDmAutoReplyEnabled(business.dmAutoReplyEnabled);
    setDmAutoReplyThresholdPct(Math.round(business.dmAutoReplyConfidenceThreshold * 100));
  }

  const connectionQuery = useQuery({
    queryKey: ['facebook-connection'],
    queryFn: integrationsApi.getConnectionStatus,
  });

  const webhookStatusQuery = useQuery({
    queryKey: ['facebook-webhook-status'],
    queryFn: integrationsApi.getWebhookStatus,
    enabled: !!connectionQuery.data?.connected,
  });

  const languageMutation = useMutation({
    mutationFn: () => authApi.updatePreferences({ preferredLanguage: language }),
    onSuccess: async () => {
      setLanguageSaved(true);
      await refreshBusiness();
    },
  });

  const dmAutoReplyMutation = useMutation({
    mutationFn: () => authApi.updateDmAutoReplySettings({
      enabled: dmAutoReplyEnabled,
      confidenceThreshold: dmAutoReplyThresholdPct / 100,
    }),
    onSuccess: async () => {
      setDmAutoReplySaved(true);
      await refreshBusiness();
    },
  });

  const dmAutoReplyDirty = business
    ? dmAutoReplyEnabled !== business.dmAutoReplyEnabled
      || dmAutoReplyThresholdPct !== Math.round(business.dmAutoReplyConfidenceThreshold * 100)
    : false;

  async function handleReconnect() {
    setReconnectError(null);
    setIsReconnecting(true);

    try {
      const { authorizationUrl } = await integrationsApi.getConnectUrl(true);
      window.location.href = authorizationUrl;
    } catch (err) {
      setReconnectError(err instanceof ApiError ? err.message : 'Could not start reconnection.');
      setIsReconnecting(false);
    }
  }

  const connection = connectionQuery.data;

  return (
    <div className="content">
      <PageIntro title="Settings & security" description="Control integrations, AI behavior and the boundaries your co-pilot must respect." />
      <div className="grid-2">
        <Card className="card-pad">
          <h3 className="section-title">Facebook connection</h3>
          <p className="section-sub">OAuth only. Your Facebook password is never shared with the app.</p>

          {connectionQuery.isLoading && <p className="muted" style={{ marginTop: 14 }}>Checking connection…</p>}

          {connection && (
            <div className={`alert ${connection.connected ? 'green' : 'amber'}`} style={{ marginTop: 14 }}>
              {connection.connected
                ? `✓ Connected · ${connection.pageName} Facebook Page${connection.tokenIsValid ? '' : ' (needs reconnect)'}`
                : 'No Facebook Page connected yet.'}
            </div>
          )}

          {reconnectError && <div className="alert" style={{ marginTop: 10, color: '#b91c1c' }}>{reconnectError}</div>}

          <div className="row" style={{ marginTop: 12 }}>
            <span className="muted" style={{ fontSize: 10 }}>Permissions</span>
            <Badge tone="green">Minimum required</Badge>
          </div>

          {connection?.connected && (
            <div className="row" style={{ marginTop: 12 }}>
              <span className="muted" style={{ fontSize: 10 }}>Comments delivery (feed)</span>
              {webhookStatusQuery.isLoading ? (
                <span className="muted" style={{ fontSize: 10 }}>Checking…</span>
              ) : webhookStatusQuery.data?.feedSubscribed ? (
                <Badge tone="green">Subscribed</Badge>
              ) : (
                <Badge tone="red">Not subscribed</Badge>
              )}
            </div>
          )}
          {connection?.connected && webhookStatusQuery.data && !webhookStatusQuery.data.feedSubscribed && (
            <div className="alert" style={{ marginTop: 10, color: '#b91c1c' }}>
              Meta never started delivering comment events for this Page — that&apos;s why new
              comments aren&apos;t showing up on the Comments page. Click &quot;Reconnect Page&quot;
              below to retry the subscription; it uses the same connection you already approved,
              no new permissions needed.
            </div>
          )}

          <button className="btn" style={{ marginTop: 14 }} onClick={handleReconnect} disabled={isReconnecting}>
            {isReconnecting ? 'Redirecting…' : connection?.connected ? 'Reconnect Page' : 'Connect a Page'}
          </button>
        </Card>

        <Card className="card-pad">
          <h3 className="section-title">AI reply style</h3>
          <p className="section-sub">Use a one-time calibration so routine replies sound like you.</p>
          <div className="field" style={{ marginTop: 14 }}>
            <label>Business voice</label>
            <select>
              <option>Friendly · Bangla/Banglish · concise</option>
              <option>Professional · Bangla/Banglish</option>
            </select>
          </div>
          <div className="row" style={{ marginTop: 12 }}>
            <span style={{ fontSize: 10 }}>Learn from past sent messages</span>
            <div className="switch on"><span /></div>
          </div>
          <button className="btn btn-primary" style={{ marginTop: 14 }}>Run calibration</button>
        </Card>

        <Card className="card-pad">
          <h3 className="section-title">AI generation language</h3>
          <p className="section-sub">
            The default register for every AI-generated caption, DM draft, comment reply and
            negotiation message. Marketing, Inbox and Comments can each override this for a single
            generation without changing your default.
          </p>
          <div className="field" style={{ marginTop: 14 }}>
            <label>Default language</label>
            <LanguageSelect
              value={language}
              onChange={(next) => {
                setLanguage(next);
                setLanguageSaved(false);
              }}
              className="btn"
            />
          </div>
          {languageMutation.isError && (
            <div className="alert" style={{ marginTop: 10, color: '#b91c1c' }}>
              {languageMutation.error instanceof ApiError
                ? languageMutation.error.message
                : 'Could not save this preference.'}
            </div>
          )}
          {languageSaved && !languageMutation.isPending && (
            <div className="alert green" style={{ marginTop: 10 }}>Saved.</div>
          )}
          <button
            className="btn btn-primary"
            style={{ marginTop: 14 }}
            onClick={() => languageMutation.mutate()}
            disabled={languageMutation.isPending || language === business?.preferredLanguage}
          >
            {languageMutation.isPending ? 'Saving…' : 'Save language'}
          </button>
        </Card>

        <Card className="card-pad">
          <h3 className="section-title">DM auto-reply</h3>
          <p className="section-sub">
            Let generic, low-risk questions (greetings, hours, shipping, payment methods, listed
            price, availability, general FAQ) send automatically once the AI is confident enough.
            Negotiation, complaints and order-specific messages always wait for you, no matter what.
          </p>

          <div className="row" style={{ marginTop: 14 }}>
            <span style={{ fontSize: 10 }}>Send routine replies automatically</span>
            <button
              type="button"
              aria-pressed={dmAutoReplyEnabled}
              className={`switch ${dmAutoReplyEnabled ? 'on' : ''}`}
              style={{ border: 'none', cursor: 'pointer', padding: 3 }}
              onClick={() => {
                setDmAutoReplyEnabled((prev) => !prev);
                setDmAutoReplySaved(false);
              }}
            >
              <span />
            </button>
          </div>

          <div className="field" style={{ marginTop: 14 }}>
            <label>Minimum confidence to auto-send: {dmAutoReplyThresholdPct}%</label>
            <input
              type="range"
              min={50}
              max={100}
              step={1}
              value={dmAutoReplyThresholdPct}
              onChange={(e) => {
                setDmAutoReplyThresholdPct(Number(e.target.value));
                setDmAutoReplySaved(false);
              }}
            />
          </div>

          <div className="alert amber" style={{ marginTop: 12 }}>
            Start high and watch the auto-sent log for a while before lowering this — a stricter
            bar sends less often but with fewer surprises.
          </div>

          {dmAutoReplyMutation.isError && (
            <div className="alert" style={{ marginTop: 10, color: '#b91c1c' }}>
              {dmAutoReplyMutation.error instanceof ApiError
                ? dmAutoReplyMutation.error.message
                : 'Could not save this setting.'}
            </div>
          )}
          {dmAutoReplySaved && !dmAutoReplyMutation.isPending && (
            <div className="alert green" style={{ marginTop: 10 }}>Saved.</div>
          )}

          <button
            className="btn btn-primary"
            style={{ marginTop: 14 }}
            onClick={() => dmAutoReplyMutation.mutate()}
            disabled={dmAutoReplyMutation.isPending || !dmAutoReplyDirty}
          >
            {dmAutoReplyMutation.isPending ? 'Saving…' : 'Save auto-reply settings'}
          </button>
        </Card>

        <Card className="card-pad">
          <h3 className="section-title">Privacy</h3>
          <p className="section-sub">Only the minimum necessary message and product context is sent to the AI API.</p>
          <div className="list" style={{ marginTop: 10 }}>
            <div className="list-row">
              <div className="list-main">
                <div className="list-title">No NID / OTP collection</div>
                <div className="list-text">Buyer verification details are never required.</div>
              </div>
              <Badge tone="green">Protected</Badge>
            </div>
            <div className="list-row">
              <div className="list-main">
                <div className="list-title">Business data isolation</div>
                <div className="list-text">Every request is scoped to the logged-in business.</div>
              </div>
              <Badge tone="green">Protected</Badge>
            </div>
            <div className="list-row">
              <div className="list-main">
                <div className="list-title">Webhook verification</div>
                <div className="list-text">Incoming events must pass signature verification.</div>
              </div>
              <Badge tone="green">Enabled</Badge>
            </div>
          </div>
        </Card>

        <Card className="card-pad">
          <h3 className="section-title">Financial guardrails</h3>
          <p className="section-sub">Negotiation can never cross a product&apos;s floor without you.</p>
          <div className="alert amber" style={{ marginTop: 14 }}>
            AI may negotiate inside your configured bounds. Anything below the floor is escalated for owner approval.
          </div>
        </Card>
      </div>
    </div>
  );
}
