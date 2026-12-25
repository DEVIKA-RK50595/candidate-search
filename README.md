# Candidate Search Application

A full-stack Candidate Search application built with **ASP.NET Core**, **PostgreSQL (Entity Framework Core)**, and **React (Vite + TypeScript)**.

## Features

- **Authentication:** JWT-based login (`/api/auth/login`) and protected candidate endpoints (`/api/candidates/me`, `/api/candidates`).
- **Self-Exclusion:** Logged-in candidates are automatically excluded from search results and total counts.
- **Filtering & Sorting:**
  - Multi-select education filter (e.g., `B.Tech,M.Tech`)
  - Age range (`minAge`, `maxAge`) and DOB bounds
  - Gender and case-insensitive location search
  - `createdAt` and `lastLoginAt` date ranges
  - Dynamic sorting (`createdAt`, `lastLoginAt`, `age`) in ascending or descending order
- **Pagination:** Page-based pagination with accurate `totalCount` computed prior to paging.
- **Frontend UI:** Responsive React/TypeScript search view with automatic age calculation from `dateOfBirth`.

## Tech Stack

- **Backend:** ASP.NET Core (.NET 8), Entity Framework Core, PostgreSQL
- **Frontend:** React, Vite, TypeScript
- **Testing:** xUnit, `Microsoft.AspNetCore.Mvc.Testing`

## Getting Started

### Prerequisites
- .NET 8 SDK
- Node.js & npm
- PostgreSQL 17

### 1. Run the Backend
```powershell
dotnet run --project .\backend\CandidateSearch.Api