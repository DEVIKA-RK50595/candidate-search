# Candidate Search

Candidate search built end to end: registration and login with JWT, a filterable, sortable and paginated search API, and a React + TypeScript UI. Candidates are isolated by tenant.

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core Web API (.NET 8), Entity Framework Core 8 |
| Database | PostgreSQL (developed on 17) |
| Frontend | React 19, TypeScript, Vite 8 |
| Auth | JWT bearer (HMAC-SHA256), ASP.NET Core `PasswordHasher` (PBKDF2) |
| Tests | xUnit, `Microsoft.AspNetCore.Mvc.Testing` |

```
backend/CandidateSearch.Api/     API, EF Core model and migrations
backend/CandidateSearch.Tests/   Integration tests
frontend/                        React app
scripts/seed_candidates.sql      Bulk data for benchmarking
docs/BENCHMARK.md                Benchmark notes
```

## Task status

| Task | Status | Notes |
|---|---|---|
| 1. Registration and login | Done | API only; the UI has no registration screen |
| 2. JWT authentication | Done | |
| 3. Search excluding self | Done | Excluded in the SQL query |
| 4. Age, gender, location filters | Done | |
| 5. Education multi-select | Done | Single query |
| 6–7. Created and last-login date filters | Done | |
| 8. Pagination | Done | Items differ from the sample shape (see Assumptions) |
| 10. Sorting | Done, with a known issue | Never-logged-in candidates sort first on `lastLoginAt desc` |
| 11. React screens | Done, with a known issue | See Troubleshooting for Reset |
| 12. API handling in React | Done | Error messages show the raw response body |
| 13. Scalability | Partial | 100,000-row seed script and one latency run |
| 14. Multi-tenancy | Partial | Concurrent imports not demonstrated |
| 15. Runbook | This document | |

## Setup

### Prerequisites

- .NET 8 SDK
- Node.js 20.19+ or 22.12+
- PostgreSQL 17

Commands are PowerShell, run from the repository root.

### 1. Configure the backend

Connection strings and secrets are not committed. Create `backend/CandidateSearch.Api/appsettings.Development.json` (ignored by git):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=candidate_search;Username=postgres;Password=YOUR_PASSWORD"
  },
  "Jwt": {
    "Issuer": "CandidateSearch",
    "Audience": "CandidateSearchClient",
    "SigningKey": "REPLACE_WITH_A_RANDOM_STRING_OF_AT_LEAST_32_CHARACTERS",
    "ExpiresInSeconds": 3600
  }
}
```

Environment variables also work, for example `$env:ConnectionStrings__DefaultConnection` and `$env:Jwt__SigningKey`. A `.env` file is **not** read by the backend.

### 2. Run the migrations

```powershell
dotnet tool install --global dotnet-ef --version 8.0.11
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet ef database update --project .\backend\CandidateSearch.Api
```

### 3. Create the tenants

The migration creates no tenants, and registration returns `400 Invalid tenant` until one exists. Run this in pgAdmin or `psql`:

```sql
INSERT INTO tenants ("Id", "Name", "Slug", "CreatedAt") VALUES
  (gen_random_uuid(), 'Default Tenant', 'default', now()),
  (gen_random_uuid(), 'Tenant B', 'tenant-b', now())
ON CONFLICT ("Slug") DO NOTHING;
```

### 4. Start the backend

```powershell
dotnet run --project .\backend\CandidateSearch.Api
```

The API listens on `http://localhost:5246`. The launch profile may open a browser at `/weatherforecast`, which does not exist; the 404 is harmless.

### 5. Seed sample users

These accounts are also required by the tests.

```powershell
$users = @(
  @{ email="devika@example.com"; fullName="Devika"; tenantSlug="default" },
  @{ email="nani@example.com"; fullName="Nani"; tenantSlug="default" },
  @{ email="tenantb.candidate@example.com"; fullName="Tenant B Candidate"; tenantSlug="tenant-b" }
)
foreach ($u in $users) {
  $body = $u + @{ password="Password@123"; dateOfBirth="2000-05-15"; gender="Female"; location="Kerala"; education="B.Tech" }
  Invoke-RestMethod -Method Post -Uri http://localhost:5246/api/auth/register -ContentType "application/json" -Body ($body | ConvertTo-Json)
}
```

### 6. Start the frontend

```powershell
cd frontend
npm ci
npm run dev
```

Open `http://localhost:5173` and sign in as `devika@example.com` / `Password@123`. To use another API address, set `VITE_API_BASE_URL` in `frontend/.env.local`. CORS allows only `http://localhost:5173`.

