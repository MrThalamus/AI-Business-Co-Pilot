# Getting started

What is here: five projects, eleven domain entities mapped through `DordamDbContext`, JWT +
Swagger auth wiring, and four working feature areas — auth (register/login/me), products with
negotiation bounds, the marketing pipeline (photo → caption → approval → publish), and the
Messenger inbox (webhook receipt → AI draft → owner-approved send).

If you only want to know whether it works, skip to [Verifying it works](#verifying-it-works).

## Prerequisites

- .NET SDK 10
- PostgreSQL 16+ (this machine has 18 running as service `postgresql-x64-18`)
- `dotnet-ef` tools — `dotnet tool update --global dotnet-ef`
- Node.js 20+ for the frontend

## One-time local setup

### 1. Create the database

```
& "C:\Program Files\PostgreSQL\18\bin\createdb.exe" -U postgres dordam_dev
```

It will prompt for the `postgres` password set during the PostgreSQL install.

### 2. Point the app at it

Secrets never go in `appsettings.json`. The signing key is already set in user secrets;
replace the connection string placeholder with the real password:

```
cd backend/src/Dordam.Api
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=dordam_dev;Username=postgres;Password=<your-password>"
dotnet user-secrets list
```

### 3. Apply the migration

The EF tools read `DORDAM_DB` rather than the API's configuration, because
`DordamDbContextFactory` lets migrations run without booting the host:

```
cd backend
$env:DORDAM_DB = "Host=localhost;Port=5432;Database=dordam_dev;Username=postgres;Password=<your-password>"
dotnet ef database update --project src/Dordam.Infrastructure --startup-project src/Dordam.Infrastructure
```

Expect eleven tables and 29 indexes. The same DDL is checked in as
[scripts/dordam-initial.sql](../../scripts/dordam-initial.sql) (idempotent) if you would
rather apply it with `psql`.

### 4. Run it

```
cd backend/src/Dordam.Api
dotnet run
```

The default profile is `http`, so this listens on **`http://localhost:5112`**. Swagger UI is at
`/swagger`.

## Verifying it works

Five layers, cheapest first. Each one catches something the layer before it cannot, and each is
blind to something the next one covers — so a green result at layer 2 says much less than it
feels like it does.

| # | Layer | Command | Catches | Blind to |
| --- | --- | --- | --- | --- |
| 1 | It compiles | `cd backend && dotnet build` | Type errors, DI signature drift | Everything behavioural |
| 2 | The rules hold | `cd backend && dotnet test` | Price floor / discount bounds, password hashing, the post approval gate | Database, HTTP, auth wiring — no network, no DB |
| 3 | It boots | `cd backend/src/Dordam.Api && dotnet run` | Missing secrets, unapplied migration, DI resolution | Whether any endpoint is correct |
| 4 | Auth is enforced | `GET /api/health`, `GET /api/health/secure` | JWT validation end to end | Feature behaviour |
| 5 | The product works | [`Dordam.Api.http`](../../backend/src/Dordam.Api/Dordam.Api.http) | Every endpoint, and every refusal | Concurrency, load |

### Layers 1–2: build and test

```
cd backend
dotnet build
dotnet test
```

Expect **0 warnings, 0 errors**, then **123 passed, 0 failed**. `Directory.Build.props` sets
`EnforceCodeStyleInBuild`, so style violations fail the build rather than accumulating.

`dotnet test` also prints this, which looks alarming and is not:

```
No test is available in ...\Dordam.IntegrationTests.dll
```

That project is empty scaffolding — see [What none of this covers](#what-none-of-this-covers).

The unit tests need neither PostgreSQL nor a network connection. `PostApprovalTests` runs
`PostService` against an in-memory SQLite database with hand-rolled fakes, which is why it can
prove the approval gate holds without a publisher, an AI provider, or a Page.

One known gap, deliberately left rather than papered over: the `GenerateAsync` happy path has no
unit test, because SQLite cannot translate the `DateTimeOffset` ordering the query uses. That
path is covered at layer 5 against real PostgreSQL instead.

### Layer 3: it boots

```
cd backend/src/Dordam.Api
dotnet run
```

Startup fails loudly if `ConnectionStrings:Default` is unset — `appsettings.json` ships it empty
on purpose and the real value lives in user secrets, so a missing secret is an immediate
`InvalidOperationException` rather than a confusing 500 on the first request.

### Layer 4: auth is enforced

```
curl http://localhost:5112/api/health           # 200, anonymous
curl -i http://localhost:5112/api/health/secure  # 401, no token
```

`/api/health/secure` exists solely so the JWT pipeline can be proven end to end without any
feature endpoint involved. A 200 from it without a token would mean authentication is configured
but not actually enforced.

### Layer 5: the product works

Open [`backend/src/Dordam.Api/Dordam.Api.http`](../../backend/src/Dordam.Api/Dordam.Api.http)
and run it top to bottom. It works in VS Code with the REST Client extension, and in Visual
Studio natively. The token is captured from the login response and flows into every later
request, so there is no JWT to copy by hand.

Every request carries a comment stating the status it should return. Two sections matter more
than the rest:

- **Refusals** — wrong password → 401, no token → 401, publish an unapproved post → 409. These
  are the product's promises rather than its features, so a 200 here is a worse bug than a 500
  anywhere else.
- **Tenant isolation** — a second business signs in and tries to read, approve and delete the
  first one's data. Every attempt must return **404, not 403**. A 403 would confirm the id
  exists, which is itself a leak.

### Two things that cannot succeed yet

Both are expected on a clean machine. Neither is a fault:

| Request | Result | Why |
| --- | --- | --- |
| `POST /api/posts/{id}/generate` | **503** | No `Gemini:ApiKey` configured. The draft is kept and the message says so — a caption provider being down is an operational state, not a lost upload. |
| `POST /api/integrations/facebook/connect-url` | **503** | No `Meta:AppId` / `Meta:AppSecret` configured. |
| `POST /api/posts/{id}/publish` | **400** "No Facebook Page is connected" | Follows from the above — no app credentials means no Page can be connected. |
| `GET /api/inbox/conversations` | **200, empty** | Conversations only exist once Messenger delivers a webhook event, which needs a connected Page with `pages_messaging` granted. |

**If a Page was connected before this session**, `pages_messaging` was just added to the scope
list — reconnect (`POST /api/integrations/facebook/connect-url?force=true`) to re-consent with it,
or `POST /api/inbox/conversations/{id}/reply` will fail even though everything else still works.

### Caption generation runs on Gemini's free tier

There is no paid Anthropic key on this project, so captions go through Google Gemini instead of
Claude — same prompt file, same schema-constrained response, same contract
(`ICaptionGenerator`), different provider behind it.

1. Get a free key at [aistudio.google.com/apikey](https://aistudio.google.com/apikey) — a Google
   account is enough, no billing account or card required.
2. `dotnet user-secrets set "Gemini:ApiKey" "..."` in `src/Dordam.Api`.

`ClaudeCaptionGenerator` still exists and still works, just unregistered — if a paid Anthropic key
becomes available later, swapping the active provider back is a one-line change in
`Dordam.Infrastructure/DependencyInjection.cs`.

### Image refinement runs on remove.bg's free trial

Background removal now does real work — `RemoveBgImageRefiner` calls remove.bg's API — but the
free trial has a small, fixed call allowance rather than a recurring monthly quota, so treat it
as demo-day fuel, not something to burn through in every test run.

1. Get a free-trial key at [remove.bg/api](https://www.remove.bg/api) — no card required to sign up.
2. `dotnet user-secrets set "RemoveBg:ApiKey" "..."` in `src/Dordam.Api`.

Without a key, or once the trial allowance runs out, `POST /api/posts/{id}/generate` still
succeeds — `post.imageWasRefined` comes back `false` and the caption still generates. A failed or
missing image provider degrades gracefully rather than blocking the caption, the same as it always
has with `PassThroughImageRefiner` (still in the codebase, unregistered, as the fallback shape).

### Testing the Facebook connection without a Meta app

Both Facebook hosts are configuration, so the whole connect-and-publish flow can be exercised
against a stub:

```
dotnet user-secrets set "Meta:AppId" "fake-app-id"
dotnet user-secrets set "Meta:AppSecret" "fake-app-secret-value"
dotnet user-secrets set "Meta:GraphBaseUrl" "http://localhost:5999"
dotnet user-secrets set "Meta:DialogBaseUrl" "http://localhost:5999"
```

Point those at a small web app serving `/{version}/dialog/oauth` (an Approve and a Deny link back
to the redirect URI), `/{version}/oauth/access_token`, `/{version}/me`, `/{version}/me/permissions`,
`/{version}/me/accounts` and `/{version}/{pageId}/photos`. That is enough to drive a post all the
way to "published".

**Remember to remove those four secrets afterwards** — left in place they point a real deployment
at a host that is not Facebook.

This is worth doing rather than trusting unit tests, because it is the only way to check the parts
that are not C#: whether the browser actually stores and returns the binding cookie across the
redirect, and whether `SameSite=Lax` survives the cross-site navigation. Neither involves Facebook,
and both are where this kind of flow usually breaks.

Note the binding cookie changes shape by scheme. Over HTTPS it is `__Host-dordam_fbconnect` with
`Secure`; over the plain-HTTP dev profile it is `dordam_fbconnect` without, because a `Secure`
cookie received over HTTP is never stored and the flow would fail every time with "expired".

Without a key the post stays in `Draft`, and approval requires `AwaitingApproval` — so the
approve and publish steps in the `.http` file are unreachable. To exercise the approval gate
anyway, move the draft forward by hand:

```sql
update posts
set "Status" = 1,
    "GeneratedCaption" = 'নতুন জামদানি শাড়ি এসেছে ৳5,000। অর্ডার করতে ইনবক্স করুন।'
where "Id" = (select "Id" from posts order by "CreatedAtUtc" desc limit 1);
```

This is the one place where hand-editing state is reasonable — it stands in for a successful AI
call, and the gate being tested sits after that point in the pipeline.

### Style calibration feeds both captions and DM drafts

Neither caption generation nor DM reply drafting has anything of the owner's own voice to work
from until this runs once — `POST /api/style-calibration/answers` with a few short answers
(`GET /api/style-calibration/questions` for the list). Both `PostService` and `InboxService` pull
the 5 most recent `OwnerStyleSample` rows regardless of source, so this is a five-minute step, not
a blocker — everything works without it, just in a more generic register.

### Testing the Meta webhook without a live Page

The webhook POST needs a body signed with the app secret via `X-Hub-Signature-256` — there is no
way to produce that from a static `.http` file. A short script proves the same thing the fake
Facebook stub proved for the OAuth flow: that a synthetic, correctly-signed delivery reaches the
inbox exactly the way a real one would.

```powershell
$secret = "whatever-you-set-as-Meta:AppSecret"
$pageId = "whatever-your-connected-business's-FacebookPageId-is"

$body = @{
  object = "page"
  entry = @(@{
    id = $pageId
    messaging = @(@{
      sender = @{ id = "test-customer-psid" }
      recipient = @{ id = $pageId }
      timestamp = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
      message = @{ mid = "test-mid-$(Get-Random)"; text = "Is this available?" }
    })
  })
} | ConvertTo-Json -Depth 10 -Compress

$hmac = New-Object System.Security.Cryptography.HMACSHA256([System.Text.Encoding]::UTF8.GetBytes($secret))
$hash = $hmac.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($body))
$signature = "sha256=" + ([System.BitConverter]::ToString($hash).Replace("-", "").ToLower())

Invoke-RestMethod -Uri "http://localhost:5112/api/webhooks/meta" -Method Post `
  -Body $body -ContentType "application/json" -Headers @{ "X-Hub-Signature-256" = $signature }
```

A `Business` row with a matching `FacebookPageId` has to exist first (the connect flow in section
4 of the `.http` file, or set it directly for a quick local check). Expect a new row in
`conversations`, an inbound row in `messages`, and — with a `Gemini:ApiKey` configured — a cached
draft on the conversation, all without touching a real Messenger account.

**Genuinely unverifiable without one**: Meta actually delivering a live event to a public HTTPS
callback URL, `pages_messaging` actually being granted through a real consent dialog, and a real
Send API call reaching a real customer. No Facebook Page is connected at all as of this session.

### What none of this covers

`Dordam.IntegrationTests` is still empty scaffolding, so nothing here runs automatically and
nothing fails a build when someone breaks tenant isolation. The `.http` file proves the backend
works *now*; it cannot stop a regression later. There is also no CI —
`.github/workflows/` holds only a placeholder.

## Working with migrations

```
dotnet ef migrations add <Name> --project src/Dordam.Infrastructure --startup-project src/Dordam.Infrastructure --output-dir Persistence/Migrations
dotnet ef migrations remove --project src/Dordam.Infrastructure --startup-project src/Dordam.Infrastructure
```

Both projects are `Dordam.Infrastructure` on purpose — the design-time factory means the API
host is never started to run tooling.

## Package versions

EF Core, Npgsql and the ASP.NET packages are pinned to 10.0.x. `Microsoft.EntityFrameworkCore`
and `.Relational` are referenced explicitly in Infrastructure so the version the `Design`
package pulls in privately does not diverge from the one Npgsql flows outward — without that,
the build reports MSB3277 assembly conflicts in `Dordam.Api` and `Dordam.Jobs`.

## Build order for features

1. Auth (register/login, token issuing) + Meta OAuth connection — everything depends on the
   tenant existing and the JWT carrying `business_id`.
2. Products + Marketing pipeline (photo → caption → approval → publish).
3. Webhook receiver + Comment handling + Restock waitlist.
4. Inbox handling.
5. Negotiation.
6. Analytics + dashboard aggregate.

## Frontend

Run `npx create-next-app@latest` into `frontend/`, keeping the folder layout already present
under `frontend/src/`. Generate API types from `/swagger/v1/swagger.json` rather than writing
them by hand. CORS already allows `http://localhost:3000`; change it under `Cors:AllowedOrigins`
in `appsettings.json`.
