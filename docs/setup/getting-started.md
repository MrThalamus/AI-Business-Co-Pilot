# Getting started

What is here: five projects, eleven domain entities mapped through `DordamDbContext`, JWT +
Swagger auth wiring, and seven working feature areas — auth (register/login/me), products with
negotiation bounds, the marketing pipeline (photo → caption → approval → publish), the Messenger
inbox (webhook receipt → AI draft → owner-approved send), comment handling + the restock waitlist,
price negotiation (a customer's offer is decided in code against the product's floor, never by
the AI — see "Testing negotiation without a live Page" below), and Business Growth Analytics (a
rule-based rollup over everything the other modules already recorded — no AI call, see "Business
Growth Analytics is rule-based, not a forecast" below).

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

## Team collaboration (shared Supabase database)

Once the backend owner switches `ConnectionStrings:Default` from local PostgreSQL to a
Supabase Postgres instance, both people on the team run the backend locally with `dotnet
run`, and both local instances hit the **same** shared Supabase database. Nothing about the
frontend changes here — it already only talks to the backend over HTTP
(`frontend/src/lib/api/client.ts`), never to a database directly.

Two things need discipline once you're both pushing to the same repo against one shared
database: migrations, and the connection string itself.

### Connection string — per person, never committed

Use Supabase's **session pooler** connection, not the direct connection — Supabase's direct
connection host only resolves over IPv6, so it fails with `No such host is known` on an
IPv4-only network (most home/mobile connections in practice). The session pooler is
IPv4-reachable and still supports the prepared statements EF Core needs, so one connection
string works everywhere:

```
Host=aws-0-<region>.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.<project-ref>;Password=<password>;SSL Mode=Require;Trust Server Certificate=true
```

Two things that look like typos but aren't:
- The **username is `postgres.<project-ref>`**, not just `postgres` — the project ref suffix
  is how the pooler routes the connection to the right project.
- The **port is still 5432** (the session pooler's port), not 6543 (that's the separate
  *transaction* pooler, which doesn't support the prepared statements EF Core relies on —
  don't use it here).

Get the exact string from the Supabase dashboard: **Project Settings → Database → Connection
string → Session pooler**.

```
cd backend/src/Dordam.Api
dotnet user-secrets set "ConnectionStrings:Default" "<Supabase session pooler connection string>"
```

Everyone on the team runs this once, with the same shared connection string, so their local
`dotnet run` serves the same data. The string itself is shared out-of-band — Supabase
dashboard invite, a DM, whatever — **never** through a commit, PR description, or issue
comment. `appsettings.json` ships the connection string empty on purpose; that does not
change.

### Migrations — one owner, for now

Only the backend owner creates and applies migrations, using the same session pooler string:

```
cd backend
$env:DORDAM_DB = "<same Supabase session pooler connection string>"
dotnet ef database update --project src/Dordam.Infrastructure --startup-project src/Dordam.Infrastructure
```

Anyone not creating/applying migrations only ever needs the `user-secrets set` step above —
never `DORDAM_DB`, never a `dotnet ef` command. This is what keeps two people from racing
migrations against one shared database: as long as only one person runs `dotnet ef
migrations add`/`database update`, there's no scenario where two migrations both try to
move the same schema state. If backend changes are ever needed by whoever isn't the backend
owner, that goes through the owner (a request, or a reviewed PR) rather than a second person
adding a migration directly.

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

Expect **0 warnings, 0 errors**, then **168 passed, 0 failed**. `Directory.Build.props` sets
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
| `GET /api/comments` | **200, empty** | Same — comments only exist once a "feed" webhook event arrives for a Page with `pages_manage_engagement` granted. |
| `GET /api/negotiations` | **200, empty** | Same again — a negotiation session only opens once a DM webhook event is flagged as a price ask by the drafter (see below). |
| `POST /api/comments/{id}/reply`, `POST /api/restock/products/{id}/notify` | **400** "No Facebook Page is connected" | Both write to Facebook; neither can succeed without a real connected Page. |

**If a Page was connected before this session**, `pages_messaging` and `pages_manage_engagement`
were added to the scope list across two changes — reconnect
(`POST /api/integrations/facebook/connect-url?force=true`) to re-consent with both, or Messenger
replies and comment replies/auto-replies will fail even though everything else still works.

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

### Style calibration feeds captions, DM drafts, and comment replies

Nothing that writes in the owner's voice has anything to work from until this runs once —
`POST /api/style-calibration/answers` with a few short answers
(`GET /api/style-calibration/questions` for the list). `PostService`, `InboxService`, and
`CommentService` all pull the 5 most recent `OwnerStyleSample` rows regardless of source, so this
is a five-minute step, not a blocker — everything works without it, just in a more generic
register.

### Testing the Meta webhook without a live Page

The webhook POST needs a body signed with the app secret via `X-Hub-Signature-256` — there is no
way to produce that from a static `.http` file. A short script proves the same thing the fake
Facebook stub proved for the OAuth flow: that a synthetic, correctly-signed delivery reaches the
inbox (or the comment queue) exactly the way a real one would.

**A note if you write your own version of this**: `New-Object HMACSHA256(...$secretBytes)` throws
a confusing `Cannot find an overload` error in Windows PowerShell 5.1 — the array-typed constructor
argument gets unrolled into positional arguments instead of passed as one array. Set `.Key` after
construction instead, as below.

```powershell
$secret = "whatever-you-set-as-Meta:AppSecret"
$pageId = "whatever-your-connected-business's-FacebookPageId-is"

# A Messenger DM event:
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

# A comment event — same webhook, a structurally different "changes" shape instead of "messaging".
# post_id must match a real Post.ExternalPostId (see "Two things that cannot succeed yet" — set
# one directly in dev, since publishing needs a Page connection this project may not have yet):
#
# $body = @{
#   object = "page"
#   entry = @(@{
#     id = $pageId
#     changes = @(@{
#       field = "feed"
#       value = @{
#         item = "comment"; verb = "add"
#         comment_id = "test-$(Get-Random)"; post_id = "<a real Post.ExternalPostId>"
#         sender_id = "test-customer-psid"; sender_name = "Test Customer"
#         message = "Is this available?"
#         created_time = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()  # seconds, not milliseconds
#       }
#     })
#   })
# } | ConvertTo-Json -Depth 10 -Compress

$keyBytes = [System.Text.Encoding]::UTF8.GetBytes($secret)
$bodyBytes = [System.Text.Encoding]::UTF8.GetBytes($body)
$hmac = [System.Security.Cryptography.HMACSHA256]::new()
$hmac.Key = $keyBytes
$hash = $hmac.ComputeHash($bodyBytes)
$signature = "sha256=" + ([System.BitConverter]::ToString($hash).Replace("-", "").ToLower())

Invoke-RestMethod -Uri "http://localhost:5112/api/webhooks/meta" -Method Post `
  -Body $body -ContentType "application/json" -Headers @{ "X-Hub-Signature-256" = $signature }
```

A `Business` row with a matching `FacebookPageId` has to exist first (the connect flow in section
4 of the `.http` file, or set it directly for a quick local check). For the Messenger event, expect
a new row in `conversations`, an inbound row in `messages`, and — with a `Gemini:ApiKey`
configured — a cached draft on the conversation. For the comment event, a `Post` with a matching
`ExternalPostId` has to exist too; expect a new row in `comments`, real classification (`Intent`,
`IntentConfidence`, `SuggestedReply`), and — if that post's `CommentAutoReplyEnabled` is on and the
comment classifies as routine and confident — an attempted auto-post, which without a real Page
falls back to `FlaggedForOwner` rather than losing the classification. All of this without
touching a real Facebook account.

**Genuinely unverifiable without a live Page**: Meta actually delivering a live event to a public
HTTPS callback URL, `pages_messaging`/`pages_manage_engagement` actually being granted through a
real consent dialog, a real comment reply or restock DM landing on a real post/customer. No
Facebook Page is connected at all as of this session.

### Testing negotiation without a live Page

Same Messenger DM webhook body as above, sent a few times in a row against a negotiable product,
proves the whole decision path without touching Facebook: the floor is enforced in
`NegotiationService`, in plain C#, never by the AI — see its class doc.

**A pre-existing gap this surfaces, not something Phase 4 introduced**: nothing in this codebase
ever links a `Conversation` to a `Product` — there's no product-identification step for an
inbound DM, only for comments (via the Post it's on). `Conversation.ProductId` exists on the
entity and `InboxService` reads it, but no ingest path sets it, so a fresh conversation from the
webhook always drafts with negotiation unavailable ("this business does not negotiate prices").
For local testing, set it directly:
```sql
UPDATE conversations SET "ProductId" = '<a real Product.Id>' WHERE "Id" = '<the conversation id>';
```

1. A product needs `NegotiationEnabled = true` and a floor (`PriceFloor` and/or
   `MaxDiscountPercent`, set through `POST /api/products` in section 3 of the `.http` file), and
   the signed-in business needs `Business.NegotiationEnabled = true` too (on by default) — both
   switches have to be on, or the drafter is told not to negotiate at all.
2. Send the Messenger DM webhook body from above with `message.text` set to a price push with no
   number, e.g. `"Can you do a discount?"`. This creates the conversation with no product yet, so
   link it with the SQL above, then call `POST /api/inbox/conversations/{id}/draft` to redraft.
   With a `Gemini:ApiKey` configured, expect a new row in `negotiations` (`Status = Active`,
   `RoundCount = 1`, `AiCounterOfferPrice` set below list price but at/above the floor — a real
   run against a 1000/800 product returned exactly 950, the documented first-round 25% concession)
   and the conversation's cached `suggestedReply` phrased around that counter-offer.
3. Send the webhook again from the **same** `sender.id`, this time with a real number in the
   text, e.g. `"Can you do 850 taka?"` — the product is already linked, so this one auto-drafts.
   At/above the floor closes immediately (`Status = AgreedWithinBounds`, `AgreedPrice` set, same
   negotiation row reused with `RoundCount` incremented, conversation goes to `AwaitingOwner`). A
   number below the floor escalates immediately regardless of how many rounds came before
   (`Status = EscalatedBelowFloor`, conversation's `requiresOwnerAttention` flips true, cached
   reply is a warm holding message with no price stated) — check `GET /api/negotiations`
   (section 10) to see it, then exercise `POST /api/negotiations/{id}/approve` (with or without a
   custom `finalPrice`) or `/reject`. Both were run live: approve staged a real, naturally
   phrased confirmation draft mentioning the approved price and cleared owner attention; reject
   cleared owner attention with no price ever stated.

**Genuinely unverifiable without a live Page**: same as above — a real negotiated price actually
reaching a customer still needs the send path (`POST /api/inbox/conversations/{id}/reply`), which
still needs a connected Page this project doesn't have.

### Business Growth Analytics is rule-based, not a forecast

No AI call, no Gemini key needed — `AnalyticsService` is plain aggregation over what the other
modules already recorded (comments, conversations, negotiations, published posts), matching the
concept note's own instruction to keep v1 rule-based rather than a forecasting model.

`GET /api/analytics/summary` and `GET /api/analytics/products` (section 15) work on a completely
empty business — they return all-zero/empty, not an error, so there is nothing to seed first. To
see real numbers, run through sections 3, 8, and 10 first (a product, a comment on it, and a
negotiation), then call analytics again — every call recomputes live and also upserts
`product_engagement_stats`, so the persisted row is a readable cache of the last computation
rather than something else depends on being fresh.

**Stated honestly, the same way the concept note states its own limitations**: `SaleCount` and
`InquiryToSaleRatio` only count negotiations that reached an agreed status
(`AgreedWithinBounds`/`OwnerApproved`) — there is no Orders module in this build, so it is the only
concrete "a deal actually closed" signal anywhere in the schema. A product that sells at list price
with negotiation switched off will always show 0 sales here. This is a foundation to build an
Orders module onto later, not a bug — see `AnalyticsService`'s class doc for the full reasoning.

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
6. Business Growth Analytics (`AnalyticsService`/`AnalyticsController`, section 15 of the `.http`
   file) — inquiry-to-sale ratio per product, stale inventory flags, negotiation patterns,
   comment/inbox volume trends, all rule-based. The concept note's "Owner Dashboard" (one screen
   combining pending approvals, flagged conversations, active negotiations, waitlist status, and
   this growth snapshot) is left as a frontend composition concern — every piece it needs already
   has its own endpoint (`GET /api/posts?status=AwaitingApproval`, `GET
   /api/inbox/conversations?...`, `GET /api/negotiations?status=EscalatedBelowFloor`, `GET
   /api/restock/pending`, and this module's `GET /api/analytics/summary`); this build does not add
   a second backend endpoint that re-aggregates what those already expose.

## Frontend

Run `npx create-next-app@latest` into `frontend/`, keeping the folder layout already present
under `frontend/src/`. Generate API types from `/swagger/v1/swagger.json` rather than writing
them by hand. CORS already allows `http://localhost:3000`; change it under `Cors:AllowedOrigins`
in `appsettings.json`.
