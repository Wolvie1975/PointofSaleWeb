# Healing Hideaway: Database Design (SQL Server)

_Written Mon Nov 30, 2026; updated Wed Dec 2 (two apps on one database: Rust kiosk and .NET 10 Blazor website; open times moved into SQL, V4). Scripts: `claude/migrations/` in this project (setup steps in `claude/migrations/README.md`). They belong in `migrations/` of https://github.com/Wolvie1975/PointofSale, with this page as `docs/database.md`; not committed yet. **Not yet run against a real SQL Server**: the website build's first step runs them on the development database and fixes anything that fails._

One SQL Server 2025 server, **already running on the business network** (Dec 2), hosts the database. The scripts need 2019 or later. It serves two applications:

- **The kiosk:** the Rust touch-screen app on the office computer (Tauri), connected **directly** to SQL Server.
- **The website:** a **.NET 10 Blazor Web App** (public pages, staff area, Website admin), connected directly to the same database.

There is no API between them. The database is the shared contract, so the rules both apps must agree on live in it.

## Decisions

| Topic | Decision |
|---|---|
| Engine | Microsoft SQL Server 2025 (scripts use only 2019+ features: temporal tables, `AT TIME ZONE`, `CREATE OR ALTER`) |
| **Applications** | **Dec 2:** Rust kiosk and .NET 10 Blazor website, each connected directly. Neither calls the other |
| **Schema ownership** | **Database-first (Dec 2).** The SQL scripts in `migrations/` are the source of truth. The .NET side runs them with **DbUp**; the Rust kiosk never changes the schema. EF Core is used for data access only (entities scaffolded from the database), not EF Core migrations. Once a script has run anywhere real, it's never edited: changes are new numbered scripts |
| **Shared rules** | **Dec 2:** open times (grid, hours, lunch, notice, time between clients, bookings, blocks, how far ahead) are computed in SQL by `hh.fn_day_slots` / `hh.fn_month_days`, and `hh.usp_create_booking` checks them again inside its transaction. Both apps call these instead of computing open times themselves, so they can't disagree. `kiosk-core`'s Rust availability code becomes a reference implementation and test oracle |
| **Logins** | **Dec 2:** one login per app, `pos_kiosk` and `pos_web`, both in the `hh_app` role (read/write data, run procedures, no DDL). A separate deploy login (`db_owner`) runs migrations. Separate logins show which app made a change and let either be cut off alone |
| **Time zone** | **Central time, stored with its offset** (Nov 30). `DATETIMEOFFSET(0)`, e.g. `2026-12-05 10:00:00 -06:00`. A CHECK rejects other offsets on booking and block times. Rust converts with `chrono-tz` (`America/Chicago`); .NET uses `DateTimeOffset` with `TimeZoneInfo.FindSystemTimeZoneById("America/Chicago")` |
| Automatic history times | SQL Server keeps temporal history periods in **UTC**; the `hh.v_*_history` views show them in Central |
| **Encryption at rest** | **None for now** (Nov 30). TDE can be added later with no schema or code changes; encrypting notes needs a one-time migration; encrypting client name/phone/email would limit search to exact matches |
| **Server and databases** | **Dec 2:** the SQL Server 2025 server already exists on the network. It holds `healing_hideaway` (real use) and `healing_hideaway_dev` (building and testing). Development, migrations testing and sample data only ever touch `healing_hideaway_dev` |
| **Encryption in transit** | On. Both apps connect with `Encrypt=true`. On the private network the server's certificate may be self-signed, provided the kiosk and the web host trust it (install it as a trusted certificate rather than using `TrustServerCertificate=true`) |
| **Network access** | The kiosk connects over the local network. Port 1433 is **never** forwarded or open to the internet. If the website is hosted on the same network, it connects the same way; if it's ever hosted in the cloud, it needs a private path back (VPN such as WireGuard or Tailscale), decided with hosting. Each app's connection string lives in a root-only file or secret store, never in the app or the repo. If the database is unreachable, the kiosk shows "Can't connect right now" and can't book or check out |
| Drivers | Rust: **`tiberius-ng`** (maintained fork of `tiberius`; `tiberius = { package = "tiberius-ng", ... }`) with `bb8` pooling. .NET: **`Microsoft.Data.SqlClient`** via EF Core |
| Money | `BIGINT` cents. Totals (paid + tip) are derived, never stored |
| IDs | `UNIQUEIDENTIFIER` (`NEWSEQUENTIALID()`) ↔ `uuid::Uuid` / `Guid`. Services keep `INT` IDs (1 Swedish, 2 Deep tissue, 3 Hot stone, 4 Prenatal) |
| Change history | System-versioned temporal tables for prices, services, schedule, payments and site content, plus `updated_at` / `updated_by` |
| Deleting | Treatments are hidden, never deleted. Bookings are cancelled, never deleted. Notes can be deleted (staff action) |
| Secrets | Session IDs and appointment tokens are stored only as SHA-256 hashes |
| Caching | Each app caches site content (menu, prices, business details, home text) for about **60 seconds**, so a change shows on the website and the kiosk at about the same time. Open times are never cached |

