# Getting started

Nothing is scaffolded yet — this repo currently holds the folder structure only.

## Prerequisites

- .NET SDK 10 (`dotnet --version` → 10.0.x) — installed
- PostgreSQL 16+ (local install or Docker)
- Node.js 20+ (frontend)
- A Meta Developer app with the demo Page added as a Tester

## Backend — first scaffold

Run from `backend/`:

```
dotnet new sln -n CoPilot
dotnet new classlib -o src/CoPilot.Domain
dotnet new classlib -o src/CoPilot.Application
dotnet new classlib -o src/CoPilot.Infrastructure
dotnet new webapi   -o src/CoPilot.Api
dotnet new worker   -o src/CoPilot.Worker
dotnet new xunit    -o tests/CoPilot.UnitTests
dotnet new xunit    -o tests/CoPilot.IntegrationTests
```

Then add every project to the solution and wire the references inward only:
Api → Infrastructure → Application → Domain, and Worker → Infrastructure.

Delete the `Class1.cs` / `WeatherForecast` files the templates generate.

Key packages: `Npgsql.EntityFrameworkCore.PostgreSQL`, `Microsoft.EntityFrameworkCore.Design`,
`Microsoft.AspNetCore.Authentication.JwtBearer`, `Swashbuckle.AspNetCore`, `FluentValidation`,
plus MediatR if we go the CQRS-handler route (the `Commands/`/`Queries/` folders assume it).

## Secrets

Never in `appsettings.json`. In development:

```
cd src/CoPilot.Api
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:Default" "..."
dotnet user-secrets set "Meta:AppSecret" "..."
dotnet user-secrets set "Jwt:SigningKey" "..."
dotnet user-secrets set "Ai:ApiKey" "..."
```

## Build order (matches the concept note's phases)

1. Auth + Business tenancy + Meta OAuth connection — everything else depends on it.
2. Products + Marketing pipeline (photo → caption → approval → publish).
3. Webhook receiver + Comment handling + Restock waitlist.
4. Inbox handling.
5. Negotiation.
6. Analytics + dashboard aggregate.

## Frontend

Teammate runs `npx create-next-app@latest` into `frontend/`, keeping the folder layout
already present under `frontend/src/`. API types are generated from the backend's
OpenAPI document rather than written by hand.
