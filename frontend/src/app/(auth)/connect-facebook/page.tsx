'use client';

import Link from 'next/link';
import { useState } from 'react';
import { ApiError } from '@/lib/api/client';
import * as integrationsApi from '@/lib/api/integrations';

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
    <div className="card" style={{ width: '100%', maxWidth: 520, padding: 30, textAlign: 'center' }}>
      <div className="upload-icon" style={{ margin: '0 auto 14px' }}>f</div>
      <h1 style={{ fontSize: 21, margin: 0 }}>Connect your Facebook Page</h1>
      <p className="muted" style={{ fontSize: 11, lineHeight: 1.6, maxWidth: 380, margin: '8px auto 20px' }}>
        Use secure OAuth. SalesPilot never asks for or stores your Facebook password, and requests
        only the permissions required for enabled features.
      </p>
      <div className="alert green" style={{ textAlign: 'left' }}>
        ✓ Password stays with Facebook<br />
        ✓ Page token stays server-side<br />
        ✓ Reconnect prompt if access is revoked
      </div>

      {error && (
        <div className="alert" style={{ marginTop: 14, textAlign: 'left', color: '#b91c1c' }}>
          {error}
        </div>
      )}

      <button
        type="button"
        className="btn btn-primary"
        style={{ display: 'block', width: '100%', marginTop: 18 }}
        onClick={handleConnect}
        disabled={isConnecting}
      >
        {isConnecting ? 'Redirecting to Facebook…' : 'Continue with Facebook'}
      </button>
      <Link href="/overview" className="btn" style={{ display: 'block', marginTop: 8, textDecoration: 'none' }}>
        Skip for now
      </Link>
    </div>
  );
}
