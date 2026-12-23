# Candidate Search Backend API

Multi-tenant candidate search and authentication backend built with **ASP.NET Core (.NET 8)**, **Entity Framework Core 8**, **PostgreSQL 17**, and **JWT authentication**.

## Tech Stack
- .NET 8 / ASP.NET Core Web API
- Entity Framework Core 8 + Npgsql (PostgreSQL 17)
- JWT Bearer Authentication
- xUnit + `WebApplicationFactory` integration tests

## API Endpoints
| Method | Endpoint | Auth | Description |
| :--- | :--- | :---: | :--- |
| `POST` | `/api/auth/register` | No | Register a candidate (`409 Conflict` on duplicate email) |
| `POST` | `/api/auth/login` | No | Authenticate and receive a JWT |
| `GET` | `/api/candidates/me` | Yes | Fetch the authenticated candidate's profile |
| `GET` | `/api/candidates` | Yes | Search tenant-scoped candidates with filters and cursor pagination |

## Setup & Running Locally
1. Ensure **PostgreSQL 17** is running and configure your connection string and JWT settings in `backend/CandidateSearch.Api/appsettings.Development.json`.
2. Apply database migrations:
   ```powershell
   dotnet ef database update --project .\backend\CandidateSearch.Api