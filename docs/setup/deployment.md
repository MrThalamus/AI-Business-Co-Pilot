# Deployment — Railway (backend) + Vercel (frontend)

The backend runs as a Docker container on Railway against the **existing** Supabase Postgres
instance — no new managed database. The frontend runs on Vercel. Neither service sleeps: Railway's
serverless toggle stays off, and a recurring in-process job keeps Supabase out of its free-tier
inactivity pause.

Local development is unchanged by all of this. `dotnet run` still binds :5112, still reads user
secrets, and still talks to the same Supabase database — see [getting-started.md](getting-started.md).

---

## Before you start

You need, in hand:

- The **Supabase session pooler connection string** you already use locally
  (`Host=aws-0-<region>.pooler.supabase.com;Port=5432;...` — session pooler, port 5432, username
  `postgres.<project-ref>`. The transaction pooler on 6543 does not work with EF Core).
- The **JWT signing key**, **Gemini API key**, **Meta App ID / App Secret**, and **Meta webhook
  verify token** currently in your local user secrets. Read them out with:

  ```
  cd backend/src/Dordam.Api
  dotnet user-secrets list
  ```

- GitHub accounts connected to Railway and Vercel, with this repo pushed.

---

## The ordering trap

The two services each need the other's URL, and neither exists yet:

- Railway needs `FRONTEND_URL` — the API **refuses to boot** in Production without it, on purpose.
  An API with no allowed origin serves webhooks fine but rejects every dashboard call, which looks
  like a server fault rather than a missing setting.
- Vercel needs `NEXT_PUBLIC_API_URL` — the frontend **fails its build** without it, on purpose.
  `NEXT_PUBLIC_*` is compiled into the bundle, so a silent localhost fallback would deploy green
  and then break for every visitor.

So do it in this order, using a throwaway value once:

1. Deploy the backend with `FRONTEND_URL=http://localhost:3000` (a placeholder that lets it boot).
2. Copy the Railway URL.
3. Deploy the frontend with `NEXT_PUBLIC_API_URL=<Railway URL>`.
4. Copy the Vercel URL.
5. Go back and set the real `FRONTEND_URL` on Railway, plus the two Meta URLs. Redeploy.

The steps below follow exactly that sequence.

---

## Part 1 — Backend on Railway

### 1.1 Create the service

