'use client';

import Script from 'next/script';
import { useEffect, useRef, useState } from 'react';
import { useAuth } from '@/lib/auth/AuthProvider';

// Google Identity Services ships no first-party types for this project to depend on, and the
// surface used here is exactly two calls — a local, narrow declaration beats pulling in a whole
// community typings package for that.
declare global {
  interface Window {
    google?: {
      accounts: {
        id: {
          initialize: (config: {
            client_id: string;
            callback: (response: { credential: string }) => void;
          }) => void;
          renderButton: (parent: HTMLElement, options: Record<string, unknown>) => void;
        };
      };
    };
  }
}

/**
 * Renders Google's own "Sign in with Google" button and hands the resulting ID token to the
 * backend for verification — this component never sees or checks the token itself, and no Google
 * password or session reaches this app at any point. Silently absent (not a broken button) when
 * NEXT_PUBLIC_GOOGLE_CLIENT_ID isn't set, the same way FacebookConnect's own button hides itself
 * when Meta isn't configured.
 */
export function GoogleSignInButton({
  onSuccess,
  onError,
}: {
  onSuccess: () => void;
  onError: (message: string) => void;
}) {
  const { loginWithGoogle } = useAuth();
  const buttonRef = useRef<HTMLDivElement>(null);

  // A client-side navigation (Login -> Register, say) mounts a fresh instance of this component,
  // but next/script never re-injects a <script src> it has already loaded — so a fresh `false`
  // here would wait forever for an onLoad that already fired on an earlier page. Reading
  // window.google directly during this initial render catches that case; the lazy initializer
  // form keeps this SSR-safe (window is read only once, on the client, not during any server
  // render of this component).
  const [scriptLoaded, setScriptLoaded] = useState(
    () => typeof window !== 'undefined' && !!window.google,
  );
  const clientId = process.env.NEXT_PUBLIC_GOOGLE_CLIENT_ID;

  useEffect(() => {
    if (!scriptLoaded || !clientId || !buttonRef.current || !window.google) {
      return;
    }

    window.google.accounts.id.initialize({
      client_id: clientId,
      callback: (response) => {
        loginWithGoogle(response.credential).then(onSuccess).catch(() => {
          onError('Could not sign in with Google. Try again.');
        });
      },
    });

    window.google.accounts.id.renderButton(buttonRef.current, {
      theme: 'outline',
      size: 'large',
      width: 360,
      text: 'continue_with',
    });
  }, [scriptLoaded, clientId, loginWithGoogle, onSuccess, onError]);

  if (!clientId) {
    return null;
  }

  return (
    <>
      {/* hl=en pins the button/consent text to English regardless of the visitor's browser or
          OS locale — otherwise Google Identity Services picks a language from the browser's
          Accept-Language, which for a Bangladeshi visitor is often Bangla. */}
      <Script
        src="https://accounts.google.com/gsi/client?hl=en"
        strategy="afterInteractive"
        onLoad={() => setScriptLoaded(true)}
      />
      <div ref={buttonRef} className="flex justify-center" />
    </>
  );
}
