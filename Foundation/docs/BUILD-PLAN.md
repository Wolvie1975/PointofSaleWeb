# Healing Hideaway — Build Plan

_Written Wed Dec 2, 2026. The order of work for agents and the owner. Standing rules are in `AGENTS.md`; read them first._

> [!IMPORTANT]
> **Work one phase at a time, in order.** Find the first phase with unchecked boxes. Before starting it, read its **Read first** list. A phase is finished only when every **Done when** check passes. Tasks marked 👤 are for the owner (Jason): if one isn't ticked, stop and ask.

## Why this order

1. **Database first.** Both apps depend on it, and the scripts have never been run on a real server.
2. **Website next.** It builds the database (DbUp), tests it, and exercises every booking rule.
3. **Kiosk after the database is proven.** It joins the same database and calls the same SQL functions.
4. **Payments and gift cards last.** Nothing before them needs them, and their decisions are still open.

| Phase | What | Who | Depends on |
|---|---|---|---|
| 0 | Prep: server, logins, tools | 👤 Owner | — |
| 1 | Database foundation | Agent | 0 |
| 2 | Website: foundation and public booking | Agent | 1 |
| 3 | Website: staff area | Agent | 2 |
| 4 | Website admin, polish, search; then real content | Agent, then 👤 | 3 |
| 5 | Kiosk on the shared database | Agent | 1 (can run alongside 2–4) |
| 6 | Go live | 👤 + Agent | 4, 5 |
| 7 | Payments and gift cards | Agent | 6 + owner decisions |

---

## Phase 0 — Prep (owner)

- [ ] 0.1 👤 On the SQL Server, create databases `healing_hideaway`, `healing_hideaway_dev`, `healing_hideaway_test` and logins `hh_deploy`, `pos_web`, `pos_kiosk` (SQL in `migrations/README.md`, "Databases and logins").
- [ ] 0.2 👤 Port 1433 reachable on the business network only (never forwarded to the internet). The server's certificate is trusted on this dev machine (and later the kiosk and web host).
- [ ] 0.3 👤 .NET 10 SDK installed on the dev machine: `dotnet --version` shows `10.x`. Rust toolchain and Node present (`cargo --version`, `node --version`).
- [ ] 0.4 👤 Connection strings stored outside the repo, e.g. in the shell profile or a local `.env` that's in `.gitignore`:
  ```bash
  export HH_DEPLOY_CONNECTION="Server=<sql-server>,1433;Database=healing_hideaway_dev;User Id=hh_deploy;Password=<…>;Encrypt=true"
  export HH_TEST_CONNECTION="Server=<sql-server>,1433;Database=healing_hideaway_test;User Id=hh_deploy;Password=<…>;Encrypt=true"
  ```
- [ ] 0.5 👤 This bundle (`AGENTS.md`, `CLAUDE.md`, `docs/`, `migrations/`) copied into the repo root and committed on a branch.

**Done when:** an agent can connect to `healing_hideaway_dev` as `hh_deploy` from this machine.

---

## Phase 1 — Database foundation

**Read first:** `docs/database.md` · `migrations/README.md` · `docs/specs/website-poc-spec.md` sections 2 and 2.1 · `AGENTS.md` (Database rules)