1. [railway.app](https://railway.app) → **New Project** → **Deploy from GitHub repo** → pick this repo.
2. Open the service → **Settings**:
   - **Root Directory**: `backend` ← required. The Dockerfile lives at `backend/Dockerfile` and
     every path inside it is relative to `backend/`. Leave this blank and the build fails on the
     first `COPY`.
   - Confirm Railway reports the builder as **Dockerfile**, not Nixpacks.

### 1.2 Add the volume — before the first successful boot

**Settings → Volumes → New Volume**, mount path exactly:

```
/data
```

This is not optional polish. Two things live on disk and are silently destroyed by every redeploy
without it:

- **The Data Protection key ring** (`/data/keys`). It encrypts every stored Facebook Page access
  token. Lose it and the tokens are still in the database but no longer decryptable — every seller
  has to reconnect their Page, and the failure is graceful enough that nobody notices until
  publishing stops working.
- **Uploaded product images** (`/data/uploads`). Product photos 404 after each deploy.

The container already points at these paths (`DataProtection__KeyRingPath` and
`Storage__LocalRootPath`, set in the Dockerfile) — the volume is what makes them survive.

### 1.3 Environment variables

**Settings → Variables**. Note the **double underscore** — it is how .NET maps a flat environment
variable onto a nested configuration key. A single underscore silently does nothing.

| Variable | Value | Why |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` | Turns off Swagger and HTTPS redirection, turns on forwarded-header handling. |
| `ConnectionStrings__Default` | your Supabase session pooler string | The app fails fast at startup if this is missing. |
| `Jwt__SigningKey` | same key as local | Startup throws without it. Changing it invalidates every issued token. |
| `Gemini__ApiKey` | your Gemini key | Captions, reply drafts, comment classification, negotiation phrasing. |
| `Meta__AppId` | your Meta app id | |
| `Meta__AppSecret` | your Meta app secret | Also verifies every webhook signature. |
| `Meta__WebhookVerifyToken` | your verify token | Empty means the handshake always fails, by design. |
| `FRONTEND_URL` | `http://localhost:3000` **for now** | Placeholder — replaced in step 3.3. |
| `KeepAlive__Enabled` | `true` | Turns on the Supabase anti-pause job. Off by default so local runs do not ping on a timer. |
| `Admin__Email` | your admin email | Optional. Seeds the platform admin on first boot; silently skipped if absent. |
| `Admin__Password` | your admin password | Optional, but required alongside `Admin__Email`. |
| `RemoveBg__ApiKey` | your remove.bg key | Optional. Background removal degrades to "skipped" without it. |
| `Swagger__Enabled` | `true` | Optional. Off in Production unless you set this. |

Leave `Meta__RedirectUri` and `Meta__FrontendReturnUrl` alone for now — they are set in step 3.3,
once the real URLs exist.

Do **not** set `PORT`. Railway injects it; the app binds whatever it is told.

### 1.4 Turn off sleeping

**Settings → Deploy → Serverless: OFF.** A sleeping service misses webhook deliveries, and Meta
does not replay them indefinitely.

### 1.5 Deploy and check the boot

Deploy, then read the logs. A healthy boot ends with Kestrel listening on `http://0.0.0.0:<port>`
and `Database keep-alive running every 48 hours.`

If it crashed, the message names exactly which setting is missing — that is what the fail-fast
checks are for. The three likely ones:

- `Connection string 'Default' is not configured.` — check for a single underscore in
  `ConnectionStrings__Default`.
- `Jwt:SigningKey is not configured.` — same.
- `No CORS origins are configured.` — `FRONTEND_URL` is missing.

Then, from **Settings → Networking**, click **Generate Domain**. Copy the resulting
`https://<something>.up.railway.app`.

### 1.6 Confirm the schema

The database is the one you already develop against, so its schema is almost certainly current.
Confirm rather than assume — migrations are deliberately **not** automatic on startup:

```
cd backend
$env:DORDAM_DB = "<same Supabase session pooler connection string>"
dotnet ef database update --project src/Dordam.Infrastructure --startup-project src/Dordam.Infrastructure
```

"No migrations were applied. The database is already up to date." is the expected answer.

### 1.7 Smoke-test the API

```
curl https://<your-app>.up.railway.app/api/health
```

`{"status":"ok","utc":"..."}` means the container is up and routing works. It does not by itself
prove the database connection — but a failed connection would have stopped the boot before this
point, so reaching it at all is the stronger signal.

---

## Part 2 — Frontend on Vercel

The frontend proxies its own `/api/*` requests through to Railway server-side (see
`next.config.ts`), rather than the browser calling the Railway origin directly. This matters more
than it sounds: with the frontend and backend on two different domains, the Facebook OAuth
flow's binding cookie gets treated as state on an "intermediate" bounce domain during the
redirect chain (frontend → backend → facebook.com → backend → frontend), and Chromium's Bounce
Tracking Mitigation purges it mid-flow — the connect attempt then always comes back "expired",
in every Chromium-based browser (Chrome, Brave, Edge), regardless of how fast it's completed.
Proxying makes every request, including the OAuth callback, same-origin, so there's no
intermediate domain for any browser to flag.

That means two variables instead of one, and the same placeholder-then-fix pattern as `FRONTEND_URL`
above, because `NEXT_PUBLIC_API_URL` needs to be **this app's own** origin — not known until Vercel
assigns it on the first deploy.

1. [vercel.com](https://vercel.com) → **Add New** → **Project** → import this repo.
2. **Root Directory**: `frontend`. Vercel then detects Next.js on its own; leave the build and
   output settings at their defaults.
3. **Environment Variables**, before the first build:

   | Variable | Value |
   |---|---|
   | `NEXT_PUBLIC_API_URL` | `https://<your-app>.up.railway.app` *(placeholder — fixed in step 4)* |
   | `API_PROXY_TARGET` | `https://<your-app>.up.railway.app` |

   No trailing slash, no `/api` suffix on either — every call already supplies its own `/api/...`
   path. Tick **Production** and **Preview** for both (Development only matters for `vercel dev`,
   which local work doesn't use — `.env.local` covers that instead).

4. Deploy. Copy the resulting `https://<project>.vercel.app`, then go back to **Variables** and
   change `NEXT_PUBLIC_API_URL` to that URL (leave `API_PROXY_TARGET` pointing at Railway — that
   one *is* supposed to stay the Railway origin permanently). **Redeploy** — Vercel does not
   rebuild automatically on a variable change, and `NEXT_PUBLIC_*` is baked in at build time.

If the build fails with `NEXT_PUBLIC_API_URL is not set`, a variable was added after the build
started — add it and redeploy.

---

## Part 3 — Connect the two

### 3.1 Update the Meta app

The redirect URI goes through the **Vercel** domain, not the Railway one directly — that's what
keeps the whole OAuth round trip same-origin from the browser's perspective (see Part 2). The
frontend's proxy forwards it on to Railway's actual callback endpoint.

In the [Meta App Dashboard](https://developers.facebook.com/apps):

- **Facebook Login → Settings → Valid OAuth Redirect URIs** — add:

  ```
  https://<project>.vercel.app/api/integrations/facebook/callback
  ```

  This must match `Meta__RedirectUri` (set in step 3.3, on Railway) **byte for byte**. The same
  string is used to build the login dialog URL and to redeem the code; Facebook compares them,
  and a trailing slash or an `http` vs `https` mismatch produces a login page that looks fine and
  never returns a code.

- **Webhooks → Page → Edit subscription**:
  - Callback URL: `https://<your-app>.up.railway.app/api/webhooks/meta`
  - Verify token: the same value as `Meta__WebhookVerifyToken`
  - Click **Verify and Save** — Meta calls the endpoint immediately and the handshake must pass.
  - Re-confirm the **`feed`** and **`messages`** fields are ticked, and that the TechMart Page is
    still listed under **Webhooks → Page → Subscribed Pages**.

### 3.2 Reconnect the Page

Page access tokens were encrypted with your **local** Data Protection key ring, which the Railway
container does not have, so they cannot be decrypted there. Sign in to the deployed frontend and
reconnect the Facebook Page once, through **Settings → Facebook**. This is a one-time cost of
moving hosts — with `/data` mounted, later redeploys keep the key ring and the connection.

### 3.3 Point the backend at the real frontend

Back in Railway → **Variables**, update:

| Variable | Value |
|---|---|
| `FRONTEND_URL` | `https://<project>.vercel.app` (replaces the placeholder) |
| `Meta__RedirectUri` | `https://<project>.vercel.app/api/integrations/facebook/callback` (the Vercel domain, proxied — not the Railway domain directly) |
| `Meta__FrontendReturnUrl` | `https://<project>.vercel.app/settings/facebook` |

Redeploy. This is the step that lets the dashboard call the API at all — until now CORS was still
scoped to `localhost:3000`.

---

## Verifying the whole path

1. **Frontend talks to the API** — open the Vercel URL, register or sign in. A successful login
   means CORS, JWT, and the database are all working together.
2. **Nothing is calling localhost** — open the browser devtools **Network** tab. Every `/api/...`
   request should go to the Railway host. Any `localhost:5112` here means the Vercel build ran
   without `NEXT_PUBLIC_API_URL`.
3. **Webhook end to end** — post a comment on the connected TechMart Page, or send it a DM. Within
   a few seconds it should appear under **Comments** / **Inbox** with an AI-suggested reply. That
   single test exercises the whole chain: Meta → webhook signature check → ingest → Gemini →
   suggested reply.
4. **Keep-alive** — Railway logs, at boot: `Database keep-alive running every 48 hours.` It pings
   every two days thereafter; a failed ping logs a warning and retries on the next tick rather
   than taking the host down.

---

## Things that will bite you later

- **A `NEXT_PUBLIC_*` change needs a redeploy.** It is compiled into the bundle, not read at
  runtime. Editing it in Vercel changes nothing until the next build.
- **`FRONTEND_URL` must match the origin exactly.** CORS compares byte for byte. A trailing slash
  is trimmed for you; a `www.` the browser does not send is not.
- **A custom domain is two changes, not one.** Update `FRONTEND_URL` on Railway *and*
  `Meta__FrontendReturnUrl`, plus the OAuth redirect URI if the API's own domain moves.
- **Vercel preview deploys get their own URLs**, none of which are in `FRONTEND_URL`, so their API
  calls are blocked by CORS. Add a specific preview origin to `Cors:AllowedOrigins` if you need one
  to work — do not widen the policy to a wildcard, which cannot be combined with the credentialed
  requests the Facebook connect flow depends on.
- **Migrations stay manual.** Nothing applies them on startup. After adding a migration, run
  `dotnet ef database update` against the Supabase string yourself, before or with the deploy that
  needs it.
