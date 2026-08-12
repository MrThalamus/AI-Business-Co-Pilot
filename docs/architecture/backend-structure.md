# Backend structure

Clean Architecture, four projects plus a worker. Dependencies point inward only.

```
CoPilot.Api ──┬─> CoPilot.Infrastructure ──> CoPilot.Application ──> CoPilot.Domain
CoPilot.Worker┘
```

## CoPilot.Domain

Entities and business rules. No EF Core, no HTTP, no NuGet packages beyond the BCL.

| Folder | Holds |
| --- | --- |
| `Common/` | `BaseEntity`, `IAuditable`, `ITenantOwned` (carries `BusinessId`), domain event base |
| `Modules/Identity/` | `AppUser`, roles |
| `Modules/Businesses/` | `Business` — the tenant root; every other row hangs off it |
| `Modules/Catalog/` | `Product`, `ProductImage`, `PriceBounds` (floor, max discount), stock state |
| `Modules/Conversations/` | `Conversation`, `Message`, `Comment`, `Channel`, `Escalation` |
| `Modules/Negotiation/` | `NegotiationSession`, `Offer`, outcome/settlement |
| `Modules/Marketing/` | `PostDraft`, `GeneratedCaption`, `PublishRecord`, approval state |
| `Modules/Orders/` | `Order`, `OrderItem` — what a closed negotiation flows into |
| `Modules/Analytics/` | inquiry records, per-product metric snapshots |
| `Modules/Restock/` | `WaitlistEntry`, `RestockRequest`, notification record |
| `Modules/Integrations/` | `PageConnection` / social account, token status |
| `Enums/`, `Events/`, `Exceptions/`, `ValueObjects/` | shared domain vocabulary |

Rule that matters most here: a negotiation can never settle below `PriceBounds.Floor`.
Enforce it in the domain entity, not in a controller — it is the one mistake that costs
real money.

## CoPilot.Application

Use cases, one folder per module, each with `Commands/`, `Queries/`, `Dtos/`, and
`Services/` where a module needs multi-step orchestration.

- `Common/Interfaces/` — ports the outer layers implement: `IAppDbContext`,
  `ICurrentBusiness`, `IAiCompletionService`, `IGraphApiClient`, `ITokenProtector`,
  `IWebhookSignatureVerifier`, `IFileStorage`.
- `Common/Behaviors/` — cross-cutting pipeline: validation, logging, tenant scoping.
- `Common/Models/` — `Result<T>`, `PagedResult<T>`, error types.
- `Ai/Prompts/` — prompt templates versioned as files, one folder per job
  (classification, reply drafting, negotiation, caption, tone calibration).
- `Ai/Contracts/` — the typed shapes the model must return (classification verdict, reply
  draft, negotiation decision), so responses are parsed, not trusted as free text.
- `Ai/Guardrails/` — confidence thresholds and the escalate-instead-of-send rules.

## CoPilot.Infrastructure

Every implementation detail.

- `Persistence/` — `AppDbContext`, entity `Configurations/`, `Migrations/`,
  `Interceptors/` (auditing + a global tenant filter), `Seed/`.
- `Identity/Jwt/`, `Identity/Passwords/` — token issuing, hashing.
- `Security/TokenProtection/` — Page access tokens encrypted at rest, never logged,
  never serialized to the frontend.
- `Security/WebhookVerification/` — `X-Hub-Signature-256` check on every inbound event.
- `Security/Tenancy/` — resolves the current `BusinessId` from the JWT.
- `Integrations/Meta/` — OAuth flow, Graph clients split by surface (pages, posts,
  comments, messenger, instagram), plus webhook payload parsing.
- `Integrations/WhatsApp/` — Cloud API client.
- `Ai/Providers/` — Claude API client; `Ai/Serialization/` parses structured responses.
- `Imaging/Providers/` — third-party image refinement; do not build this in-house.
- `Storage/Providers/` — raw and refined product photos.
- `BackgroundJobs/` — restock notification fan-out, analytics snapshots, token health checks.

## CoPilot.Api

Thin. Controllers translate HTTP to Application calls and back.

- `Controllers/` — one per module slice.
- `Webhooks/` — Meta verification handshake (GET) and event receiver (POST). Signature
  check runs before anything else touches the payload.
- `Middleware/` — exception handling, request logging, correlation IDs.
- `Filters/` — model validation, tenant guard.
- `Extensions/` — DI registration per layer, auth setup, CORS for the Next.js origin.
- `Swagger/` — OpenAPI document config; this is the frontend contract.

## CoPilot.Worker

Background host for anything that must not run inside a request: webhook queue draining,
scheduled analytics rollups, batched restock notifications.

## Tests

- `CoPilot.UnitTests/` — domain rules (negotiation floor, escalation triggers) and
  application handlers with fakes.
- `CoPilot.IntegrationTests/` — API endpoints, EF queries against a real PostgreSQL
  (Testcontainers), and webhook signature verification.

## Non-negotiables

1. Every query is scoped by `BusinessId` — enforced by a global query filter, not by
   remembering to add a `Where`.
2. Page access tokens and the app secret exist only in backend configuration.
3. The AI receives the minimum context needed — the relevant message and product, not a
   full chat history.
4. Nothing publishes to a Page and nothing settles below a price floor without an explicit
   owner decision recorded in `Approvals`.