### 7. Run the tests

```powershell
dotnet test .\backend\CandidateSearch.sln
```

These are integration tests against the configured database. Complete steps 1–3 and 5 first.

## API

| Method | Route | Auth | Purpose |
|---|---|---|---|
| POST | `/api/auth/register` | No | Create a candidate; returns a token (`201`) |
| POST | `/api/auth/login` | No | Return a token and update the last-login time |
| GET | `/api/candidates/search` (also `/api/candidates`) | Yes | Search candidates |
| GET | `/api/candidates/me` | Yes | Current candidate's profile |

**Register** takes `email`, `password`, `fullName`, `dateOfBirth`, `gender`, `location`, `education` and optional `tenantSlug`. Passwords need at least 8 characters with a letter, a number and a special character. Invalid input returns `400`; a duplicate email in the same tenant returns `409`.

**Login** takes `email`, `password` and optional `tenantSlug`, and returns `{ "token": "...", "expiresIn": 3600 }`. A wrong email and a wrong password both return the same `401`.

Send the token as `Authorization: Bearer <token>`. Issuer, audience, signature and lifetime are validated, with zero clock skew.

### Search parameters

All are optional.

| Parameter | Behaviour |
|---|---|
| `minAge`, `maxAge` | Inclusive age in whole years |
| `minDob`, `maxDob` | Inclusive date-of-birth bounds |
| `gender` | Exact, case-sensitive match |
| `location` | Case-insensitive "contains" |
| `education` | Comma-separated; matches any value exactly, e.g. `B.Tech,M.Tech,MBA` |
| `search` | Case-insensitive "contains" on name or email |
| `createdFrom`, `createdTo` | Inclusive dates (`YYYY-MM-DD`, UTC days) |
| `lastLoginFrom`, `lastLoginTo` | Inclusive dates (UTC days) |
| `sortBy` | `createdAt` (default), `lastLoginAt`, `age` |
| `sortOrder` | `desc` (default), `asc` |
| `page`, `pageSize` | Defaults 1 and 20; `pageSize` is capped at 100 |

The response contains `items`, `page`, `pageSize`, `totalCount`, `hasMore` and two `nextCursor*` fields. Pagination uses `page`; cursor parameters are not implemented.

## Benchmarking (Task 13)

### Generate data

1. Make sure at least one candidate exists (setup step 5). The script copies an existing password hash, and **inserts no candidates into an empty table**.
2. Run `scripts/seed_candidates.sql`. It adds 100,000 rows to the `bench-tenant` tenant.
3. Sign in as `bench_1@example.com` with `tenantSlug` `bench-tenant`. The password is that of the account whose hash was copied (`Password@123` if you used step 5).

For larger sizes, change `generate_series(1, 100000)` to `1000000` or `10000000`. Re-running skips existing emails.

### Measure search latency

```powershell
$login = @{ email="bench_1@example.com"; password="Password@123"; tenantSlug="bench-tenant" } | ConvertTo-Json
$token = (Invoke-RestMethod -Method Post -Uri http://localhost:5246/api/auth/login -ContentType "application/json" -Body $login).token
$url = "http://localhost:5246/api/candidates/search?education=B.Tech,M.Tech&location=Kerala&page=1&pageSize=20"
$ms = 1..50 | ForEach-Object {
  (Measure-Command { Invoke-RestMethod -Uri $url -Headers @{ Authorization = "Bearer $token" } }).TotalMilliseconds
} | Sort-Object
"avg: {0:N2} ms, p95: {1:N2} ms" -f ($ms | Measure-Object -Average).Average, $ms[47]
```

### Recorded result

| Dataset | Scenario | Samples | Average | P95 | Errors |
|---|---|---|---|---|---|
| Seeded database (row count not recorded) | `education=B.Tech,M.Tech`, `location=Kerala`, page 1, size 20 | 50 | 6.25 ms | 7.51 ms | 0 |

Environment: Windows, PostgreSQL 17, .NET 8. CPU, RAM and storage were not recorded.

**Not measured:** 1 million and 10 million rows, concurrent inserts, requests per second, insertion rate, and other filter, sort and deep-page scenarios. The figure above should not be read as performance at scale.

### Expected bottlenecks (from reading the code, not measured)

- Every search runs an exact `COUNT` over all matches.
- `location` and `search` use "contains" on lower-cased text, which B-tree indexes cannot serve. A trigram (`pg_trgm`) index would help.
- Deep pages get slower because of `OFFSET`.

