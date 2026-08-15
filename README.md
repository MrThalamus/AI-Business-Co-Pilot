# AI Business Operations Co-Pilot

A co-pilot for small online sellers in Bangladesh — comment handling, unified inbox, price
negotiation, photo-to-post marketing, growth analytics, and restock suggestions, with
owner approval built into every risky path.

Concept note and user stories live in [docs/product/](docs/product/).

## Team split

| Area | Owner | Stack |
| --- | --- | --- |
| [backend/](backend/) | me | ASP.NET Core 10 Web API (C#), EF Core, PostgreSQL, JWT, Swagger |
| [frontend/](frontend/) | teammate | Next.js 16 (App Router), React 19, TypeScript, Tailwind CSS |

The contract between the two halves is the OpenAPI document the API publishes. Frontend
types are generated from it — no hand-written duplicate models.

## Repository layout

```
AI-Business-Co-Pilot/
├── backend/                         Dordam.slnx
│   ├── src/
│   │   ├── Dordam.Domain/           entities, enums — no dependencies
│   │   ├── Dordam.Application/      use cases, DTOs, AI prompts, port interfaces
│   │   ├── Dordam.Infrastructure/   EF Core + PostgreSQL, Meta Graph, AI provider, storage
│   │   ├── Dordam.Api/              controllers, webhooks, middleware, Swagger, DI
│   │   └── Dordam.Jobs/             out-of-band processing (webhook queue, snapshots)
│   └── tests/
│       ├── Dordam.UnitTests/
│       └── Dordam.IntegrationTests/
├── frontend/                        Next.js App Router shell
├── docs/                            architecture, database, api, security, setup, product
├── scripts/                         generated SQL
└── .github/workflows/               CI (placeholder — nothing wired up yet)
```

The assembly prefix is `Dordam` — দরদাম, the bargaining that the negotiation module is named for.

Dependency direction is strictly inward: `Api → Infrastructure → Application → Domain`,
with `Jobs → Infrastructure`. `Application` never references `Infrastructure`; it declares
interfaces under `Common/Interfaces/` that the outer layers implement.

See [docs/architecture/backend-structure.md](docs/architecture/backend-structure.md) for
what belongs in each folder.

## Module map

The six product modules appear as parallel folders in `Domain/Modules/`,
`Application/Modules/`, and as controllers in the API:

| Module | Application folder | Notes |
| --- | --- | --- |
| 1 — Comment handling | `Modules/Comments` | classify → auto-reply routine, flag the rest |
| 2 — Inbox (DM) handling | `Modules/Inbox` | Messenger built; Instagram + WhatsApp share the same thread model, not wired up yet |
| 3 — Price negotiation | `Modules/Negotiation` | floor/discount bounds, escalate on breach |
| 4 — Product marketing | `Modules/Marketing` | photo → refined image + caption → approval → publish |
| 5 — Growth analytics | `Modules/Analytics` | inquiry-to-sale ratio, stale stock, negotiation patterns |
| 6 — Restock suggestion | `Modules/Restock` | per-product waitlist, targeted back-in-stock notify |

Supporting slices: `Auth`, `Businesses`, `Products`, `Orders`, `Approvals` (the shared
human-in-the-loop queue), `Integrations` (Meta connection state), `Dashboard` (the single
owner screen), and `Webhooks`.

## Status

Foundation complete: eleven domain entities mapped through `DordamDbContext` onto PostgreSQL,
migrations applied, JWT + Swagger bearer auth wired, and every query scoped to the signed-in
business by an EF global query filter that fails closed.

Working today:

| Area | Endpoints | Notes |
| --- | --- | --- |
| Auth | `/api/auth/register`, `/login`, `/me` | BCrypt (enhanced mode, work factor 12) — safe for Bangla passphrases past bcrypt's 72-**byte** limit |
| Products | `/api/products` CRUD + `PATCH /{id}/stock` | Price floor and max-discount bounds; the tighter of the two wins |
| Marketing | `/api/posts` + `generate`, `approve`, `reject`, `publish`, `image` | Nothing publishes without an explicit owner approval |
| Integrations | `/api/integrations/facebook` + `connect-url`, `callback`, `pages`, `cancel` | Facebook Page connect over OAuth; Page tokens encrypted at rest and never sent to the frontend |
| Inbox (Messenger only) | `/api/webhooks/meta`, `/api/inbox/conversations` + `draft`, `reply`, `close` | Always suggest-only — the AI drafts and flags, the owner sends. Webhook signature-verified via `X-Hub-Signature-256`. |
| Style calibration | `/api/style-calibration/questions`, `/answers` | Feeds the owner's voice into both captions and DM drafts |

Captions run on Google Gemini's free tier and background removal on remove.bg's free trial —
`Ai:ApiKey` was designed for a paid Anthropic key that this project does not have. Not built yet:
comment handling, Instagram/WhatsApp DMs, negotiation, analytics, restock. What's needed to go
further is credentials, not code: a free Gemini key (aistudio.google.com/apikey) for captions,
a remove.bg trial key for image refinement, and a Meta app id + secret to connect a Page (needed
for Messenger too, via the same connection — `pages_messaging` was added to the requested scopes).

Setup, the verification loop, and the build order for features are in
[docs/setup/getting-started.md](docs/setup/getting-started.md).
