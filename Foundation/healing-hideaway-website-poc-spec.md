# Healing Hideaway: Website POC Build Spec (.NET 10 Blazor)

_For a coding agent. Written Wed Nov 25, 2026; updated Thu Nov 26 (booking order: length → time → treatment → details), Sat Nov 28 (search and Google tag, section 13), Mon Nov 30 (**Website admin**, Concept A; database design) and **Wed Dec 2 (stack changed to .NET 10 Blazor; the website and the Rust kiosk both connect directly to the existing SQL Server 2025 on the business network; the database is built from the SQL scripts)**._

Build a **working proof of concept of the Healing Hideaway website** as a **.NET 10 Blazor Web App**: the public client pages (home, booking, confirmation, appointment page), the **staff area** (today, calendar with time blocking, clients and private notes, payments with tips, schedule) and the **Website admin** section. It must be **responsive**: the same pages work on desktop and phone.

| Reference | Where |
|---|---|
| Designs (source of truth for layout and copy) | Canvas https://claude.ai/artifact/1icYNL4LKo48pPNp7kcbfC. Pages: **Website** (desktop), **Mobile web** (phone), **Staff** (desktop staff screens), **Site admin** (Concept A row) |
| Design system (colors, type, spacing) | https://claude.ai/code/artifact/65b8b5a7-4789-4452-addf-09b6e6d5cdeb (Healing Hideaway Kiosk, "Evening Retreat") |
| **Database design** | `claude/healing-hideaway-database-design.md` in this project |
| **Database scripts** | `claude/migrations/` in this project: `V1__schema.sql`, `V2__views_and_procedures.sql`, `V3__seed.sql`, `V4__open_times.sql`, `dev-sample-data.sql`, `README.md` |
| Website admin spec | `claude/healing-hideaway-site-admin-spec.md` in this project. Where it and this spec differ on site content, it wins |
| Code | https://github.com/Wolvie1975/PointofSale (Rust workspace: `pos`, `kiosk-core`, `kiosk/src-tauri`). The website goes in the same repo under `web/` |
| Project decisions | `claude/healing-hideaway-pos-progress.md` in this project |

> **Ground rules for the agent**
> - **The database is built from the SQL scripts, nothing else.** Copy them into `migrations/` at the repo root unchanged and run them with the DbUp project (section 2). Don't use EF Core migrations, `EnsureCreated()` or code-first models to create or change tables.
> - **Booking rules live in SQL** and are shared with the Rust kiosk. Get open times from `hh.fn_month_days` / `hh.fn_day_slots`, create bookings with `hh.usp_create_booking`, record payments with `hh.usp_record_payment`. Don't reimplement availability in C#.
> - **Schema changes are new numbered scripts** (`V5__…`) committed to `migrations/`, never edits to scripts that have run on `healing_hideaway`. Until the first run on that database, fixing V1–V4 in place is fine; the first build step is expected to find and fix issues.
> - **Development uses the network database `healing_hideaway_dev`**; automated tests use `healing_hideaway_test`. Never touch `healing_hideaway`.
> - Work on a branch. Keep the Rust workspace building and its tests passing (`cargo test`).
> - Don't invent business facts. Use the placeholders under **Content placeholders**.
> - No card data anywhere. Payment processing is **out of scope** (see **Payments**).

---

## 1. Scope

| In the POC | Not in the POC (later) |
|---|---|
| Public pages: Home, Book, Booked, Your appointment | Real payment processor (Square or Stripe, not chosen) |
| Add to calendar: `.ics` file and Google Calendar link | Sending real email or SMS (log instead) |
| Staff sign-in (email + password) and staff session | Passkeys and authenticator codes (show the buttons, disabled, "Coming soon") |
| Staff: Today, Calendar + Block time, Clients, Client (notes + bookings), To record, Record payment (amount + tip), Schedule (read-only) | Editing weekly hours and booking rules; adding time off |
| Website admin: Overview, Services & prices, Business details, About & photos, Search & Google (site admin spec) | Workbook import; drafts and publish (Concept B, not chosen) |
| Desktop layout with sidebar; phone layout with bottom tab bar | Gift cards; client accounts; change/cancel online |
| **Database built on the existing SQL Server 2025 from `migrations/` with DbUp** | Production database `healing_hideaway` (run the same migrations when going live) |
| Search basics and optional Google tag behind consent (section 13) | Google Ads; Google Business Profile and Search Console setup (owner tasks) |
| | Hosting and deployment; the Rust kiosk's own database work (see section 6) |

---

## 2. Stack and solution layout