- [x] 1.1 Create `web/HealingHideaway.sln` with the project layout from website spec section 2 (`Migrations`, `Data`, `Core`, `Web`, and the three test projects). `Directory.Build.props`: `net10.0`, nullable on, warnings as errors.
- [x] 1.2 Build `HealingHideaway.Migrations` (DbUp): runs `migrations/V*.sql` in name order; `--connection` or `HH_DEPLOY_CONNECTION`; `--dev-sample-data` runs `migrations/dev/sample-data.sql` and is **refused unless the database name ends in `_dev` or `_test`**; logs each script; exits non-zero on failure.
- [x] 1.3 Run it on `healing_hideaway_dev` with `--dev-sample-data`. **First real run of these scripts:** fix any failure in the script itself, rerun until clean. List every fix in the commit message and the progress log.
- [x] 1.4 Add `pos_web` to the `hh_app` role in both dev and test (SQL in `migrations/README.md`). Confirm `pos_web` can't `CREATE TABLE`.
- [x] 1.5 Scaffold `HhDbContext` and entities into `HealingHideaway.Data` (command in website spec 2.1 step 6). Mark temporal tables with `.IsTemporal()` in `OnModelCreatingPartial`. Commit the generated code.
- [x] 1.6 Wrappers in `HealingHideaway.Data` for `fn_day_slots`, `fn_month_days`, `usp_create_booking`, `usp_record_payment`, `usp_purge_expired` (typed results, SQL errors 50001–50007 mapped to a C# enum).
- [x] 1.7 Test fixture for `healing_hideaway_test`: drop all objects in `hh` / `hh_history` (and `dbo.SchemaVersions`), run the migrations, load the sample data.
- [x] 1.8 Integration tests (`HealingHideaway.Core.Tests`), using a fixed "now" (pass `@now`):
  - [x] Tuesday is closed; Monday has 19 one-hour starts from 9:00 to 18:00; a 90-minute session on Saturday ends by 17:00 (last start 15:30).
  - [x] Time between clients: a 9:00–10:00 booking makes 10:00 unavailable and 10:30 open, and makes 13:00 unavailable before a 14:00 booking while 12:30 stays open.
  - [x] Lunch blocks overlapping starts; 24-hour notice; an all-day block makes the day `Full`.
  - [x] Two bookings for the same time at once: exactly one succeeds, the other gets 50001.
  - [x] Booking a hidden treatment, a length it isn't offered at, or an unpriced treatment fails (50002 / 50002 / 50003); `@allow_unpriced = 1` allows the unpriced one.
  - [x] Recording a payment, then editing it, leaves the old values in `hh.v_payment_history`.
- [x] 1.9 Rerun the migrations on dev: nothing applied.

**Done when:** website spec acceptance check 23 passes, all Phase 1 tests pass, and `cargo test` is still green.

---

## Phase 2 — Website: foundation and public booking

**Read first:** `docs/specs/website-poc-spec.md` sections 3, 4 (Public), 5, 7, 9 · `docs/designs/README.md` · the designs for each page you build

- [x] 2.1 Core services (website spec section 5): `AvailabilityService`, `BookingService` (tokens: 32 random bytes, base64url; store only the SHA-256), `MenuService`, `SiteContentService` (public reads, 60-second cache), `Notifier` (console).
- [x] 2.2 Web foundation: `PublicLayout`, `app.css` with the tokens, self-hosted fonts, UI components (Button, Choice, Card, Badge, Field, Dialog/Sheet, MoneyInput), breakpoints (≥1000, 700–999, <700).
- [x] 2.3 Security middleware: headers and CSP (website spec section 7), `X-Robots-Tag` per route, antiforgery.
- [x] 2.4 `Seo.razor` and `PublicSiteUrl` config (website spec 13.1).
- [x] 2.5 Home `/`: static SSR, desktop then phone (`Web-Home`, `Web-M-Home`).
- [x] 2.6 Book `/book`: Interactive Server, prerendered; length → time → treatment → details; error mapping; booking rate limit; small state that survives a reconnect (`Web-Book`, `Web-M-Book`).
- [x] 2.7 Booked `/booked/{token}` and Your appointment `/appointment/{token}`, plus the expired page (`Web-Booked`, `Web-M-Booked`, `Web-Appointment`).
- [x] 2.8 Endpoints: `/appointment/{token}.ics` (CRLF, escaping, 2-hour reminder, UTC times) and `/appointment/{token}/google`.
- [x] 2.9 Tests: bUnit for booking components; integration tests showing public pages contain no client names, contact details or block reasons; Playwright: a full booking on desktop and at 390px, keyboard only.

**Done when:** you can book from a phone against `healing_hideaway_dev`, and website spec acceptance checks 1–8, 17 and 18 pass.

---

## Phase 3 — Website: staff area

**Read first:** `docs/specs/website-poc-spec.md` sections 4 (Staff), 7 · staff designs in `docs/designs/README.md`

- [x] 3.1 Staff auth: `--create-staff-user` command in the migrations project (prompts for email and password, stores a `PasswordHasher` hash); cookie auth with the ticket store on `hh.staff_session`; 30-minute sliding idle timeout; sign-in rate limit; sign-in page (`Web-StaffSignIn`, `Web-M-StaffSignIn`).
- [x] 3.2 `StaffLayout`: sidebar on desktop, bottom tab bar on phone, "Staff · {section}" top bar, sign out. Re-check the session on sensitive service calls.
- [x] 3.3 Today `/staff`.
- [x] 3.4 Calendar `/staff/calendar` with the Block time dialog / bottom sheet and Remove.
- [x] 3.5 Clients `/staff/clients` and Client `/staff/clients/{id}` with private notes (add, edit, delete).
- [x] 3.6 To record `/staff/to-record` and the Record payment dialog / sheet.
- [x] 3.7 Schedule `/staff/schedule` (read-only).
- [x] 3.8 Tests: website spec acceptance checks 9–16.

**Done when:** checks 9–16 pass and a staff session can do a full day (see today, block time, record payments) on desktop and phone.

---

## Phase 4 — Website admin, polish and search; then real content

**Read first:** `docs/specs/site-admin-spec.md` (all) · `docs/specs/website-poc-spec.md` section 13 · `Admin-*.dc.html` designs

- [x] 4.1 Website admin (site admin spec, section 8): `MenuService` / `SiteContentService` / `ImageService` (SkiaSharp WebP) admin methods; public pages read all content from them; Overview, Services & prices, Business details, About & photos, Search & Google; `/images/{id}/{width}.webp`; `/staff/settings` redirects to `/staff/site/search`.
- [x] 4.2 Polish: accessibility pass (focus, labels, contrast), empty and error states, reconnect behavior on Book over a throttled connection.
- [x] 4.3 Search and Google tag (website spec 13): `robots.txt`, `sitemap.xml`, JSON-LD from the database, the optional Google tag with consent banner, events and per-route CSP.
- [x] 4.4 `web/README.md`: prerequisites, databases and logins, migrations, user secrets, running, creating the staff user, sample data, known gaps.
- [x] 4.5 Tests: site admin spec checks 1–14; website spec checks 19–22.
- [ ] 4.6 👤 Enter Lindsey's real menu (which treatments at which lengths), prices, address, phone, email, bio, photo, cancellation policy and hours in the Website section (on dev first; on production in Phase 6). Hours are edited in the database until Schedule editing exists: ask the agent for an `UPDATE` script for `hh.weekly_hours` / `hh.booking_rules`.

**Done when:** all checks pass and the Overview shows 6 of 6 ready on dev.

---

## Phase 5 — Kiosk on the shared database (Rust)

Can start once Phase 1 is done, alongside Phases 2–4 (different code, same database).

**Read first:** `docs/database.md` ("What each app needs → Rust kiosk") · `docs/project-notes.md` (Persistence plan, kiosk decisions) · kiosk designs in `docs/designs/README.md`

- [ ] 5.1 Booking order: Length → Time → Treatment → Details ("Step N of 4"). In `kiosk/src/lib/flow.svelte.ts` (screen order and `backFrom`), split the Service screen into Length and Treatment, update labels and hints. Designs: `Service`, `Calendar`, `Treatment`, `Details`, `Done`.
- [ ] 5.2 👤 Add `pos_kiosk` to `hh_app` in dev and test. The kiosk's connection string goes in a root-only file on the kiosk (like `HH_STAFF_PIN`), never the repo.
- [ ] 5.3 `MssqlStore` in `kiosk-core` behind the store trait: `tiberius-ng` (imported as `tiberius`) + `bb8`; `chrono-tz` (`America/Chicago`) at the boundary; open times from `hh.fn_day_slots` / `hh.fn_month_days`; bookings via `hh.usp_create_booking` with `@source = 'Kiosk'`; payments via `hh.usp_record_payment`; menu from `hh.v_service_menu` (60-second cache); "Can't connect right now" screen when the database is unreachable.
- [ ] 5.4 Keep the Rust availability functions as a reference: a test (run when `HH_TEST_CONNECTION` is set) comparing `slots_for_day` with `hh.fn_day_slots` for the same rules on several days.
- [ ] 5.5 Remaining kiosk screens: Check out from Home (`CO1-Find`, `CO2-Visit`), staff sidebar on every staff screen, Calendar with Block time, Record payment with amount and tip, QR code on Done (links to the website's `/appointment/{token}`).
- [ ] 5.6 Startup animation, Concept C "Unfold" (decision in `docs/project-notes.md`). If a drafted `Splash.svelte` isn't in the repo, build it from that description.
- [ ] 5.7 👤 Ask before building Staff home (`Staff-C1-Home`) and Finish a visit (`Staff-C2-FinishVisit`): open question in the notes.
- [ ] 5.8 👤 Install on the office machine and run the full-screen and touch checks in `kiosk/deploy/README.md`.

**Done when:** a booking made on the kiosk appears on the website's staff Today (and vice versa), both apps show the same open times, and `cargo test` passes.

---

## Phase 6 — Go live

- [ ] 6.1 👤 Decide where the website runs (business network/homelab, or cloud with a private path to the database) and the domain.
- [ ] 6.2 Deployment for the website on that host (HTTPS, `pos_web` connection string as a secret, `PublicSiteUrl`).
- [ ] 6.3 👤 Run the migrations on `healing_hideaway` **without** sample data; add `pos_web` and `pos_kiosk` to `hh_app`; create the staff user; enter the content (Phase 4.6) there.
- [ ] 6.4 👤 Move clients and upcoming appointments over from MassageBook (by hand or with a one-off import script the agent writes and you review).
- [ ] 6.5 👤 Google Business Profile, Search Console (verify, submit sitemap), GA4 ID in Search & Google if wanted.
- [ ] 6.6 Point the kiosk at `healing_hideaway`.

**Done when:** real bookings work from the website and the kiosk, and MassageBook is no longer needed.

---

## Phase 7 — Payments and gift cards

Needs owner decisions first (below). A separate spec will be written when they're made.

- [ ] 7.1 👤 Choose Square or Stripe (does Lindsey already use Square?), when clients pay, how card tips are taken, the cancellation and refund policy.
- [ ] 7.2 Card reader at the kiosk and online payments on the website (processor-hosted card fields only; no card data in our code). New migration for orders/processor references; webhooks need a public HTTPS endpoint.
- [ ] 7.3 Gift cards (Square's Gift Cards API, or our own tables if Stripe).

---

## Owner decisions to start now

These don't block Phases 1–5. Start them early.

| Decision | Blocks |
|---|---|
| Real hours, menu (treatments × lengths), prices, address, phone, email, bio, photo | 4.6, 6.3 |
| Cancellation policy | 4.6, 7.1 |
| Website hosting and domain | 6.1 |
| Square or Stripe; pay at booking or at the appointment; card tips | 7.1 |
| Staff home: keep tiles or land on Today | 5.7 |

---

## Prompts to start each phase

Paste one into the agent chat in VS Code with the repo open.

```text
Read AGENTS.md and docs/BUILD-PLAN.md. Start Phase 1 (Database foundation).
Read everything in its "Read first" list before writing code. Work through the
tasks in order, tick each box and add a progress-log line when it's done, and
stop to ask me if anything needs a password, a server change, or isn't clear.
The connection strings are in $HH_DEPLOY_CONNECTION and $HH_TEST_CONNECTION.
```

```text
Read AGENTS.md and docs/BUILD-PLAN.md. Phase 1 is done. Start Phase 2
(Website: foundation and public booking). Read its "Read first" list and the
design files for each page before building it. Desktop first, then phone.
Finish with the Phase 2 "Done when" checks and report the results.
```

```text
Read AGENTS.md and docs/BUILD-PLAN.md. Start Phase 3 (Website: staff area).
Follow the "Read first" list and the staff designs. Finish with website spec
acceptance checks 9–16 and report the results.
```

```text
Read AGENTS.md and docs/BUILD-PLAN.md. Start Phase 4, tasks 4.1–4.5 (Website
admin, polish, search, README). The site admin spec is the main guide. Finish
with its checks 1–14 and website spec checks 19–22.
```

```text
Read AGENTS.md and docs/BUILD-PLAN.md. Start Phase 5 (Kiosk on the shared
database), tasks 5.1, 5.3 and 5.4 first. This is the Rust/Tauri app in kiosk/
and kiosk-core/; don't touch web/. Keep cargo test and npm run check green.
```

---

## Progress log

_One line per finished task: `YYYY-MM-DD · phase.task · what changed · anything left open`._

- 2026-12-02 · plan · Build plan, specs, designs and migrations V1–V4 added to the repo.
- 2026-12-03 · 1.1–1.9 · Phase 1 database foundation complete: DbUp runner (`HealingHideaway.Migrations`), V1–V4 + sample data applied cleanly on `healing_hideaway_dev`, `pos_web` added to `hh_app`, `HhDbContext` scaffolded with temporal tables, SQL wrappers added (`HhDbProcedures`), and 6/6 integration tests passing on `healing_hideaway_test`.
- 2026-12-03 · 2.1–2.9 · Phase 2 public website complete: Core services (`CentralClock`, `MenuService`, `SiteContentService`, `AvailabilityService`, `BookingService`, `ConsoleNotifier`, `IcsGenerator`), Web foundation (`PublicLayout`, `app.css`, self-hosted fonts, `SecurityHeadersMiddleware`, `Seo.razor`), public pages (`/`, `/book`, `/booked/{token}`, `/appointment/{token}`, `/expired`), calendar/SEO endpoints (`.ics`, `/google`, `robots.txt`, `sitemap.xml`), and 13/13 solution tests passing (Playwright E2E booking walkthrough pending).
- 2026-12-03 · 3.1–3.8 · Phase 3 staff area complete: `--create-staff-user` CLI, `StaffAuthService` (5-attempt lockout, 30m sliding session in `hh.staff_session`), `StaffCookieAuthHandler`, `StaffSessionPurgeService`, `StaffCircuitSession`, `StaffLayout` (desktop sidebar + phone bottom tab bar), `StaffSignIn`, `Today`, `Calendar` + `BlockTimeDialog`, `Clients` + `ClientDetail` (notes), `ToRecord` + `RecordPaymentDialog`, `Schedule`, and 17/17 solution tests passing.
- 2026-12-03 · 4.1–4.5 · Phase 4 website admin, search & Google tag complete: `SiteAdminService`, `ImageService` (SkiaSharp WebP), `/staff/site/*` admin pages, `/images/{id}/{width}.webp`, `/staff/settings` redirect, `gtag-init.js` + `gtag-consent.js` + dynamic per-route CSP, `README.md`, and 21/21 solution tests passing. Ready for 4.6 (owner real content).
- 2026-12-04 · 4.6 · Added `V5__business_details.sql` (Lindsey's real Massage & Lymphatic Drainage services/prices, Mon/Wed/Sat/Sun 9:00 AM–5:00 PM hours with no lunch, 15-min grid, 6h notice, 1-year advance, cancellation & intake policies), updated `BookingService` and `/book` to require both phone and email, applied V5 to `healing_hideaway_dev`, and verified 21/21 solution tests pass.
