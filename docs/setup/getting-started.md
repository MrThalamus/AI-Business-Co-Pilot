# Getting started

The backend skeleton is scaffolded and builds. What is here: five projects, eleven domain
entities mapped through `DordamDbContext`, the `InitialCreate` migration, and JWT + Swagger
auth wiring. No feature logic.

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

Swagger UI is at `/swagger`. `GET /api/health` answers anonymously;
`GET /api/health/secure` returns 401 until a token exists, which is the whole point of it.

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
