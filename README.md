# Healing Hideaway — Website & Database

.NET 10 Blazor Web App and SQL Server 2025 migrations for **Healing Hideaway**.
The Rust office kiosk lives in a separate repository and shares the same SQL Server database.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/) (`dotnet --version` shows `10.x`)
- SQL Server 2025 (or 2019+) on the business network (or local container for dev/test)
- `sqlcmd` (optional, for manual SQL commands)

## Databases and logins

1. Create `healing_hideaway_dev` and `healing_hideaway_test` (and `healing_hideaway` for production) plus logins `hh_deploy` and `pos_web` as described in [Foundation/migrations/README.md](Foundation/migrations/README.md).
2. Copy [`.env.example`](.env.example) to `.env` (gitignored) and fill in your server, passwords, and `;TrustServerCertificate=true` if using a self-signed dev cert.

## Running migrations & sample data

```powershell
# Apply V1-V4 and load dev sample clients/visits (only allowed on *_dev or *_test)
dotnet run --project src/HealingHideaway.Migrations -- --dev-sample-data
```

## Creating the staff user

```powershell
dotnet run --project src/HealingHideaway.Migrations -- --create-staff-user
```

## Running the website

```powershell
dotnet run --project src/HealingHideaway.Web
```

- **Unpriced bookings in Development:** `appsettings.Development.json` sets `HH_ALLOW_UNPRICED=true` so seeded `[PRICE]` treatments can be booked locally. Outside Development, prices must be set (> $0).
- **Editing site content:** Sign in at `/staff/sign-in` and open the **Website** section (`/staff/site`) to edit services & prices, business details, policies, about/photos, and search/Google settings. Weekly hours are managed in `/staff/schedule` (database-backed).

## Running tests

```powershell
dotnet test HealingHideaway.slnx -m:1
```

Tests run against `healing_hideaway_test` (`HH_TEST_CONNECTION` in environment or `.env`), rebuilding the schema cleanly before running.