## Tables

```mermaid
erDiagram
    staff_user ||--o{ staff_session : "signs in"
    client ||--o{ booking : books
    client ||--o{ client_note : "has private"
    service ||--|{ service_option : "offered at"
    service ||--o{ booking : "booked as"
    booking ||--o| payment : "paid by"
    booking ||--o| appointment_token : "linked by"
    image ||--|{ image_variant : "sized as"
    image ||--o| home_content : "photo / share image"

    staff_user {
        uniqueidentifier staff_user_id PK
        nvarchar email UK
        varchar password_hash
    }
    staff_session {
        binary session_hash PK
        varchar channel "Web|Kiosk"
        datetimeoffset expires_at
    }
    client {
        uniqueidentifier client_id PK
        nvarchar full_name
        varchar phone_digits UK "filtered"
        nvarchar email UK "filtered"
    }
    client_note {
        uniqueidentifier note_id PK
        nvarchar body
        datetimeoffset created_at
        datetimeoffset edited_at
    }
    service {
        int service_id PK
        nvarchar name UK
        nvarchar description
        bit is_visible
        int sort_order
    }
    service_option {
        int service_id PK
        smallint minutes PK "30|60|90"
        bigint price_cents "NULL = [PRICE]"
    }
    booking {
        uniqueidentifier booking_id PK
        nvarchar service_name "snapshot"
        smallint minutes
        bigint price_cents "snapshot"
        datetimeoffset starts_at "Central"
        datetimeoffset ends_at "computed"
        varchar status "Booked|Cancelled|NoShow"
        varchar source "Kiosk|Web|Staff"
    }
    appointment_token {
        binary token_hash PK
        datetimeoffset expires_at
    }
    payment {
        uniqueidentifier booking_id PK
        bigint paid_cents
        bigint tip_cents
        varchar method "Manual|Card"
        nvarchar processor_ref
    }
    weekly_hours {
        tinyint iso_weekday PK
        time opens_at
        time closes_at
        time lunch_start
        time lunch_end
    }
    booking_rules {
        tinyint rules_id PK "always 1"
        smallint buffer_minutes
        smallint step_minutes
        int min_notice_minutes
    }
    time_block {
        uniqueidentifier block_id PK
        datetimeoffset starts_at
        datetimeoffset ends_at
        bit all_day
        varchar reason "private"
    }
    business_info {
        tinyint info_id PK "always 1"
        nvarchar business_name
        varchar phone_digits
        nvarchar street
        nvarchar cancellation_policy
    }
    home_content {
        tinyint content_id PK "always 1"
        nvarchar heading
        nvarchar bio
        nvarchar photo_alt
    }
    seo_page {
        varchar page PK "Home|Book"
        nvarchar title
        nvarchar description
    }
    site_settings {
        tinyint settings_id PK "always 1"
        varchar google_tag_id
        bit ask_consent
    }
    image {
        uniqueidentifier image_id PK
        varchar purpose "Portrait|Share"
    }
    image_variant {
        uniqueidentifier image_id PK
        smallint width PK
        varbinary webp
    }
```

`updated_by` / `created_by` / `recorded_by` columns reference `staff_user` (not drawn, to keep the diagram readable).

| Area | Tables | History kept |
|---|---|---|
| Staff | `staff_user`, `staff_session` | |
| Services & prices | `service`, `service_option` | ✓ both |
| Clients | `client`, `client_note` | (notes keep `created_at` / `edited_at`) |
| Bookings | `booking`, `appointment_token`, `payment` | ✓ `payment` (every edit) |
| Schedule | `weekly_hours`, `booking_rules`, `time_block` | ✓ hours and rules |
| Website content | `business_info`, `home_content`, `seo_page`, `site_settings`, `image`, `image_variant` | ✓ all but images |

### Functions, procedures and views

| Object | Used by | Does |
|---|---|---|
| `hh.fn_day_slots(@date, @minutes, @now)` | Both | A day's start times for a length, each `is_open` 1/0. No names, no reasons |
| `hh.fn_month_days(@year, @month, @minutes, @now)` | Both | Each day: `Past`, `Closed`, `Open`, `Limited` (1–2 open), `Full` |
| `hh.usp_create_booking` | Both | Creates a booking atomically (below) |
| `hh.usp_record_payment` | Both | Records or edits amount + tip; history kept |
| `hh.usp_purge_expired` | Website (hourly timer) | Deletes expired sessions and appointment links |
| `hh.v_service_menu` | Both | Visible treatments and their lengths and prices |
| `hh.v_booking_staff`, `hh.v_to_record`, `hh.v_client_summary` | Both (staff screens) | Bookings with client and payment state; unpaid visits; client list rows |
| `hh.v_payment_history`, `hh.v_price_history` | Website (staff) | History in Central time |

### Where each screen's data lives

