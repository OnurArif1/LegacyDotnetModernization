# Stock Orders: from .NET Framework 4.8 to .NET 10 and Vue 3

[![CI](https://github.com/OnurArif1/LegacyDotnetModernization/actions/workflows/ci.yml/badge.svg)](https://github.com/OnurArif1/LegacyDotnetModernization/actions/workflows/ci.yml)

The same small stock and order application, built twice:

- [`/legacy`](legacy) is an ASP.NET MVC 5 application on .NET Framework 4.8, with Entity Framework 6, Razor and jQuery.
- [`/modern`](modern) is an ASP.NET Core API on .NET 10 with EF Core, and a Vue 3 and TypeScript front end.

Both have the same features, business rules and database schema, so they can be compared directly. The legacy
application was written for this repository in the style of its time. All data is fictional. Built with AI-assisted tools.

| Legacy | Modern |
|---|---|
| ![Product list in the legacy application](docs/screenshots/legacy-products.png) | ![Product list in the modern application](docs/screenshots/modern-products.png) |

## What it does

- Lists 6,000 products and 25,000 orders with paging, and searches products by name or SKU.
- Creates orders with several products, and cancels them.
- Has two roles. Staff can work with orders. Admins can also add and edit products.

The interesting part is the stock rule: simultaneous orders must never sell more than there is, and cancelling an order
twice must not return its stock twice. Integration tests check both with parallel requests on a real SQL Server.

## Results

Median of five runs on one laptop with 16 simultaneous users:

| Page | Legacy requests/s | Modern requests/s | Legacy median | Modern median |
|---|---:|---:|---:|---:|
| Product list | 1,445 | 3,727 | 8.0 ms | 4.0 ms |
| Order list | 1,419 | 2,279 | 10.7 ms | 6.6 ms |
| Product search | 282 | 332 | 52.2 ms | 46.5 ms |

The legacy application returns finished HTML and the API returns JSON, so the two do not do identical work. Not every gain
needs a migration either: changing one legacy query made its order list about 2.5 times as fast across all pages. Read
[docs/benchmarks.md](docs/benchmarks.md) for the method, the limits and all results before quoting these numbers.

## Documentation

- [Migration notes](docs/migration-notes.md): what changed, what stayed the same, and what needed attention
- [Benchmarks](docs/benchmarks.md): method, results and how to repeat them

## Running it

Requirements:

- Windows, because the legacy application needs .NET Framework 4.8 and IIS Express 10
- Docker Desktop, for SQL Server 2022
- .NET SDK 10
- Node.js 22.12 or later
- For the legacy build: Visual Studio or Build Tools with the web workload, or JetBrains Rider

Run the commands in PowerShell from the root of the repository. If Windows blocks the scripts, run
`Set-ExecutionPolicy -Scope Process Bypass` first; it only affects that window.

### 1. Database

```powershell
.\scripts\setup-database.ps1
```

This starts SQL Server, creates one database per application and fills both with the same data. It also writes `.env`
with random passwords. The users are `admin` and `staff`; look up their passwords in `.env`.

### 2. Legacy application

```powershell
.\scripts\build-legacy.ps1
.\scripts\run-legacy.ps1      # http://localhost:8048
```

### 3. Modern application

```powershell
.\scripts\publish-modern.ps1
.\scripts\run-modern.ps1      # http://localhost:5080
```

For development, run the API and the Vite server in two windows instead:

```powershell
dotnet run --project modern/api
```

```powershell
cd modern/web
npm install
npm run dev                   # http://localhost:5173
```

In development the API describes itself at `http://localhost:5080/openapi/v1.json`.

## Tests

The database container must be running. The tests create their own temporary database and delete it afterwards.

```powershell
dotnet test --solution modern/StockOrders.slnx
```

`scripts/smoke-legacy.ps1` checks the same rules in a running legacy application. It adds data, so run
`.\scripts\setup-database.ps1 -Recreate` afterwards. That command resets **both** databases.

GitHub Actions builds the API and the web application and runs the integration tests. The legacy application is not
built there.

## Structure

```text
database/   Schema and sample data, shared by both applications
legacy/     ASP.NET MVC 5 application
modern/
  api/      ASP.NET Core API
  tests/    Integration tests
  web/      Vue 3 application
scripts/    Setup, build, run and benchmark scripts
docs/       Migration notes and benchmarks
```
