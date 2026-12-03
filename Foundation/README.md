# Database migrations (SQL Server)

T-SQL scripts for the Healing Hideaway database, shared by the Rust kiosk and the .NET 10 Blazor website. Design and reasoning: `docs/database.md`.

**These scripts are the source of truth for the schema** (database-first). The website's DbUp project runs them; the kiosk never changes the schema; EF Core classes are scaffolded from the result.

| File | What it does |
|---|---|
| `V1__schema.sql` | Schemas `hh` and `hh_history`, every table, constraint and index |
| `V2__views_and_procedures.sql` | Staff views, history views (in Central time), `usp_create_booking` (replaced in V4), `usp_record_payment`, `usp_purge_expired`, and the `hh_app` role |
| `V3__seed.sql` | Placeholder menu, hours, booking rules, business name, home page text, search listing. Prices are empty (`[PRICE]`) |
| `V4__open_times.sql` | `fn_day_slots` and `fn_month_days` (open times for both apps), and `usp_create_booking` checking the start time is an open slot |
| `dev/sample-data.sql` | **`healing_hideaway_dev` only.** Avery Example, Jordan Sample, Riley Test with past visits and notes |

Requires SQL Server 2019 or later; the business runs **SQL Server 2025**. Scripts are split into batches with `GO`: DbUp handles that, as do `sqlcmd`, SSMS and Azure Data Studio.

## Databases and logins (on the existing server)

The SQL Server 2025 server already exists on the business network. Create these once, as an administrator:

```sql
-- Databases
CREATE DATABASE healing_hideaway;       -- real use
CREATE DATABASE healing_hideaway_dev;   -- building and testing

-- Logins (use long random passwords; store them outside the repo)
CREATE LOGIN hh_deploy WITH PASSWORD = '<deploy password>';   -- runs migrations
CREATE LOGIN pos_web   WITH PASSWORD = '<web password>';      -- Blazor website
CREATE LOGIN pos_kiosk WITH PASSWORD = '<kiosk password>';    -- Rust kiosk
```

In **each** database:

```sql
CREATE USER hh_deploy FOR LOGIN hh_deploy;
ALTER ROLE db_owner ADD MEMBER hh_deploy;
```

Then run the migrations (below), and after V2 has created the `hh_app` role, in each database:

```sql
CREATE USER pos_web   FOR LOGIN pos_web;
CREATE USER pos_kiosk FOR LOGIN pos_kiosk;
ALTER ROLE hh_app ADD MEMBER pos_web;
ALTER ROLE hh_app ADD MEMBER pos_kiosk;
```

`hh_app` can read and write data in `hh`, read `hh_history`, and run the procedures and functions. It can't change tables.

## Running the migrations

**Normal way:** the website repo's DbUp project, `HealingHideaway.Migrations`, with the deploy login:

```bash
dotnet run --project src/HealingHideaway.Migrations -- \
  --connection "Server=<sql-server>,1433;Database=healing_hideaway_dev;User Id=hh_deploy;Password=<deploy password>;Encrypt=true"
# Add --dev-sample-data to also load dev/sample-data.sql (refused unless the database name ends in _dev)
```

DbUp records which scripts have run (table `dbo.SchemaVersions`), so running it again only applies new scripts.

**By hand** (same result, no record table):

```bash
for f in V1__schema.sql V2__views_and_procedures.sql V3__seed.sql V4__open_times.sql; do
  sqlcmd -S <sql-server> -U hh_deploy -P '<deploy password>' -d healing_hideaway_dev -b -i "migrations/$f" || break
done
```

**No access to the server** (e.g. a cloud build agent): run SQL Server 2025 in a container and point the same commands at it:

```bash
docker run -d --name hh-sql -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD='<sa password>' \
  -p 1433:1433 mcr.microsoft.com/mssql/server:2025-latest
```

## Connecting

- **Encryption on** (`Encrypt=true`). On the private network the server's certificate may be self-signed: install it as trusted on the kiosk and the web host. Don't use `TrustServerCertificate=true` outside a throwaway container.
- **Port 1433 is never open to the internet.**
- Connection strings live outside the repo: a root-only file on the kiosk (like `HH_STAFF_PIN`), user secrets or environment variables for the website.

## Rules for new migrations

- **Never edit a script that has run on `healing_hideaway`.** Add `V5__…`, `V6__…`. (Until the first real run, fixing V1–V4 in place is fine.)
- Times are `DATETIMEOFFSET(0)` in **Central time** (`-06:00` / `-05:00`); a CHECK rejects other offsets.
- Money is `BIGINT` cents.
- Content tables that need change history: add the `valid_from` / `valid_to` period columns and `WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = hh_history.<name>))`, plus `updated_at` / `updated_by`.
- Rules both apps rely on go in SQL (function or procedure), not in one app.
- After a new script, re-scaffold the EF Core classes and update the kiosk's `MssqlStore` if it uses the changed objects.
