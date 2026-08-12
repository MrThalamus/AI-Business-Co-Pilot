# Backend structure

Clean Architecture, four projects plus a background host. Dependencies point inward only.

```
Dordam.Api ──┬─> Dordam.Infrastructure ──> Dordam.Application ──> Dordam.Domain
Dordam.Jobs ─┘
```

Solution file is `backend/Dordam.slnx` (the .NET 10 XML solution format).

## Dordam.Domain

Entities and business rules. No EF Core, no HTTP, no packages beyond the BCL.

`Common/` holds `BaseEntity` (UUID v7 id, created/updated stamps) and `ITenantOwned`, the
marker that drives tenant isolation. `Enums/DomainEnums.cs` holds the shared vocabulary.

| Module folder | Entities |
| --- | --- |
| `Modules/Businesses/` | `Business`, `OwnerStyleSample` |
| `Modules/Catalog/` | `Product` |
| `Modules/Marketing/` | `Post` |
| `Modules/Conversations/` | `Comment`, `Conversation`, `Message` |
| `Modules/Negotiations/` | `Negotiation` |
| `Modules/Restock/` | `InquiryContact`, `RestockNotification` |
| `Modules/Analytics/` | `ProductEngagementStat` |
| `Modules/Identity/`, `Orders/`, `Integrations/` | empty — reserved for later |

Two decisions worth knowing:

- **`Business` is both the tenant root and the owner's login.** One seller, one account, one
  Page connection, so there is no separate user entity yet. Split it out if a business ever
  needs more than one operator.
- **`Negotiation` snapshots the floor and discount bounds when the session opens**, so editing
  a product later cannot retroactively change what the AI was allowed to agree to.

The rule that matters most: a negotiation may never settle below `Product.PriceFloor`. Enforce
it in the domain, not in a controller — it is the one mistake that costs real money.

## Dordam.Application

Use cases, one folder per module under `Modules/`, each with `Commands/`, `Queries/`, `Dtos/`
and `Services/`. Currently only the ports exist:

- `Common/Interfaces/Security/ITenantProvider` — resolves the current business. Implemented in
  the API from the JWT, and by a null provider at design time.
- `Common/Interfaces/` also reserves `Persistence/`, `Ai/`, `Meta/`, `Storage/` for the ports
  the outer layers will implement.
- `Ai/Prompts/` — prompt templates as versioned files, one folder per job.
- `Ai/Contracts/` — the typed shapes the model must return, so responses are parsed rather than
  trusted as free text.
- `Ai/Guardrails/` — confidence thresholds and the escalate-instead-of-send rules.

## Dordam.Infrastructure

- `Persistence/DordamDbContext` — eleven `DbSet`s, `snake_case` tables, decimal precision set
  once in `ConfigureConventions`, and a **global query filter on `BusinessId` for every
  tenant-owned entity**. An unresolved tenant matches no rows, so isolation fails closed.
  `Business` is deliberately unfiltered: sign-in has to find the account by email before there
  is a tenant to filter on.
- `Persistence/Configurations/` — one `IEntityTypeConfiguration` per entity: lengths, indexes,
  delete behaviour.
- `Persistence/Interceptors/AuditingInterceptor` — stamps created/updated on save.
- `Persistence/DordamDbContextFactory` — design-time factory so `dotnet ef` never boots the API
  host. Reads the `DORDAM_DB` environment variable.
- `Identity/Passwords/PasswordHasher` — BCrypt at work factor 12, via BCrypt.Net-Next's
  **enhanced** mode. Enhanced mode matters here: plain bcrypt silently truncates its input at 72
  *bytes*, and Bangla runs ~3 bytes per character in UTF-8, so a seller's 25-character Bangla
  passphrase would be cut off. Enhanced mode SHA-384 pre-hashes first, which removes the limit.
  Hashing and verifying must both stay on enhanced mode — mixing them fails every login.
- `Identity/Jwt/JwtTokenService` — mints the access token. The `business_id` claim it writes is
  the only thing that scopes queries; the name lives in `DordamClaims` so the writer and the
  reader cannot drift apart.
- `Configuration/JwtOptions` — issuer, audience, lifetime. The signing key comes from user
  secrets or environment variables, never from `appsettings.json`.
- `DependencyInjection.AddInfrastructure` — registers the DbContext, Npgsql and the interceptor.
- Reserved and empty: `Security/TokenProtection` (Page tokens encrypted at rest),
  `Security/WebhookVerification` (`X-Hub-Signature-256`), `Integrations/Meta/`, `Ai/Providers/`,
  `Imaging/`, `Storage/`, `BackgroundJobs/`.

### Delete behaviour

Cascade flows from `Business`, so deleting a tenant removes its data. History-bearing rows use
`NoAction` from `Product` (negotiations, waitlist entries, notifications) so analytics survives a
delisted product; `NoAction` rather than `Restrict` because PostgreSQL defers it to the end of
the statement, which keeps multi-path cascades from a `Business` delete working. Optional
product references on `Post`, `Comment` and `Conversation` use `SetNull`.

## Dordam.Api

Thin — controllers translate HTTP to Application calls.

- `Security/HttpContextTenantProvider` — reads `business_id` from the validated JWT. Nothing
  else may set the tenant: not a route value, not a query string, not a header.
- `Extensions/AuthenticationExtensions` — JWT bearer validation. Throws at startup if the
  signing key is missing rather than running with a weak default.
- `Extensions/SwaggerExtensions` — OpenAPI document plus the `Bearer` security scheme, so
  `[Authorize]` endpoints are callable from the Swagger UI. This document is the frontend
  contract.
- `Controllers/HealthController` — the only endpoint so far; the `secure` variant exists to
  prove the auth pipeline end to end.
- Reserved and empty: `Webhooks/`, `Middleware/`, `Filters/`.

Note `Swashbuckle.AspNetCore` 10.x sits on `Microsoft.OpenApi` 2.x, which flattened the
`Microsoft.OpenApi.Models` namespace and changed `AddSecurityRequirement` to take a
`Func<OpenApiDocument, …>`. Older Swagger snippets found online will not compile.

## Dordam.Jobs

Worker host for anything that must not run inside a request: webhook queue draining, analytics
rollups, batched restock notifications. Registers no jobs yet, and deliberately does not call
`AddInfrastructure` until it has a tenant provider of its own — background work has no HTTP
context, so it will need an explicit system-scope provider and `IgnoreQueryFilters()` where it
legitimately crosses tenants.

## Tests

- `Dordam.UnitTests` — domain rules (negotiation floor, escalation triggers) and handlers with fakes.
- `Dordam.IntegrationTests` — endpoints, EF queries against real PostgreSQL, webhook signature checks.

## Non-negotiables

1. Every query is scoped by `BusinessId` — by global filter, not by remembering a `Where`.
2. Page access tokens and the app secret exist only in backend configuration.
3. The AI receives the minimum context needed, not full chat histories.
4. Nothing publishes to a Page and nothing settles below a price floor without a recorded owner
   decision.
