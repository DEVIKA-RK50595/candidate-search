# Scalability & Benchmarking Report (Task 13)

## Environment
- **OS:** Windows
- **Database:** PostgreSQL 17
- **Backend:** ASP.NET Core (.NET 8), Entity Framework Core
- **API Base URL:** `http://localhost:5246`
- **Hardware:** *(Add your CPU, RAM, and SSD details from Windows Settings → System → About)*

## Reproducing the Benchmark
1. Seed `bench-tenant` and test candidates using `scripts/seed_candidates.sql` in pgAdmin 4.
2. Start the backend API:
   ```powershell
   dotnet run --project .\backend\CandidateSearch.Api
   ## Results

| Dataset Size | Scenario | Samples | Avg Latency | P95 Latency | Notes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| Seeded `candidate_search` DB (`bench-tenant` + tenants) | Filtered search (`education=B.Tech,M.Tech`, `location=Kerala`, `page=1`, `pageSize=20`) | 50 | 6.25 ms | 7.51 ms | Port `5246`, 0 errors/timeouts; EF Core global tenant filter active |