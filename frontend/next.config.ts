import type { NextConfig } from 'next';

const nextConfig: NextConfig = {
  reactStrictMode: true,

  // Proxies browser /api/* requests through this app's own server to the backend named by
  // API_PROXY_TARGET, so the browser only ever talks to this app's own origin.
  //
  // Without this, the frontend and backend are two different sites, and the Facebook OAuth
  // flow's binding cookie (see IntegrationsController.BindingCookieOptions on the backend) gets
  // treated as state on an "intermediate" bounce domain during the redirect chain — Chromium's
  // Bounce Tracking Mitigation purges it mid-flow, so the connect attempt always comes back
  // "expired" no matter how fast it's completed. Proxying makes every request, including the
  // OAuth callback, same-origin, so there is no intermediate domain for any browser to flag.
  //
  // Left inert (no rewrite added) when API_PROXY_TARGET is unset, which is the normal case for
  // local development — NEXT_PUBLIC_API_URL there already points straight at localhost:5112, and
  // frontend/backend on the same host is same-site regardless of port.
  async rewrites() {
    const target = process.env.API_PROXY_TARGET;

    if (!target) {
      return [];
    }

    return [
      {
        source: '/api/:path*',
        destination: `${target}/api/:path*`,
      },
    ];
  },
};

export default nextConfig;