| Layer | Choice | Notes |
|---|---|---|
| Framework | **.NET 10**, **Blazor Web App** | One project serves public pages, staff area and admin. No separate JSON API: components call C# services directly |
| Render modes | **Static SSR**: Home, Booked, Your appointment, expired page, sign-in. **Interactive Server** (prerendered): Book. **Interactive Server**: staff area and Website admin | No WebAssembly. Public pages must work as plain HTML for search (section 13) |
| Database | **SQL Server 2025**, existing server on the network | Databases: `healing_hideaway_dev` (development), `healing_hideaway_test` (automated tests), `healing_hideaway` (later, real use) |
| Schema | **DbUp** (`dbup-sqlserver`) console project running `migrations/*.sql` | Handles `GO` batches; journal table `dbo.SchemaVersions` |
| Data access | **EF Core 10** (`Microsoft.EntityFrameworkCore.SqlServer`) with a `DbContext` **scaffolded from the built database**; procedures and functions via `FromSql` / `ExecuteSql` (Dapper acceptable for those) | `DateTimeOffset` ↔ `DATETIMEOFFSET`; temporal history via `TemporalAll()` |
| Time | `DateTimeOffset` in **Central time**; `TimeZoneInfo.FindSystemTimeZoneById("America/Chicago")`; inject `TimeProvider` so tests can fix "now" | Never `DateTime.Now`/`UtcNow` in business code |
| Auth | ASP.NET Core **cookie authentication** with a server-side ticket store backed by `hh.staff_session` (cookie holds only a random key; the table holds its SHA-256) | Staff user from `hh.staff_user`; password hash via `Microsoft.AspNetCore.Identity.PasswordHasher<T>` (no full Identity schema) |
| Images | **SkiaSharp** (MIT) to re-encode uploads to WebP | `SkiaSharp.NativeAssets.Linux` on Linux |
| Fonts | DM Sans (400, 700), DM Serif Display (400), self-hosted `.woff2` in `wwwroot/fonts` | No Google Fonts requests |
| Tests | **xUnit**, **bUnit** (components), **Microsoft.Playwright** (end to end), `WebApplicationFactory` (integration) | Tests run against `healing_hideaway_test` |

```
PointofSale/
├── Cargo.toml                 Rust workspace (unchanged)
├── kiosk-core/, kiosk/, src/  Rust (unchanged by this build, except section 6)
├── migrations/                ← copied from the project: V1–V4, dev/sample-data.sql, README.md
├── docs/database.md           ← the database design page
└── web/
    ├── HealingHideaway.sln
    ├── Directory.Build.props  net10.0, nullable, warnings as errors
    ├── src/
    │   ├── HealingHideaway.Migrations/   DbUp console app; embeds ../../../migrations/*.sql
    │   ├── HealingHideaway.Data/         scaffolded DbContext + entities (hh schema), SQL function/procedure wrappers
    │   ├── HealingHideaway.Core/         services: Booking, Availability (calls SQL), Staff, Payments, Blocks,
    │   │                                 Clients, Notes, SiteContent, Images, Ics, Notifier; no UI
    │   └── HealingHideaway.Web/          Blazor Web App
    │       ├── Components/Layout/        PublicLayout, StaffLayout (sidebar ↔ tab bar)
    │       ├── Components/Pages/         public, staff, site admin pages (section 4)
    │       ├── Components/Ui/            Button, Choice, Card, Badge, Field, Dialog/Sheet, MoneyInput
    │       ├── Components/Booking/       LengthPicker, MonthCalendar, SlotGrid, TreatmentPicker, DetailsForm, Summary
    │       ├── Components/Staff/         Today, Calendar, BlockTimeDialog, ClientList, ClientDetail, ToRecord,
    │       │                             RecordPaymentDialog, Schedule
    │       ├── Components/SiteAdmin/     Overview, Services, Business, About, Search
    │       ├── Components/Seo/           Seo.razor (HeadContent: title, meta, canonical, OG, JSON-LD)
    │       ├── Endpoints/                minimal-API endpoints: .ics, Google redirect, images, robots.txt, sitemap.xml
    │       ├── Security/                 headers + CSP middleware, rate limiting, ticket store
    │       └── wwwroot/                  app.css (tokens), fonts, gtag-init.js, og-placeholder.jpg
    └── tests/
        ├── HealingHideaway.Core.Tests/
        ├── HealingHideaway.Web.Tests/    bUnit + WebApplicationFactory
        └── HealingHideaway.E2E/          Playwright
```

### 2.1 Building the database (first step of the build)

