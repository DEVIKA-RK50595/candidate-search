# Scalability and Benchmarking Report (Task 13)

Local runs on 26 December 2026. The largest volume tested is **100,000 candidates**.

## Environment

| Item | Value |
|---|---|
| CPU | 12th Gen Intel Core i5-1235U |
| RAM | 7.7 GB |
| Storage | `C:` drive, 152.3 GB total, 16.8 GB free |
| OS | Windows |
| Database | PostgreSQL 17 |
| Backend | ASP.NET Core (.NET 8), Entity Framework Core |
| API base URL | `http://localhost:5246` |

## Data

`scripts/seed_candidates.sql` adds candidates to `bench-tenant`. Row counts after seeding:

| Tenant | Candidates |
|---|---|
| `bench-tenant` | 100,000 |
| `default` | 7 |
| `tenant-b` | 6 |

## Search latency

Source: [`search_100k.txt`](bench-logs/search_100k.txt). Scenario names are as logged; sample counts were not logged.

| Scenario | Average | P95 |
|---|---|---|
| `sort_created_desc` | 15.65 ms | 26.85 ms |
| `sort_age_asc` | 19.18 ms | 35.42 ms |
| `deep_page_500` | 43.38 ms | 58.45 ms |
| `filter_page1` | 119.99 ms | 148.10 ms |
| `sort_lastLogin` | 145.28 ms | 194.40 ms |
| `search_term` | 587.54 ms | 707.60 ms |

## Load

Source: [`load_summary.txt`](bench-logs/load_summary.txt).

### Search only

`GET /api/candidates/search?education=B.Tech&page=1&pageSize=20`, 4 workers, 20 s target (20.11 s actual).

- 583 successful requests, 0 errors
- About 29 requests per second
- Latency not recorded

### Search during concurrent inserts

| Metric | Result |
|---|---|
| Search throughput | 21.16 requests/s (320 successful, 0 errors, 15.12 s) |
| Search latency | avg 140.21 ms, p95 192.74 ms |
| Insertion rate | 4.58 inserts/s (69 successful, 0 errors, 15.06 s) |

The two load runs do not establish how much inserts slow down search, because the search-only run recorded no latency.

## Reproducing

1. Follow the setup steps in the [README](../README.md) and register the sample users.
2. Run `scripts/seed_candidates.sql` in pgAdmin. It needs at least one existing candidate, whose password hash it copies.
3. Start the API:

```powershell
dotnet run --project .\backend\CandidateSearch.Api
```

4. In a second terminal, time one filtered search (50 samples):

```powershell
$login = @{ email="bench_1@example.com"; password="Password@123"; tenantSlug="bench-tenant" } | ConvertTo-Json
$token = (Invoke-RestMethod -Method Post -Uri http://localhost:5246/api/auth/login -ContentType "application/json" -Body $login).token
$url = "http://localhost:5246/api/candidates/search?education=B.Tech,M.Tech&location=Kerala&page=1&pageSize=20"
$ms = 1..50 | ForEach-Object {
  (Measure-Command { Invoke-RestMethod -Uri $url -Headers @{ Authorization = "Bearer $token" } }).TotalMilliseconds
} | Sort-Object
"avg: {0:N2} ms, p95: {1:N2} ms" -f ($ms | Measure-Object -Average).Average, $ms[47]
```

The scripts that produced the logged latency and load figures are not in the repository, so the command above does not reproduce the full set.

## Bottlenecks

Timings are measured. Causes are inferred from the code and were not confirmed with query plans at 100,000 rows.

| Observation | Likely cause | Improvement |
|---|---|---|
| `search_term` is slowest | "Contains" on lower-cased name and email cannot use B-tree indexes | Trigram (`pg_trgm`) index |
| `sort_lastLogin` is slower than other sorts | No index matches the ordering (has login, then date) | Index matching the sort order |
| Education filtering cannot use its index | The stored value is normalized inside the query | Indexed normalized column |
| Cost grows with matches and page depth | Exact `COUNT` on every search, and `OFFSET` | Keyset pagination, cached or estimated counts |

## Limitations

- 1 million and 10 million rows were not run. The 7.7 GB of RAM and 16.8 GB of free disk set the ceiling for this work.
- The load runs were short (about 15–20 s).
- Results for 100,000 rows should not be extrapolated to larger volumes.
