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
scripts/verify_tenant_isolation.ps1  Concurrent registration and isolation check
docs/BENCHMARK.md                Benchmark notes
docs/bench-logs/                 Timing, load and isolation logs
```

## Task status

| Task | Status | Notes |
|---|---|---|
| 1. Registration and login | Done | API only; the UI has no registration screen |
| 2. JWT authentication | Done | |
| 3. Search excluding self | Done | Excluded in the SQL query |
| 4. Age, gender, location filters | Done | |
| 5. Education multi-select | Done | Normalized matching (case, dots, spaces, and hyphens ignored); e.g. BTech matches B.Tech |
| 6–7. Created and last-login date filters | Done | |
| 8. Pagination | Done | Items differ from the sample shape (see Assumptions) |
| 10. Sorting | Done | Never-logged-in candidates sort last on `lastLoginAt`, in both orders |
| 11. React screens | Done | Reset clears filters and searches again with the defaults |
| 12. API handling in React | Done | Error messages show the raw response body |
| 13. Scalability | Done (100k local) | Timings and mixed search/insert load in `docs/bench-logs/`; 1M and 10M not run |
| 14. Multi-tenancy | Done | Isolation script, its log and a concurrent `COPY` staging log |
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

These are integration tests against the configured database. Complete steps 1–3 and 5 first. All 8 tests passed in a local run.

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
| `education` | Comma-separated; matches any value, ignoring case, dots, spaces and hyphens, e.g. `BTech,MTech,MBA` |
| `search` | Case-insensitive "contains" on name or email |
| `createdFrom`, `createdTo` | Inclusive dates (`YYYY-MM-DD`, UTC days) |
| `lastLoginFrom`, `lastLoginTo` | Inclusive dates (UTC days) |
| `sortBy` | `createdAt` (default), `lastLoginAt`, `age`; candidates with no login come last for `lastLoginAt` |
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

### Results

Local runs on 26 December 2026 with 100,000 rows seeded in `bench-tenant`.

**Search latency** ([`search_100k.txt`](docs/bench-logs/search_100k.txt), scenario names as logged):

| Scenario | Average | P95 |
|---|---|---|
| `sort_created_desc` | 15.65 ms | 26.85 ms |
| `sort_age_asc` | 19.18 ms | 35.42 ms |
| `deep_page_500` | 43.38 ms | 58.45 ms |
| `filter_page1` | 119.99 ms | 148.10 ms |
| `sort_lastLogin` | 145.28 ms | 194.40 ms |
| `search_term` | 587.54 ms | 707.60 ms |

**Load** ([`load_summary.txt`](docs/bench-logs/load_summary.txt)):

| Run | Search throughput | Search latency | Insert rate | Errors |
|---|---|---|---|---|
| Search only (`education=B.Tech`, page 1, 4 workers, 20 s) | 29 requests/s (583 requests) | Not recorded | — | 0 |
| Search during inserts (about 15 s) | 21.16 requests/s (320 requests) | avg 140.21 ms, p95 192.74 ms | 4.58 inserts/s (69 inserts) | 0 search, 0 insert |

**Environment:** Windows, PostgreSQL 17, .NET 8, 12th Gen Intel Core i5-1235U, 7.7 GB RAM, `C:` drive 152.3 GB (16.8 GB free).

**1M and 10M rows:** not run. The test laptop's 7.7 GB of RAM and 16.8 GB of free disk set the ceiling for this work, so 100,000 rows is the largest volume tested. Nothing here shows behaviour beyond it.

**Reproducibility limits:** the scripts that produced the two timing logs are not in the repository, and the logs do not record sample counts for the latency scenarios. The command above reproduces one filtered-search measurement, not the full set.

### Seeded volume

Row counts from pgAdmin after running the seed script:

| Tenant | Candidates |
|---|---|
| `bench-tenant` | 100,000 |
| `default` | 7 |
| `tenant-b` | 6 |

### Query plan

`EXPLAIN (ANALYZE, BUFFERS)` for a hand-written query on the `default` tenant (location contains `kerala`, newest first, `LIMIT 20`), run when that tenant held 2 candidates:

```
Limit  (cost=8.30..16.33 rows=1 width=1214) (actual time=1.384..1.395 rows=2 loops=1)
  Buffers: shared hit=4
  InitPlan 1
    ->  Index Scan using "IX_tenants_Slug" on tenants
          Index Cond: (("Slug")::text = 'default'::text)
  ->  Index Scan using ix_candidates_tenant_created on candidates c
        Index Cond: ("TenantId" = (InitPlan 1).col1)
        Filter: (lower(("Location")::text) ~~ '%kerala%'::text)