| Screen | App | Reads | Writes |
|---|---|---|---|
| Book (length → time → treatment → details) | Both | `v_service_menu`, `fn_month_days`, `fn_day_slots` | `usp_create_booking` |
| Booked / Your appointment | Website | `appointment_token` → `booking`, `business_info` (no client columns) | |
| Check out (find today's visit) | Kiosk | `booking` + `client` by phone or email, today only; returns first name, treatment, length, time, amount due | |
| Today, Calendar | Both | `v_booking_staff`, `time_block`, `weekly_hours` | `time_block` |
| Clients, Client | Both | `v_client_summary`, `v_booking_staff`, `client_note` | `client_note` |
| To record, Record payment | Both | `v_to_record`, `payment` | `usp_record_payment` |
| Schedule | Both | `weekly_hours`, `booking_rules`, `time_block` | (read-only in the POC) |
| Website admin | Website | `service`, `service_option`, `business_info`, `home_content`, `seo_page`, `site_settings`, `image` | same |

## Booking without double-booking

`hh.usp_create_booking` (V4 version) does everything that must happen together, in one transaction:

1. Checks the treatment is visible and offered at that length; takes the **price and name snapshot** (NULL price → `price_not_set`, unless `@allow_unpriced = 1` in development).
2. Locks and checks nearby bookings, counting the time between clients (`UPDLOCK, HOLDLOCK`). The range lock holds until commit, so two people, from either app, can't take the same time: the second gets `slot_taken`.
3. Locks and checks blocked time (`slot_blocked`).
4. Checks the start time is an **open slot** from `fn_day_slots`: on the grid, within hours, not over lunch, enough notice, not too far ahead (`slot_not_offered`).
5. Finds the client by phone, then email, or creates one. An existing client's name is kept; missing contact details are filled in if no one else uses them.
6. Inserts the booking and the appointment link (token hash, expires when the appointment ends).

| Error | Number | Shown to the client |
|---|---|---|
| `slot_taken` | 50001 | "That time was just taken. Please pick another." and refresh times |
| `service_not_offered` | 50002 | Refresh treatments for that length |
| `price_not_set` | 50003 | "Online booking isn't available for this treatment yet." (staff fix in Services & prices) |
| `slot_blocked` | 50004 | Same as taken |
| `contact_required` | 50005 | Form validation (should never reach the database) |
| `booking_rules_missing` | 50006 | Error page; setup problem |
| `slot_not_offered` | 50007 | Same as taken |

## What each app needs

### Rust kiosk (`kiosk-core` + Tauri)

| Today in `kiosk-core` | Change |
|---|---|
| In-memory `Store` | Add an `MssqlStore` behind the store trait, using `tiberius-ng` + `bb8`. Async |
| `slots_for_day` / `month_availability` compute open times | Call `hh.fn_day_slots` / `hh.fn_month_days`. Keep the Rust functions and their tests as a reference; add a test that compares them with the SQL on a test database |
| Booking created in memory | Call `hh.usp_create_booking` with `@source = 'Kiosk'`; map errors 50001–50007 |
| `NaiveDateTime` (local, no offset) | Keep `NaiveDateTime` in the domain; convert at the store boundary with `chrono-tz` (`America/Chicago`). Enable the driver's `chrono` feature |
| `ClientDetails { phone: String, email: String }` (empty = none) | `Option<String>` (or map `""` ↔ NULL in the store) |
| `PaymentStatus` + `paid_at` on `Booking` | Read `v_booking_staff.payment_state`; record with `hh.usp_record_payment` |
| Services hard-coded in `Store::seed()` | Read `hh.v_service_menu` (cached ~60 s); seed IDs match |
| Staff PIN session in memory | Optional: `staff_session` with `channel = 'Kiosk'`; the PIN itself stays in `HH_STAFF_PIN` |

### .NET 10 Blazor website

- **DbUp** console project (`HealingHideaway.Migrations`) runs `migrations/*.sql` in order with the deploy login (handles `GO` batches; records what has run, so rerunning is safe). This is how the database is built: first `healing_hideaway_dev` on the existing server, later `healing_hideaway`. A builder without network access to the server uses a local SQL Server 2025 container instead.
- **EF Core** `DbContext` scaffolded from the built database (`dotnet ef dbcontext scaffold ... --schema hh`), rerun or hand-edited after each new script. `DateTimeOffset` maps to `DATETIMEOFFSET`; temporal history with `TemporalAll()`.
- Procedures and functions through `FromSql` / `ExecuteSql` (or Dapper): `fn_day_slots`, `fn_month_days`, `usp_create_booking` (`@source = 'Web'`), `usp_record_payment`, `usp_purge_expired`.
- Connects as `pos_web`.

## Later

- **Gift cards and processor orders:** depend on Square vs. Stripe. New migration.
- **Encryption at rest:** TDE first if needed.
- **Retention:** how long to keep past bookings and notes, and how to remove a client on request.
- **Backups:** depend on hosting. Back up the database (and, if TDE is ever on, its certificate).
- **SQL Server 2025 extras:** `REGEXP_LIKE` could replace some `LIKE`-based format checks in a later migration.