## Multi-tenancy (Task 14)

**Approach:** shared database and shared tables, with a `TenantId` column on `candidates`.

- The token carries a `tenant_id` claim. An EF Core global query filter applies it to candidate queries, so request parameters cannot change the tenant.
- Email is unique per tenant (`TenantId`, `Email`).
- Indexes lead with `TenantId`.
- Register and login bypass the filter and scope by tenant slug.

**Why:** one schema and one set of migrations, with little code per query. **Limits:** isolation depends on the application; the filter is off when a request has no tenant claim; raw SQL bypasses it. PostgreSQL Row-Level Security would add enforcement in the database.

Anyone who knows a tenant slug can register into that tenant. There are no invitations or admin approval.

The UI does not send `tenantSlug`, so it signs in to the `default` tenant only.

### Verify isolation

After setup step 5:

```powershell
function Get-Token($email, $tenant) {
  $b = @{ email=$email; password="Password@123"; tenantSlug=$tenant } | ConvertTo-Json
  (Invoke-RestMethod -Method Post -Uri http://localhost:5246/api/auth/login -ContentType "application/json" -Body $b).token
}
$a = Get-Token "devika@example.com" "default"
$b = Get-Token "tenantb.candidate@example.com" "tenant-b"
(Invoke-RestMethod -Uri "http://localhost:5246/api/candidates/search?pageSize=100" -Headers @{Authorization="Bearer $a"}).items.email
(Invoke-RestMethod -Uri "http://localhost:5246/api/candidates/search?pageSize=100&search=devika" -Headers @{Authorization="Bearer $b"}).totalCount
```

Expected: the first list has no `tenant-b` or `bench-tenant` accounts, and the second count is `0`.

The test `CandidatesSearch_ExcludesSelfAndOtherTenantCandidates` covers search results. There is no endpoint that fetches another candidate by id. **Isolation during concurrent imports has not been tested**, and there is no import feature beyond the SQL seed script.

## Troubleshooting

| Problem | Cause and fix |
|---|---|
| Startup fails with a null argument error in `Program.cs` | `Jwt:SigningKey` is missing; see step 1 |
| Database connection errors | Check `ConnectionStrings:DefaultConnection` and that PostgreSQL is running |
| `400 Invalid tenant` | Create the tenants (step 3) |
| Seed script reports no candidate rows | Register one user first (step 5) |
| Browser requests blocked by CORS | Run the frontend on port 5173 |
| Tests return `401` or cannot find `nani@example.com` | Create the sample users (step 5). The `nani` check also needs that account among the newest 20 matches |

### Known issues

- **Reset** clears the fields but re-runs the search with the previous filters. Press **Search** afterwards.
- `sortBy=lastLoginAt&sortOrder=desc` lists never-logged-in candidates first, because PostgreSQL sorts nulls first in descending order.
- Login and search errors display the raw JSON response.
- `frontend/src/App.css` is not imported, so its styles do not apply.
- The `limit` parameter has no effect at the default `pageSize`, although some tests pass it.

## Assumptions

- A candidate is the user account: registration collects the profile.
- Candidates who have never logged in do not match any last-login date filter.
- The API returns `fullName` and `dateOfBirth` rather than `name` and `age`; the UI calculates age. `createdAt` and `lastLoginAt` are full timestamps.
- Education and gender are free text in the database; the UI offers fixed choices.
- A request with no `tenantSlug` uses `default`.

## Trade-offs

| Choice | Benefit | Cost | Alternative |
|---|---|---|---|
| EF Core | Composable filters, migrations | Less control over SQL | Dapper |
| Page/offset pagination | Matches the brief, simple page controls | Slow deep pages | Keyset pagination |
| Shared-table tenancy | Simple to run | Isolation enforced in code | Schema or database per tenant, Row-Level Security |
| Token in `localStorage` | Survives reloads | Readable by injected scripts | `HttpOnly` cookie |

## Incomplete work and next steps

1. Benchmark at 1M and 10M rows under concurrent inserts with a load tool, and record hardware.
2. Add a concurrent multi-tenant import test.
3. Fix the known issues above and return the sample response shape.
4. Seed tenants in a migration and make tests create their own data.
5. Add search query tests, Swagger, `docker-compose.yml` and refresh tokens.

## Time spent

_TODO: add the actual number of hours._

## AI usage

_TODO: list the AI tools used, what they helped with, and which parts you reviewed, tested and verified yourself._