```

This is an excerpt. It shows the tenant index in use and location applied as a filter. A plan on so few rows does not predict the plan at 100,000 rows.

### Bottlenecks

The timings above are measured; the causes are inferred from the code and were not confirmed with query plans at 100,000 rows.

- `search_term` is the slowest. It uses "contains" on lower-cased name and email, which B-tree indexes cannot serve. A trigram (`pg_trgm`) index would help.
- `sort_lastLogin` orders by whether a login exists, then by date. No index matches that order.
- Education matching normalizes the stored value in the query, so the education index cannot be used. An indexed normalized column would fix this.
- Every search also runs an exact `COUNT`, and deep pages pay for `OFFSET`.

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

The test `CandidatesSearch_ExcludesSelfAndOtherTenantCandidates` covers search results. There is no endpoint that fetches another candidate by id.

### Concurrent registration check

With the API running and both tenants created:

```powershell
.\scripts\verify_tenant_isolation.ps1
```

The script registers one user in `default` and one in `tenant-b` in parallel, then searches as each. The recorded run ([`tenant_isolation.txt`](docs/bench-logs/tenant_isolation.txt)) passed with 0 cross-tenant leaks.

### Concurrent COPY check

[`concurrent_copy.txt`](docs/bench-logs/concurrent_copy.txt) records two `COPY` jobs, one per tenant. Each staged 2 rows with 0 rows carrying the wrong tenant, then rolled back.

**Limits:** this checks staging only, not committed imports into `candidates` or large files, and the SQL for these jobs is not in the repository. There is no import feature in the API.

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

- Error banners show the raw response text rather than a readable summary.
- There is no registration screen; use the API.
- `frontend/src/App.css` is not imported, so its styles do not apply.
- The `limit` parameter has no effect at the default `pageSize`, although some tests pass it.

## Assumptions

- A candidate is the user account: registration collects the profile.
- Candidates who have never logged in do not match any last-login date filter, and sort last by last login in both directions.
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

1. Benchmark 1M and 10M rows on larger hardware.
2. Commit the latency, load and `COPY` scripts so every log can be reproduced.
3. Add a trigram index and a normalized education column, then re-measure.
4. Extend the concurrent import test to large, committed `COPY` jobs.
5. Fix the known issues above and return the sample response shape.
6. Seed tenants in a migration and make tests create their own data.
7. Add search query tests, Swagger, `docker-compose.yml` and refresh tokens.

## Time spent

Approx. 20 hours across backend/frontend implementation, debugging (`lastLoginAt` null-safe sorting and `SearchView` reset behavior), PostgreSQL 17 verification (`EXPLAIN (ANALYZE, BUFFERS)`, row-count checks, and the 100k `bench-tenant` seed), multi-tenant isolation checks, and documentation updates.

## AI usage

Used AI tools such as Gemini and ChatGPT for code review, debugging `lastLoginAt` ordering and React reset state, interpreting query plans, and drafting/structuring `README.md` and `docs/BENCHMARK.md` notes. Claude was also used to review the repository and draft and update `README.md`. All backend integration tests (`dotnet test`), frontend builds, SQL queries, 100k benchmark runs, and cross-tenant isolation checks were executed, reviewed, and verified locally.
