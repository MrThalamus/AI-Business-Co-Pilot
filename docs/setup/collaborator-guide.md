# Full-stack collaborator setup — AI Business Co-Pilot

Welcome. Both of you now build features across the whole stack — ASP.NET Core backend
([backend/](../../backend/)) and Next.js frontend ([frontend/](../../frontend/)) — against one
shared Supabase database. This doc gets your machine set up end to end, walks through the git
workflow, and — the part that bites teams working against a shared database — how to avoid and
fix EF Core migration conflicts now that both of you create them.

---

## 1. Prerequisites

Install these once:

- **.NET SDK 10** — [dotnet.microsoft.com](https://dotnet.microsoft.com/download)
- **`dotnet-ef` tools** — `dotnet tool update --global dotnet-ef`
- **Node.js 20+** — [nodejs.org](https://nodejs.org) (LTS is fine)
- **Git**
- **A code editor** — VS Code recommended. For exercising backend endpoints directly, the
  [REST Client extension](https://marketplace.visualstudio.com/items?itemName=humao.rest-client)
  runs [`Dordam.Api.http`](../../backend/src/Dordam.Api/Dordam.Api.http) top to bottom.
- **A GitHub account** — send it to the repo owner so they can add you as a collaborator on
  `github.com/MrThalamus/AI-Business-Co-Pilot`. You need write access to push branches.

You do **not** need to install PostgreSQL locally — the team develops against a shared Supabase
instance (see step 3).

## 2. Clone the repo

```
git clone https://github.com/MrThalamus/AI-Business-Co-Pilot.git
cd AI-Business-Co-Pilot
```

## 3. Backend setup

### 3.1 Get the shared secrets

Ask the other person, out of band (DM, not a commit, PR, or issue) for:

- The **Supabase session pooler connection string** — `Host=aws-0-<region>.pooler.supabase.com;
  Port=5432;Database=postgres;Username=postgres.<project-ref>;Password=<password>;SSL
  Mode=Require;Trust Server Certificate=true`. Must be the **session pooler on port 5432**, not
  the transaction pooler on 6543 — the transaction pooler doesn't support the prepared
  statements EF Core relies on.
- The **JWT signing key**
- The **Gemini API key** (or get your own free one at
  [aistudio.google.com/apikey](https://aistudio.google.com/apikey) — no billing required)
- The **Meta App ID / App Secret / webhook verify token**, if you're touching the Facebook
  integration
- Optionally the **remove.bg key**, if you're touching image refinement

Everyone points at the **same** Supabase database. `appsettings.json` ships every secret empty
on purpose — real values only ever go into local user secrets, never a commit.

### 3.2 Store them in user secrets

```
cd backend/src/Dordam.Api
dotnet user-secrets set "ConnectionStrings:Default" "<Supabase session pooler connection string>"
dotnet user-secrets set "Jwt:SigningKey" "<the shared signing key>"
dotnet user-secrets set "Gemini:ApiKey" "<your Gemini key>"
dotnet user-secrets set "Meta:AppId" "<Meta app id>"
dotnet user-secrets set "Meta:AppSecret" "<Meta app secret>"
dotnet user-secrets set "Meta:WebhookVerifyToken" "<verify token>"
dotnet user-secrets list
```

The signing key has to match exactly across both of you — a mismatched key invalidates every
token the other person issues.

### 3.3 Confirm the schema is current

The database already has the schema applied; this just proves your machine agrees:

```
cd backend
$env:DORDAM_DB = "<same Supabase session pooler connection string>"
dotnet ef database update --project src/Dordam.Infrastructure --startup-project src/Dordam.Infrastructure
```

Expect `No migrations were applied. The database is already up to date.`

### 3.4 Run it

```
cd backend
dotnet build
dotnet test
cd src/Dordam.Api
dotnet run
```

Build should be 0 warnings/0 errors, tests should all pass. The API listens on
**`http://localhost:5112`**, Swagger UI at `/swagger`.

```
curl http://localhost:5112/api/health           # 200, anonymous
curl -i http://localhost:5112/api/health/secure  # 401, no token — proves JWT is enforced
```

Full detail, including how to exercise every module without a live Facebook Page, is in
[getting-started.md](getting-started.md) — worth a full read once.

## 4. Frontend setup

```
cd frontend
npm install
cp .env.example .env.local
```

`.env.local` should point at your **local** backend for day-to-day dev:

```
NEXT_PUBLIC_API_URL=http://localhost:5112
```

Leave `API_PROXY_TARGET` unset — that's only used for the deployed Vercel build.

```
npm run dev        # localhost:3000
npm run typecheck   # tsc --noEmit
npm run lint         # eslint
```

Load [http://localhost:3000](http://localhost:3000) and log in — a successful login proves
frontend → your local backend → shared Supabase all work together. Data you create here is real
and shared with the rest of the team.

**The contract between frontend and backend is the OpenAPI document** the API publishes at
`/swagger/v1/swagger.json`. Don't hand-write duplicate request/response types — generate or copy
them from there, and re-check them whenever a backend PR changes an endpoint shape.

## 5. Git workflow

Work off `main` with short-lived feature branches and PRs — nobody pushes straight to `main`.

1. **Sync before starting anything new:**
   ```
   git checkout main
   git pull
   ```
2. **Branch per feature/fix:**
   ```
   git checkout -b feature/short-description
   ```
3. **Commit small, focused changes.** Write the *why*, not just the *what*.
4. **Push and open a PR against `main`.** Request a review — even a quick look catches
   integration mismatches early, especially on anything crossing the API boundary.
5. **Before merging**, make sure `dotnet build && dotnet test` (backend changes) and
   `npm run typecheck && npm run lint` (frontend changes) pass. There's no CI wired up yet
   (`.github/workflows/` is a placeholder), so this check is on you until that changes.
6. **After merge**, delete the branch, `git checkout main && git pull` before starting the next
   one.

### House rules

- Never commit `.env.local`, real API keys, connection strings, or the signing key.
  `.gitignore` blocks `.env*` and `appsettings.Local.json`, but double-check `git status` before
  pushing anything env-related.
- Keep PRs small and reviewable — a few commits solving one thing beats one commit solving five.
- If your change touches an area the other person owns more of, loop them in before, not after.

## 6. EF Core migrations — now that both of you create them

Previously only one person on this project touched migrations; that's no longer true, so this is
the part most likely to bite you if skipped. The database is **shared**, so two people adding
migrations independently is the one scenario that can genuinely corrupt schema state if done
carelessly.

### The rule: one migration in flight at a time

Before starting work that changes the EF model (adding/renaming a column, entity, index, etc.):

1. **Pull `main` first.** Never branch off a stale checkout when you're about to touch the
   schema.
2. **Say so out loud to the other person** (Slack/DM/whatever) — "adding a migration for X" —
   so you don't both add one in parallel against the same base. This project doesn't have the
   volume of parallel work yet to justify tooling for this; a heads-up is enough.
3. **Add the migration:**
   ```
   cd backend
   $env:DORDAM_DB = "<Supabase session pooler connection string>"
   dotnet ef migrations add <Name> --project src/Dordam.Infrastructure --startup-project src/Dordam.Infrastructure --output-dir Persistence/Migrations
   ```
4. **Apply it locally and verify:**
   ```
   dotnet ef database update --project src/Dordam.Infrastructure --startup-project src/Dordam.Infrastructure
   dotnet test
   ```
5. **Push your branch and open the PR quickly.** Don't sit on an unmerged migration for days —
   it's the thing most likely to conflict the longer it's out there.
6. **Merge to `main` before the next migration starts.** Applying the migration to the shared
   Supabase database is effectively part of the merge — do it right after merging the PR, from
   `main`, so the database and the migrations history table (`__EFMigrationsHistory`) never
   drift from what's in source control.

### If you both add a migration before merging (conflict)

Symptoms: `git pull` on `main` after your own migration is already applied locally shows a
**new** migration file from the other person, and/or `dotnet ef database update` errors because
the migrations history table on Supabase doesn't match what your local migration expects
(commonly a `PendingModelChangesWarning`, a duplicate-column/table error, or your migration's
"down" no longer lining up with the current DB state).

Fix it by making yours the newer one, never by editing history:

1. **Don't touch the database yet.** If you already ran `dotnet ef database update` with your
   migration and the other person's is now also merged to `main`, stop and read the "if you
   already applied yours" note below first.
2. **Remove your local migration files** (safe — nothing else depends on them if they were never
   merged):
   ```
   cd backend
   dotnet ef migrations remove --project src/Dordam.Infrastructure --startup-project src/Dordam.Infrastructure
   ```
   Run it repeatedly if you'd added more than one migration since the last shared point.
3. **Rebase your branch onto the updated `main`:**
   ```
   git fetch origin
   git rebase origin/main
   ```
4. **Re-add your migration** against the now-current model (which already includes the other
   person's change):
   ```
   dotnet ef migrations add <Name> --project src/Dordam.Infrastructure --startup-project src/Dordam.Infrastructure --output-dir Persistence/Migrations
   ```
   EF Core computes the diff from the model that's actually in the code right now, so this
   naturally produces a migration that only contains *your* change, layered on top of theirs.
5. **Apply and verify** as in step 4 above, then push and open your PR.

### If you already applied yours to Supabase before noticing the conflict

This is the one genuinely awkward case, because the shared database now has a migration row
neither of you can just delete without care.

1. **Stop.** Don't apply the other person's migration on top yet.
2. **Talk to them before doing anything else** — this needs coordination, not a unilateral fix.
3. Together, decide the real column/table order: usually keep whichever migration was applied to
   Supabase **first** (chronologically, by walltime) as the base, and regenerate the second one
   against it using the "remove → rebase → re-add" steps above, rather than trying to reorder
   migrations that already ran.
4. If the two migrations touched genuinely unrelated tables, this is usually mechanical and
   low-risk. If they touched the *same* table/column, treat it as a real review item — walk
   through the resulting migration's generated SQL together before applying it, don't just trust
   the diff.

### Why this matters more here than in a typical team project

There's no staging database and no automatic migration-on-deploy — `dotnet ef database update`
against Supabase **is** the deploy step for schema changes (see
[deployment.md](deployment.md)), and it's manual. A bad migration doesn't get caught by CI
(there isn't any yet); it gets caught by whoever's `dotnet run` breaks next. Keeping migrations
small, merged quickly, and communicated ahead of time is what keeps that manual step safe.

## 7. Where things live

```
AI-Business-Co-Pilot/
├── backend/
│   ├── src/
│   │   ├── Dordam.Domain/           entities, enums — no dependencies
│   │   ├── Dordam.Application/      use cases, DTOs, AI prompts, port interfaces
│   │   ├── Dordam.Infrastructure/   EF Core + PostgreSQL, Meta Graph, AI provider, storage
│   │   ├── Dordam.Api/              controllers, webhooks, middleware, Swagger, DI
│   │   └── Dordam.Jobs/             out-of-band processing
│   └── tests/
├── frontend/
│   ├── src/app/          Next.js App Router pages
│   ├── src/components/   shared UI components
│   └── src/lib/api/       typed API client — every backend call goes through here
├── docs/                  architecture, database, api, security, setup, product
└── scripts/               generated SQL
```

Dependency direction in the backend is strictly inward: `Api → Infrastructure → Application →
Domain`. `Application` never references `Infrastructure` — it declares interfaces under
`Common/Interfaces/` that the outer layers implement. See
[docs/architecture/backend-structure.md](../architecture/backend-structure.md) for what belongs
where.

## 8. Useful reading before you start

- [README.md](../../README.md) — product overview, module map, what's built vs. not
- [getting-started.md](getting-started.md) — full backend verification loop, how to exercise
  every module (negotiation, comments, inbox, restock) without a live Facebook Page
- [deployment.md](deployment.md) — how the Railway/Vercel deployment works, only needed if
  you're touching deploy config
- [docs/architecture/backend-structure.md](../architecture/backend-structure.md)

Several flows have deliberate, non-obvious rules baked in — the negotiation floor is enforced in
plain C#, never by the AI; post publishing requires explicit owner approval; tenant isolation
returns 404, not 403, on cross-business access. Skim `getting-started.md`'s verification section
before assuming a behavior is a bug.