1. Copy `claude/migrations/*` from the project into `migrations/` (with `dev-sample-data.sql` as `migrations/dev/sample-data.sql`) and `claude/healing-hideaway-database-design.md` into `docs/database.md`.
2. Create `HealingHideaway.Migrations`: a console app that takes `--connection` (or `HH_DEPLOY_CONNECTION`), runs `migrations/V*.sql` in name order with DbUp (`EmbeddedScriptsProvider` or `FileSystemScriptProvider`), logs each script, and exits non-zero on failure. `--dev-sample-data` also runs `dev/sample-data.sql`, **refused unless the database name ends in `_dev` or `_test`**.
3. Ask the owner to create `healing_hideaway_dev` and `healing_hideaway_test` and the logins in `migrations/README.md` (`hh_deploy`, `pos_web`; `pos_kiosk` for later), if not already done. Connection strings come from **user secrets** or environment variables, never the repo.
4. Run the migrations project on `healing_hideaway_dev` with `--dev-sample-data`. **The scripts have never been run on a real server**: fix any failure in the script itself (V1–V4 haven't run on `healing_hideaway`), rerun until clean, and note each fix in the commit message.
5. Add `pos_web` to `hh_app` (README). Check the app login can't create tables.
6. Scaffold: `dotnet ef dbcontext scaffold "<pos_web connection>" Microsoft.EntityFrameworkCore.SqlServer --schema hh --context HhDbContext --output-dir Entities --no-onconfiguring` into `HealingHideaway.Data`. Mark temporal tables with `.IsTemporal()` in a partial `OnModelCreatingPartial`. Commit the generated code.
7. Rerun the migrations project and confirm it applies nothing (journal works).

Tests: a test fixture runs the migrations against `healing_hideaway_test`, after dropping and recreating every object in `hh` / `hh_history` (or `DROP DATABASE` + `CREATE DATABASE` if the deploy login has `dbcreator`), then loads the sample data. Tests may freely write there.

---

## 3. Design system

Use these as CSS custom properties in `wwwroot/app.css`. All sizes in `rem` off a 16px root on the web (the kiosk uses 18px). Component styles go in Blazor CSS isolation files (`*.razor.css`).

| Token | Value | Use |
|---|---|---|
| `--bg` | `#16151b` | Page background |
| `--surface` | `#221f29` | Cards, inputs, default buttons |
| `--surface-2` | `#2a2533` | Unselected choices, dialogs/sheets |
| `--card-selected` | `#2a2436` | Selected card fill (with accent border) |
| `--border` | `#3a3542` | Hairlines, card outlines, dashed "Unavailable" |
| `--border-strong` | `#4a4453` | Input and choice outlines |
| `--text` | `#f3eee6` | Main text; keyboard focus outline |
| `--muted` | `#b8b0a4` | Secondary text |
| `--dim` | `#8a8295` | Disabled/closed/unavailable text on `--bg` only |
| `--accent` | `#c9b6e8` | Primary buttons, selected state, focus ring, staff band border |
| `--on-accent` | `#16151b` | Text on accent |
| `--focus-glow` | `#3a3150` | 4px ring around selected/focused (3px on phone) |
| `--staff-band` | `#241d30` | Staff top bar and phone tab bar |
| `--unpaid-bg` / `--unpaid-fg` | `#4a3a1e` / `#f2d29b` | Unpaid badge |
| `--paid-bg` / `--paid-fg` | `#1f3a2c` / `#a8e0bf` | Paid badge |
| Radii | inputs 0.8rem, buttons 0.9rem, cards 1.2rem, pills 999px | |
| Type | Headings **DM Serif Display 400** (never bold); everything else **DM Sans** 400/700 | |

Rules (from the design system):
- One dark theme. No gradients, no images except the placeholder photo, no shadows except the focus/selected ring and the hover ring (`0 0 0 2px var(--accent)`).
- **Selected option** (service, length, day, time, tip, reason): accent fill, `--on-accent` text, selected ring, and a **✓** before the label.
- **Unavailable time:** transparent, dashed `--border`, time struck through in `--dim`, "Unavailable" underneath, not focusable.
- **Paid / Unpaid / Upcoming** badges always carry the word, never color alone.
- **Never name or describe another client** on any public page. A taken time is only "Unavailable".
- Copy is warm and plain, sentence case, one question per section: "What would you like?", "When works for you?", "Your details". Buttons say what happens next.
- Touch targets **≥ 44px** on phone. Visible keyboard focus (3px `--text` outline, 3px offset) on everything.
- **Vertical scrolling only.** Nothing scrolls sideways at any width.

### Breakpoints

| Width | Public pages | Staff area |
|---|---|---|
| ≥ 1000px | Desktop layouts (canvas **Website** page) | Left **sidebar** (canvas **Staff** page) |
| 700–999px | Desktop layouts, columns wrap | Sidebar, narrower content; two-column screens stack |
| < 700px | Phone layouts (canvas **Mobile web** page) | **Bottom tab bar** (canvas **Mobile web**, second row); dialogs become **bottom sheets** |

---

## 4. Pages and routes

Artboard names refer to the canvas. Build each page to match its artboard's layout and copy. Text, prices and business details come from the database (`hh.v_service_menu`, `hh.business_info`, `hh.home_content`, `hh.seo_page`), cached for **60 seconds** in `IMemoryCache`; empty fields show the placeholders in section 9.

### Public

| Route | Render mode | Desktop artboard | Phone artboard | What it does |
|---|---|---|---|---|
| `/` | Static SSR | Web · Home | Home | Hero with "Book a massage"; **Next open times** card (next 3 open slots at the shortest length, from `fn_day_slots`); Services (cards with lengths and prices or `[PRICE]`); Hours & location (hours from `weekly_hours`); About Lindsey; footer with **Staff sign-in**. Phone: compact header with **Book** and a **Menu** button opening a nav sheet |
| `/book` | Interactive Server, prerendered | Web · Book | Book | One page, **four steps in this order**: **1** length (30 / 60 / 90, each listing the treatments offered at that length); **2** month calendar (`fn_month_days`) + open times (`fn_day_slots`) **for that length**; **3** treatment (only those offered at the chosen length, with price); **4** name, phone, email. Summary card with **Confirm booking**. Desktop: steps left, summary right. Phone: one column |
| `/booked/{token}` | Static SSR | Web · Booked | Booked | Confirmation: details, "We've sent the details to …" (POC: log), **Add to calendar** (desktop links to `/appointment/{token}`; phone shows the two calendar buttons inline), check-out reminder, change/cancel = "Call or text `[PHONE]`" |
| `/appointment/{token}` | Static SSR | (phone design works at all widths) | Your appointment | From the kiosk QR code and from Booked. Treatment, day, time range, "With Lindsey", address + **Get directions**, price + "Paid at your appointment". **Apple Calendar or Outlook** (`/appointment/{token}.ics`) and **Google Calendar** (`/appointment/{token}/google`). **Never show the client's name.** "This link stops working after your appointment." Unknown or expired → "This link has expired" page with a link home (HTTP 404) |

Tokens: 32 random bytes, base64url, generated in C#; only the SHA-256 is passed to `usp_create_booking` and stored. Look up by hashing the URL token.

Booking behavior (must match the kiosk; the rules are in SQL):
- Lengths 30, 60 or 90; start times every 30 min; **24 hours' notice**; 15 min between clients; closed Tue, Thu, Fri; lunch and blocks unavailable. All of this comes from `fn_month_days` / `fn_day_slots`, never computed in C#.
- Calendar day states: `Past` and `Closed` (bare, dim), `Open`, `Limited` → **Few left** (accent label), `Full` (dashed). Can't go before the current month.
- **Order is fixed: length → time → treatment → details.** The treatment step lists only treatments offered at that length (`v_service_menu`) and says which aren't, e.g. "Hot stone is only offered as a 90-minute session."
- Changing the length reloads the calendar and clears the time (and the treatment if it isn't offered at the new length). Changing the time keeps the treatment.
- **Confirm booking** is disabled until length, time, treatment and name plus phone or email are set. `usp_create_booking` re-checks everything in one transaction. Map its errors: 50001 / 50004 / 50007 → "That time was just taken. Please pick another." and reload the times; 50002 → reload treatments; 50003 → "Online booking isn't available for this treatment yet."
- **Reconnects:** keep the booking state small and in a scoped service; use .NET 10's circuit state persistence so a dropped connection on a phone resumes the same step with the same choices. Test on a throttled connection.
- Forms may use browser autocomplete (`name`, `tel`, `email`).
- No payment on booking: "Payment is taken at your appointment."

### Staff

All staff routes require an authenticated staff session (`[Authorize]`); otherwise redirect to `/staff/sign-in`. Staff layout uses Interactive Server.

| Route | Desktop artboard (Staff page) | Phone artboard (Mobile web) | What it does |
|---|---|---|---|
| `/staff/sign-in` | Web · Staff sign-in | Staff sign-in | Static SSR form. Email + password. Passkey button disabled ("Coming soon"). Error: "That email and password don't match." Rate limit (section 7) |
| `/staff` | A1 · Today | Staff · Today | Today's appointments in time order (lunch and open gaps as dashed rows), badges, **Record payment** on unpaid ones; **Up next** card with that client's latest private note; **Needs attention** for earlier unpaid visits. Phone: Up next first |
| `/staff/calendar` | A3 · Calendar | Staff · Calendar | Month grid: booking count (desktop text, phone dots), unpaid count on past/today, Closed, partial block ("Block"), fully blocked (dashed). Tap a day → its appointments and blocks with badges. **Block time** opens the dialog/sheet. **Remove** on a block |
| `/staff/clients` | B1 · Clients (list) | Staff · Clients | Search by name, phone or email (`v_client_summary`); rows show contact, booking count, notes count, unpaid count, next visit |
| `/staff/clients/{id}` | B1 · Clients (detail) | Staff · Client | Contact (phone: **Call** and **Text**), **Bookings** (newest first, badges, Record / Edit payment), **Private notes** ("🔒 Staff only. Clients never see these."): add, edit, delete, with created/edited times |
| `/staff/to-record` | B2 · To mark paid | Staff · To record | `v_to_record`, split **Today** / **Earlier**. Sidebar/tab shows the count |
| `/staff/schedule` | A2 · Schedule | Staff · Schedule | Read-only: weekly hours, lunch, closed days, booking rules, upcoming time off; **Block part of a day ›** links to the calendar. Edit buttons disabled, tooltip "Not in the POC" |
| `/staff/site`, `/staff/site/services`, `/staff/site/business`, `/staff/site/about`, `/staff/site/search` | Site admin page, Concept A: A1–A5 | Phone · Services & prices (others stack) | **Website admin.** See the site admin spec |
| `/staff/settings` | (none) | (none) | Redirects to `/staff/site/search` |

Staff navigation (`StaffLayout`):
- Items: **Today, Calendar, Clients, To record (count), Schedule**, then a small **Website** label with **Overview, Services & prices, Business details, About & photos, Search & Google** (desktop sidebar). On phones, **Website** is in the account menu, so the tab bar keeps five items; Website pages show "‹ Website" in the top bar. Current item `aria-current="page"`.
- Top bar uses `--staff-band` with an accent bottom border and "Staff · {section}". Account button → **Sign out**.
- No "Close app" on the web (kiosk only).

Dialogs (desktop centered dialog; phone bottom sheet; trap focus, close on Esc and Cancel):

**Record payment**
- Header: client, treatment, date/time, "Booked at `[PRICE]`".
- **Amount paid** and **Tip**: separate money inputs (`inputmode="decimal"`), integer cents. Amount starts empty; "Use booked price" quick fill.
- Quick tips **No tip / 15% / 20% / 25%** of the amount; typing a tip switches to custom.
- **Total** = amount + tip, live, never stored.
- **Save payment** disabled until amount > 0; tip ≥ 0. Saves with `hh.usp_record_payment` (history kept by the database). After saving: **Paid** and "Paid $X + $Y tip = $Z"; **Edit payment** reopens with saved values.
- Footnote: "Take payment on your phone first."

**Block time**
- **Part of the day** (From / Until steppers, 30-min steps, within that day's hours, Until > From) or **All day**.
- Reason (private): **Personal, Break, Errand, Admin** (`TimeOff` is used for multi-day time off later).
- If it overlaps a booking: "Overlaps a booking: {name} at {time}. Their booking stays. Contact them if you need to move it." Saving is still allowed.
- Save label states the action: "Block 2:00 PM – 3:30 PM" / "Block the whole day".
- Inserted into `hh.time_block`; public times become **Unavailable** immediately (open times aren't cached).

---

## 5. Services and HTTP endpoints

There's no JSON API. Blazor components call services in `HealingHideaway.Core`, which use `HhDbContext` and the SQL functions and procedures. Public-facing services return only public fields: **never client names, contact details, notes or block reasons**.

| Service | Uses |
|---|---|
| `AvailabilityService` | `hh.fn_month_days`, `hh.fn_day_slots` (passing Central "now" from `TimeProvider`) |
| `BookingService` | `hh.usp_create_booking` (`@source = 'Web'`), token generation and hashing, appointment lookup |
| `MenuService`, `SiteContentService` | `v_service_menu`, `business_info`, `home_content`, `seo_page`, `site_settings` (cached 60 s) |
| `StaffDayService`, `CalendarService`, `ClientService`, `NoteService` | `v_booking_staff`, `v_to_record`, `v_client_summary`, `client_note`, `time_block` |
| `PaymentService` | `hh.usp_record_payment`, `v_payment_history` |
| `StaffAuthService` | `staff_user`, `staff_session` |
| `ImageService` | `image`, `image_variant` (site admin spec, section 6) |
| `Notifier` | `ConsoleNotifier`: logs "Would email {masked address}: Booking confirmed …" |

HTTP endpoints (minimal APIs in `Endpoints/`):

| Method | Path | Does |
|---|---|---|
| GET | `/appointment/{token}.ics` | `text/calendar; charset=utf-8`, `Cache-Control: no-store`. UID stable per booking; 2-hour reminder (`VALARM`); CRLF line endings; escape `, ; \` and newlines; times as UTC (`DTSTART:…Z`) as calendars expect |
| GET | `/appointment/{token}/google` | 302 to `https://calendar.google.com/calendar/render?action=TEMPLATE&text=…&dates=START/END&details=…&location=…` (UTC `yyyyMMddTHHmmssZ`) |
| GET | `/images/{id}/{width}.webp` | From `image_variant`; `Cache-Control: public, max-age=31536000, immutable` |
| GET | `/robots.txt`, `/sitemap.xml` | Section 13 |

Unknown or expired tokens → 404 with no detail.

---

## 6. The Rust kiosk (context; separate work)

The kiosk stays a Rust/Tauri app and will connect **directly** to the same database as `pos_kiosk` (database design, "What each app needs"). That work (an `MssqlStore` in `kiosk-core` with `tiberius-ng`, calling the same SQL functions and procedures) is **not part of this build**. This build only:

- keeps `cargo test` passing, and
- reorders the kiosk booking flow to **Length → Time → Treatment → Details** (canvas **Client** page: `Service.dc.html` = 1 Length, full calendar = 2 Time, `Treatment.dc.html` = 3 Treatment, then Details and Done; "Step N of 4"). In the repo: screen order and `backFrom` in `kiosk/src/lib/flow.svelte.ts`, split the Service screen into Length and Treatment, update labels and hints. No `kiosk-core` rule changes.

---

## 7. Security and privacy

> **These are requirements, not suggestions.**
> - **Public pages never show another client's name, contact or the reason a time is unavailable.** Test this.
> - **Staff auth:** one staff user in `hh.staff_user`, created by a one-off command in the migrations project (`--create-staff-user`, prompts for email and password, stores a `PasswordHasher` hash). No credentials in the repo or in seed scripts.
> - **Sessions:** cookie `HttpOnly; Secure; SameSite=Strict; Path=/`, holding only a random key; ticket stored server-side in `hh.staff_session` (SHA-256 of the key, `channel = 'Web'`); **30-minute sliding idle timeout**; sign-out deletes the row. `hh.usp_purge_expired` runs hourly from a hosted service.
> - **Antiforgery:** Blazor's antiforgery on every form (`app.UseAntiforgery()`); interactive staff actions run over the authenticated circuit. Re-check the staff session on each sensitive service call so an expired session can't keep acting through an open circuit.
> - **Rate limits:** ASP.NET Core rate limiting on sign-in: 5 failures per 15 minutes per IP + email, then "Too many attempts. Try again in a few minutes." Booking: ~10 per hour per IP, enforced in `BookingService` (Book is interactive, so there's no HTTP request per booking; capture the client IP when the circuit starts).
> - **Tokens:** unguessable, expiring, single-booking; 404 for anything invalid.
> - **Headers:** `Content-Security-Policy` (below), `X-Content-Type-Options: nosniff`, `Referrer-Policy: same-origin`, HSTS when served over HTTPS.
> - **CSP:** `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; font-src 'self'; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'`. Blazor Server's WebSocket is same-origin (`connect-src 'self'` covers it in current browsers; add the site's `wss://` origin if a browser needs it). No inline scripts: if the framework emits any (e.g. an import map), give it a per-request nonce. JSON-LD (`type="application/ld+json"`) is a data block, not script. **One exception:** when the Google tag is on, Home and Book add Google's domains (section 13.3).
> - **Database:** the app connects as `pos_web` (role `hh_app`, no DDL) with `Encrypt=true` and the server certificate trusted (self-signed is fine on the private network if installed as trusted). Connection strings in user secrets or environment variables only.
> - **No card data** anywhere. Log booking IDs, not names or contact details.
> - Private notes are staff-only on every page and service.
> - Website admin content is plain text, HTML-encoded by Razor (never `MarkupString` for user content); uploaded images are re-encoded and served from our own origin.

---

## 8. Payments

Out of scope; card payments will later go through Square or Stripe. For now booking takes no payment and staff record payments with **Record payment**. The database already has `method` (`Manual` | `Card`) and `processor_ref` on `hh.payment`; the POC always writes `Manual`.

---

## 9. Content placeholders

Use exactly these until real content arrives: `[PRICE]` (any NULL price), `[ADDRESS]`, `[PHONE]`, `[EMAIL]`, `[PHOTO]`, `[BIO]`. Hours come from `hh.weekly_hours` (seeded with the placeholder hours), labeled "Placeholder hours until the business details are filled in." until staff change them. Sample clients (dev and test databases only): Avery Example, Jordan Sample, Riley Test.

Staff replace placeholders in the Website section; a placeholder shows wherever its field is still empty.

**Unpriced booking in development:** seed prices are NULL, so `usp_create_booking` refuses them. In Development only, pass `@allow_unpriced = 1` (config `HH_ALLOW_UNPRICED=true`, ignored outside the Development environment).

---

## 10. Build order

1. **Read** the repo, `docs` in this project (progress notes, database design, site admin spec) and the migrations README. Run `cargo test`.
2. **Database** (section 2.1): copy scripts, migrations project, run on `healing_hideaway_dev`, fix scripts until clean, app login, scaffold `HhDbContext`, test fixture for `healing_hideaway_test`.
3. **Core services** with integration tests against `healing_hideaway_test`: availability (compare a few days with `kiosk-core`'s Rust tests' expectations: grid, buffer before and after, lunch, 90-min end by close, notice), booking (including two concurrent bookings for the same time: one wins, one gets 50001), payments, blocks, clients, notes, `.ics`.
4. **Web foundation:** solution, layouts, tokens, fonts, UI components, breakpoints, security headers/CSP middleware, `Seo.razor` and site config (section 13.1).
5. **Public pages:** Home → Book → Booked → Your appointment, desktop then phone, each with its title, description and robots value.
5a. **Kiosk booking order** (section 6); keep `cargo test` passing.
6. **Staff shell:** sign-in, staff-user command, ticket store, sidebar ↔ tab bar, sign-out, idle expiry.
7. **Staff pages:** Today → Calendar + Block time → Clients + Client + notes → To record + Record payment → Schedule.
7a. **Website admin:** site admin spec, section 8.
8. **Polish:** accessibility pass, empty and error states, rate limits, reconnect behavior on Book.
8a. **Search and Google tag** (section 13).
9. **README** (`web/README.md`): prerequisites (.NET 10 SDK), creating the databases and logins, running migrations, user secrets, `dotnet run --project web/src/HealingHideaway.Web`, creating the staff user, seed data, known gaps.

---

## 11. Acceptance checklist

| # | Check |
|---|---|
| 1 | Home, Book, Booked and Your appointment match their artboards at 1440px and 390px |
| 2 | No horizontal scrolling at any width from 320px to 1920px |
| 3 | A full booking works on desktop and phone with keyboard only and with touch |
| 4 | Closed days, past days, Few left, Full and Unavailable slots show as designed; times respect 24 hours' notice |
| 5 | Two simultaneous bookings for the same time: one succeeds, the other sees "That time was just taken…" |
| 6 | Public pages and endpoints contain no client names, contact details or block reasons (automated test) |
| 7 | `/appointment/{token}` shows no client name; the `.ics` imports into Apple Calendar and Google Calendar at the right Central time with a 2-hour reminder |
| 8 | Expired/unknown token shows the expired page with HTTP 404 |
| 9 | Staff pages redirect to sign-in without a session; 5 bad passwords trigger the rate limit; a session idle 30 minutes is rejected, even on an open circuit |
| 10 | Staff sidebar on desktop and tab bar on phone, on every staff page, with the current item marked |
| 11 | Calendar: tapping a day shows its appointments and blocks; blocks appear/disappear immediately and make public slots Unavailable |
| 12 | Block time warns about overlapping bookings and still saves |
| 13 | Record payment: amount and tip separate, quick tips correct, total correct, save disabled at $0, edit keeps history; booking shows Paid with the breakdown and leaves To record |
| 14 | Notes: add, edit, delete; never visible outside staff pages |
| 15 | Forms without a valid antiforgery token are rejected |
| 16 | `dotnet test` passes for the web solution and `cargo test` for the Rust workspace |
| 17 | Booking order on web (desktop and phone) and kiosk is length → time → treatment → details; times reflect the chosen length; the treatment step only offers treatments at that length |
| 18 | `curl` of `/` and `/book` (no JavaScript) returns the page text, a unique `<title>`, meta description, canonical URL and valid JSON-LD |
| 19 | `/robots.txt` and `/sitemap.xml` are served; the sitemap lists only `/` and `/book`; staff, `/booked/*` and `/appointment/*` send `noindex` (meta and `X-Robots-Tag`) |
| 20 | With no Google IDs, no request goes to any Google domain. After saving an ID, the tag loads on Home and Book within a minute with no restart; never on staff, `/booked/*` or `/appointment/*`, whose CSP stays self-only. Clearing the ID removes the tag. Snippets and malformed IDs are rejected |
| 21 | Before consent, Tag Assistant shows all consent types `denied`; after **Allow**, `analytics_storage` is `granted`; `booking_confirmed` fires once per booking with no name, phone, email or token |
| 22 | The site admin spec's checks (section 9) pass |
| 23 | **The database is built only by the migrations project**: on an empty `healing_hideaway_test`, it creates every object; rerunning applies nothing; the app login can't create or alter tables |
| 24 | Open times on the website match `kiosk-core`'s expectations for the same rules (grid, buffer, lunch, 90-minute end, notice) |

---

## 12. Open questions (don't block the POC; note assumptions in the README)

- When clients pay (at booking or at the appointment) and how card tips are taken.
- Change/cancel online, and the cancellation policy.
- Real hours, prices, address and bio (entered in the Website section once known).
- Hosting for the website (on the business network, or cloud with a private path to the database).
- Gift cards and client accounts.
- The live domain, and whether to keep the consent banner.

---

## 13. Search and Google tag

Two separate things: **search** (Google can find, understand and list the site; always on) and the **Google tag** (`gtag.js` for Google Analytics 4 and later Google Ads; **off until an ID is saved** in Search & Google). The tag must never weaken section 7.

### 13.1 Search basics (always on)

**Rendering.** Home and the Book page's headings, intro and service list are in the server-rendered HTML (static SSR; Book is prerendered). `/` and `/book` make sense with JavaScript off.

**Site config:** `PublicSiteUrl` from configuration (absolute base for canonical, Open Graph and the sitemap). Everything Google-specific comes from `hh.site_settings`, not configuration, so it changes without a restart.

**`Seo.razor`** (in `<HeadContent>`): `<title>`, `<meta name="description">`, `<link rel="canonical">`, `og:title`, `og:description`, `og:url`, `og:type=website`, `og:image` (share image from the admin, else `wwwroot/og-placeholder.jpg`, 1200×630), `twitter:card=summary_large_image`, robots. `<html lang="en">`.

| Route | Title / description | Robots |
|---|---|---|
| `/` | From `hh.seo_page` `Home` | `index, follow` |
| `/book` | From `hh.seo_page` `Book` | `index, follow` |
| `/booked/{token}`, `/appointment/{token}`, expired page | "Your appointment · Healing Hideaway" | `noindex, nofollow` |
| `/staff/*` | "Staff · {section} · Healing Hideaway" | `noindex, nofollow` |

Middleware also sends `X-Robots-Tag: noindex, nofollow` on `/staff/*`, `/booked/*`, `/appointment/*` and `/images/*`.

**Structured data.** On `/`, one `<script type="application/ld+json">` with schema.org `HealthAndBeautyBusiness`: `name`, `url`, `telephone`, `address` (`PostalAddress`), `openingHoursSpecification` **generated from `hh.weekly_hours`**, `makesOffer` for visible treatments, `priceRange` only once real prices exist. **Omit** fields that are still placeholders. No `aggregateRating` or reviews.

**`/robots.txt`:**
```
User-agent: *
Disallow: /staff
Disallow: /booked/
Disallow: /appointment/
Disallow: /images/
Sitemap: {PublicSiteUrl}/sitemap.xml
```

**`/sitemap.xml`:** only `/` and `/book`, absolute URLs.

**Basics that affect ranking:** one `<h1>` per page, business name and city in the Home copy once known, descriptive `alt` on the photo, preload the two above-the-fold font files, pass Core Web Vitals on phone.

### 13.2 Google tag

Site settings (on `/staff/site/search`) store **IDs, never script snippets**; validation and copy are in the site admin spec. Use **plain `gtag.js`, not Google Tag Manager**.

**Where it loads:** `/` and `/book` only. **Never** on `/staff/*`, `/booked/*`, `/appointment/*` or the expired page.

**How it loads** (no inline script):
1. `wwwroot/gtag-init.js` defines `dataLayer` and `gtag()`, sets consent defaults **before** anything else, then config:
   ```js
   window.dataLayer = window.dataLayer || [];
   function gtag(){ dataLayer.push(arguments); }
   window.gtag = gtag;
   gtag('consent', 'default', {
     ad_storage: 'denied',
     ad_user_data: 'denied',
     ad_personalization: 'denied',
     analytics_storage: 'denied',
     wait_for_update: 500
   });
   gtag('js', new Date());
   gtag('config', document.currentScript.dataset.id, { send_page_view: false });
   ```
2. The public layout adds `<script src="/gtag-init.js" data-id="{ID}">` then `<script async src="https://www.googletagmanager.com/gtag/js?id={ID}">`, only when an ID is saved.
3. **Page views:** sent on first load and on Blazor enhanced navigation (`Blazor.addEventListener('enhancedload', …)` in a small static script), with `page_location` minus the query string.

**Consent banner** (public pages): "We'd like to measure visits to improve the site. No ads, no personal details." **Allow** / **No thanks**. Allow → `gtag('consent', 'update', { analytics_storage: 'granted' })`. Choice in `localStorage` (try/catch), re-applied on load. **Privacy choices** in the footer reopens it. If `ask_consent` is off in Site settings, no banner and consent stays **denied**.

**Events** (JS interop `track(name, params)`, a no-op when the tag is off):

| Event | When | Params (allowed) |
|---|---|---|
| `booking_started` | First length chosen | `minutes` |
| `booking_step` | Each step completed | `step` (`length`, `time`, `treatment`, `details`), `minutes` |
| `booking_confirmed` | Booking created, before navigating to `/booked/{token}` | `minutes`, `service_id`. Mark as a **key event** in GA4 |
| `booking_slot_taken` | 50001 / 50004 / 50007 | `minutes` |
| `click_call` / `click_directions` | Phone and directions links | (none) |

**Never** send names, phones, emails, tokens, specific booking dates or treatment details beyond the service ID.

### 13.3 Content Security Policy with the tag

The CSP middleware reads `site_settings` (cached 60 s) and, **only on `/` and `/book` and only when an ID is saved**, adds:

| Directive | Add |
|---|---|
| `script-src` | `https://www.googletagmanager.com` |
| `img-src` | `https://www.googletagmanager.com https://*.google-analytics.com` |
| `connect-src` | `https://*.google-analytics.com https://*.analytics.google.com https://www.googletagmanager.com` |

Google Ads needs more (`googleadservices.com`, `google.com`, `doubleclick.net`); add only when an Ads ID is saved. Check with Tag Assistant.

### 13.4 Tests

- Playwright: with no IDs, record requests across Home → Book → Booked → Appointment → Staff; assert no Google host.
- Playwright: save an ID, wait out the cache, assert the tag on Home; none from `/booked/*`, `/appointment/*`, `/staff/*`; `booking_confirmed` payload has only allowed params.
- bUnit: `Seo.razor` output per route; JSON-LD hours match `hh.weekly_hours`; placeholders omitted.
- Integration: `X-Robots-Tag` and CSP per route.

### 13.5 Owner tasks (outside the code, need the live domain)

1. **Google Business Profile**: same name, address, phone and hours as the site; link the booking page.
2. **Google Search Console**: verify the domain (DNS TXT), submit `/sitemap.xml`.
3. **GA4**: create the property, paste the `G-…` ID in Search & Google, mark `booking_confirmed` as a key event, turn off Google signals and ads personalization unless Ads is used.
4. Decide whether to keep the consent banner (default-denied with a banner is the cautious choice).
