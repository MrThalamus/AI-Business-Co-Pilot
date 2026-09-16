'use client';

import { useQueryClient } from '@tanstack/react-query';
import { useRouter, useSearchParams } from 'next/navigation';
import { useEffect, useState } from 'react';
import { Badge, Card, PageIntro } from '@/components/UI';
import { ApiError } from '@/lib/api/client';
import * as integrationsApi from '@/lib/api/integrations';
import type { FacebookPageOption } from '@/types/api';

const ERROR_MESSAGES: Record<string, string> = {
  denied: 'You declined the Facebook permission request. Nothing was connected.',
  missing_permission: 'Facebook did not grant one of the permissions SalesPilot needs. Try again and approve all requested permissions.',
  exchange_failed: 'Facebook could not confirm the connection. Try again.',
  unavailable: 'Facebook connect is not configured on the server right now.',
  expired: 'This connection attempt expired. Start over.',
};

export default function FacebookConnectCallback() {
  const router = useRouter();
  const queryClient = useQueryClient();
  const searchParams = useSearchParams();
  const fb = searchParams.get('fb');
  const reason = searchParams.get('reason');

  const [pages, setPages] = useState<FacebookPageOption[] | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [connectingId, setConnectingId] = useState<string | null>(null);
  const [connectError, setConnectError] = useState<string | null>(null);

  useEffect(() => {
    if (fb !== 'select') {
      return;
    }

    integrationsApi
      .listPages()
      .then((result) => setPages(result.pages))
      .catch((err) => {
        setLoadError(err instanceof ApiError ? err.message : 'Could not load your Facebook Pages.');
      });
  }, [fb]);

  useEffect(() => {
    if (fb !== 'select' && fb !== 'error') {
      router.replace('/settings');
    }
  }, [fb, router]);

  async function handleSelect(pageId: string) {
    setConnectError(null);
    setConnectingId(pageId);

    try {
      await integrationsApi.connectPage(pageId);
      await queryClient.invalidateQueries({ queryKey: ['facebook-connection'] });
      await queryClient.invalidateQueries({ queryKey: ['facebook-webhook-status'] });
      router.push('/settings');
    } catch (err) {
      setConnectError(err instanceof ApiError ? err.message : 'Could not connect this Page.');
      setConnectingId(null);
    }
  }

  if (fb === 'error') {
    return (
      <div className="content">
        <PageIntro title="Facebook connection" description="Something interrupted the connection." />
        <Card className="card-pad">
          <div className="alert" style={{ color: '#b91c1c' }}>
            {(reason && ERROR_MESSAGES[reason]) ?? 'The Facebook connection could not be completed.'}
          </div>
          <button className="btn btn-primary" style={{ marginTop: 14 }} onClick={() => router.push('/connect-facebook')}>
            Try again
          </button>
        </Card>
      </div>
    );
  }

  if (fb !== 'select') {
    return null;
  }

  return (
    <div className="content">
      <PageIntro title="Choose your Facebook Page" description="Pick the Page SalesPilot should manage. You can change this later." />
      <Card className="card-pad">
        {loadError && <div className="alert" style={{ color: '#b91c1c' }}>{loadError}</div>}
        {connectError && <div className="alert" style={{ color: '#b91c1c', marginTop: 10 }}>{connectError}</div>}

        {!pages && !loadError && <p className="muted">Loading your Pages…</p>}

        {pages && pages.length === 0 && (
          <p className="muted">No Pages found for this Facebook account. Make sure you administer at least one Page.</p>
        )}

        <div className="list" style={{ marginTop: pages?.length ? 10 : 0 }}>
          {pages?.map((page) => (
            <div className="list-row" key={page.id}>
              <div className="list-main">
                <div className="list-title">{page.name}</div>
                <div className="list-text">
                  {page.canPublish ? 'Can publish' : 'Publishing not granted'}
                  {page.alreadyConnectedElsewhere ? ' · Already connected to another SalesPilot business' : ''}
                </div>
              </div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                {page.alreadyConnectedElsewhere && <Badge tone="amber">In use</Badge>}
                <button
                  className="btn btn-primary"
                  disabled={connectingId === page.id || page.alreadyConnectedElsewhere}
                  onClick={() => handleSelect(page.id)}
                >
                  {connectingId === page.id ? 'Connecting…' : 'Connect'}
                </button>
              </div>
            </div>
          ))}
        </div>
      </Card>
    </div>
  );
}
