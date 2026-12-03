# Healing Hideaway: POS Storefront Progress Notes

_Last updated: Wed Dec 2, 2026_

## Project summary

A secure point-of-sale storefront for **Healing Hideaway**, a massage therapy business run by **Lindsey**, a solo therapist.

- **In-office app (Rust desktop):** a dedicated, kiosk-style device. Clients use it in the office to book and check out; Lindsey uses its PIN-protected staff area. **Dec 2:** stays a Rust (Tauri) app and connects **directly** to the SQL Server database.
- **Companion website:** clients book (and later buy gift cards) from anywhere; staff can sign in and use the same staff screens. **Dec 2:** built with **.NET 10 Blazor**, connected directly to the same database.
- **Database (Dec 2):** an existing **SQL Server 2025** server on the business network. Both apps share it; the booking rules both need live in it.
- The in-office app and the website **share content** (services, prices, branding), but the in-office app should feel like **its own device**.
- **Nov 25:** Healing Hideaway is **moving off MassageBook**. This system replaces it. **The only external service is payment:** card payments go through a **third-party processor** (not yet chosen).

**Code:** https://github.com/Wolvie1975/PointofSale (public). The repo's own `claude/healing-hideaway-pos-progress.md` is the detailed build log; where it and this page differ, the code and repo log win.

**Current designs:** https://claude.ai/artifact/1icYNL4LKo48pPNp7kcbfC. This is the canvas to work from. Pages: **Client** (kiosk), **Staff** (kiosk and desktop web), **Website** (desktop), **Mobile web** (phone: client pages, the QR appointment page, and staff with a bottom tab bar), **Site admin** (Nov 30: managing the website's content; Concept A chosen).

**Website POC build spec (for a coding agent):** `claude/healing-hideaway-website-poc-spec.md` in this project.

**Website admin build spec (Nov 30):** `claude/healing-hideaway-site-admin-spec.md` in this project. Extends the website POC spec.

**Database design (Nov 30, updated Dec 2):** `claude/healing-hideaway-database-design.md` in this project; T-SQL scripts in `claude/migrations/` in this project (V1 schema, V2 views and procedures, V3 seed, V4 open times, dev sample data, README). Not yet in the repo: the website build copies them to `migrations/`.

Older canvases, kept for reference:
- Original concepts and client screens: https://claude.ai/artifact/3X4DuMbDrTvCYzQou4DhnW
- Staff area concepts (Nov 20, superseded by the Staff page above): https://claude.ai/artifact/UYkb8TPYX2gdFZTtCidCub
- Touch web kiosk concept (Nov 25, MassageBook-based, now outdated): https://claude.ai/artifact/LMzStQDW7wEzaTinDo3BGU. Its layout (same site in kiosk and public modes) may still be useful; the embedded MassageBook widgets are not.

---

## Where the build stands (v0.2.0)

| Phase | Status |
|---|---|
| 1. Booking logic (`kiosk-core` crate) | ✓ Done. 39 tests pass |
| 2. App setup (Tauri 2 + SvelteKit in `kiosk/`) | ✓ Done |
| 3. App shell (tokens, 1080p scaling, router, text size, idle reset) | ✓ Done |
| 4. Booking flow (Service → Time/Calendar → Details → Done, on-screen keyboard and phone pad) | ✓ Done (order changes per Nov 26 decision; not yet rebuilt) |
| 5. Acceptance pass | ✓ Done, except full-screen and touch checks, which need the office hardware |
| 6. Kiosk deployment (`.rpm`, `cage`, systemd unit, deploy guide) | Mostly done. **Open: install on the office machine and run the checks** |
| 7. Staff area (PIN sign-in, clients, private notes, Mark paid, Close app) | ✓ Done, released as 0.2.0 |
| Website POC (.NET 10 Blazor in `web/`) | Not started (checked Nov 30: no website code on `development`). Specs ready (updated Dec 2) |
| Startup animation (Dec 2) | Concept C chosen; `Splash.svelte` drafted, not yet in the repo |
| Database | Designed; scripts V1–V4 in `claude/migrations/` (not yet in the repo, not yet run on a real server). The website build's first step runs them on `healing_hideaway_dev` |

> **Warning:** All data is still **in memory**. Bookings, clients and notes are lost whenever the app restarts. Don't take real bookings yet.

### Repo layout
```
PointofSale/
├── Cargo.toml          workspace: pos, kiosk-core, kiosk/src-tauri
├── src/                pos crate (earlier product/sale POC, PosStore trait, SQL Server plan)
├── kiosk-core/         booking rules: availability, store, clients, notes, staff PIN. No UI, no clock
├── kiosk/              Tauri 2 + SvelteKit app; deploy/ has kiosk.service and the deploy guide
├── releases/           committed .rpm builds
└── docs/               healing-hideaway-business-details.xlsx (intake workbook)
```

---

## Decisions so far

| Topic | Decision |
|---|---|
| Users | One therapist (Lindsey) plus clients, in the office or on the website |
| Work days | **Monday, Wednesday, Saturday, Sunday**; closed Tuesday, Thursday, Friday |
| Unavailable times | Shown to clients as "Unavailable" only, with no names or details |
| Booking system of record | **This app (Nov 25).** MassageBook is being eliminated; our `kiosk-core` and shared backend own bookings, clients, notes and gift cards |
| External services | **Payment only (Nov 25).** Everything else (booking, clients, notes, schedule, blocks) lives in this system |
| Payment | **Changed Nov 25: a third-party processor handles card transactions** (in person on a card reader, online on the website). Processor not chosen yet; Square and Stripe are the candidates (see below). Card data never touches our app or servers. _Previously: taken on Lindsey's phone, marked Paid by hand._ |
| Booking rules | Lengths 30, 60 or 90 min; start times on a 30-minute grid; 24-hour minimum notice; 15 min between clients (placeholders until Lindsey confirms) |
| **Booking order** | **Changed Nov 26: length → time → treatment → your details**, on the kiosk and the website. Pick 30 / 60 / 90 min first; the calendar shows open times for that length; then only treatments offered at that length are shown. _Previously: service and length together, then time._ |
| Kiosk booking flow | Home → **1 Length** → **2 Time** (full month calendar; 7-day strip as the alternate) → **3 Treatment** → **4 Your details** → Done. "Step N of 4" in the top bar |
| Kiosk Home | **Two tiles (Nov 20): Book a massage and Check out** |
| Kiosk Done screen | **Nov 25:** a "Save it to your phone" QR code that opens the client's appointment page on the website (add to Apple/Outlook or Google Calendar) |
| **Kiosk startup animation** | **Dec 2: Concept C, "Unfold".** Five outline petals in `--accent` open like a fan from a shared center (~1.4 s, staggered 0.1 s), then "Healing Hideaway" (DM Serif Display 400) and "massage therapy" (DM Sans, `--muted`) rise in. Built as a Svelte overlay in the main window (not a separate Tauri splash window): stays at least 2.2 s, fades out over 0.4 s once the first `api.services()` call returns, shows "Getting things ready…" if loading runs long, and shows the finished frame with no motion under reduced motion. _Not chosen: A Breath (ring), B Still water (ripples), D Quiet line (type only)._ |
| Kiosk checkout | **Nov 20:** client finds today's visit by phone (or email), sees treatment, length, time and **amount due**, then is told to pay with Lindsey. Only today's visit and the client's first name are shown |
| Tips | **Nov 20:** recorded separately from the amount paid, with a total of both |
| Staff navigation | **Nov 20:** the sidebar (Today, Calendar, Clients, To mark paid, Schedule; Close app at the bottom) is on **every** staff screen. **Nov 25:** on phones it becomes a bottom tab bar |
| Staff calendar | **Nov 20:** month calendar staff can browse and tap to see that day's appointments; also where time is blocked |
| Blocked time | **Nov 20:** staff can block part of a day or the whole day with a private reason (Personal, Break, Errand, Admin); clients only see "Unavailable"; overlapping bookings stay and are flagged |
| Website | **Nov 20:** client pages are designed for the web (Home, one-page Book, Booked); **staff use the same screens as the kiosk** (same designs; since Dec 2 built separately in Svelte for the kiosk and Blazor for the web) after a stronger web sign-in (passkey, or email + password + authenticator code). The kiosk PIN only works in the office. **Nov 25:** fully responsive, with phone designs; appointment page at `/appointment/:token` (no client name shown) |
| **Website admin** | **Nov 30: Concept A.** Site content (services and prices, business details, policies, home page text, photos, search listing and Google tag) is managed in a **Website** section of the staff sidebar: Overview, Services & prices, Business details, About & photos, Search & Google. One form per kind of content; saves go live within a minute; no draft/publish step. Hours stay in Schedule. Treatments are hidden, never deleted; bookings keep a snapshot of name and price. Website and kiosk read the same content. On phones, Website is in the account menu. _Concept B (edit on a page preview, then publish) was not chosen._ Spec: `claude/healing-hideaway-site-admin-spec.md` |
| Database (post-POC) | **Microsoft SQL Server** (2025, existing server on the network). Kiosk driver: **`tiberius-ng`** (maintained fork; the original `tiberius` is unmaintained) + `bb8`. Website: `Microsoft.Data.SqlClient` via EF Core. **Nov 30:** schema designed (`claude/healing-hideaway-database-design.md`, scripts in `claude/migrations/`): temporal tables for change history, booking created atomically in `hh.usp_create_booking` |
| **Time zone** | **Nov 30: Central time, not UTC.** Stored as `DATETIMEOFFSET` with the Central offset (`-06:00` / `-05:00`). SQL Server's automatic history times are UTC; views show them in Central |
| **Encryption** | **Nov 30: none for now** ("we're not storing any sensitive information"). Can be added later: whole-database encryption (TDE) needs no schema or code changes; encrypting notes needs a one-time migration; encrypting client name/phone/email would limit search to exact matches |
| **Website stack** | **Dec 2: .NET 10 Blazor Web App** (Jason's main stack), replacing the Rust Axum + SvelteKit plan. Static SSR for public pages, Interactive Server for Book (prerendered) and the staff/admin area, no WebAssembly. No separate JSON API: components call C# services |
| **Kiosk ↔ database** | **Dec 2:** the Rust kiosk connects **directly** to SQL Server (login `pos_kiosk`); the website connects as `pos_web`. No API between them |
| **Schema ownership** | **Dec 2: database-first.** The SQL scripts are the source of truth, run by a DbUp project in the .NET solution. EF Core scaffolds classes from the database; no EF Core migrations. Changes are new numbered scripts |
| **Shared booking rules** | **Dec 2:** open times and booking checks live in SQL (`hh.fn_day_slots`, `hh.fn_month_days`, `hh.usp_create_booking`, V4), so the kiosk and the website can't disagree. `kiosk-core`'s Rust rules become the reference and test oracle |
| **Database server** | **Dec 2:** existing SQL Server 2025 on the business network. Databases `healing_hideaway` (real), `healing_hideaway_dev` (development, used directly by the build), `healing_hideaway_test` (automated tests, rebuilt each run). Port 1433 never open to the internet; encrypted connections |
| Connectivity | Always online. Both apps need the database; the kiosk shows "Can't connect right now" if it's unreachable |
| Hosting | Database: on the business network (Dec 2). Website: not decided (business network/homelab, or cloud with a private path back to the database) |
| Visual concept | **Concept 3, Evening Retreat**: pale lavender `#C9B6E8` on charcoal `#16151B`, DM Serif Display + DM Sans |
| Input | Touch, mouse **and** keyboard; on-screen keyboard and phone pad on the in-office screen |
| In-office screen | **1920×1080, landscape.** Designed at 1422×800 logical px and scaled. **Vertical scrolling only** |
| Text size | Small / Medium / Large. In-office resets to Medium for each client |
| Staff access (kiosk) | Visible **Staff** button (or Ctrl+Alt+S) → PIN checked in Rust, 5 wrong tries lock it for 60 s, session ends after 5 min idle. PIN comes from `HH_STAFF_PIN` in a root-only systemd override, never the repo |
| Clients | One record per person, matched by phone (7+ digits) or email |
| Releases | `.rpm` only, committed to `releases/`; version from `kiosk/package.json` |
| Client accounts (website) | Guest checkout vs. accounts not yet decided |

---

## Current designs (canvas `1icYNL4LKo48pPNp7kcbfC`)

All screens use the Healing Hideaway Kiosk design system (Evening Retreat). Kiosk screens are 1422×800; website pages are fluid, with phone designs at 390 px. Prices show as `[PRICE]` until the real menu is in.

### Client page (kiosk)
- **Booking:** Home → 1 Length (three large 30 / 60 / 90 choices, each listing its treatments) → 2 Time (full calendar, "Showing open times for 60 min · Change length"; 7-day strip as the alternate) → 3 Treatment (only treatments offered at that length, with prices; "Hot stone is only offered as a 90-minute session") → 4 Your details → Done (with QR code). Clickable in Play.
- **Check out:** Home → Find your visit (phone number pad, or email) → Your visit (treatment, length, time, amount due, "Next, pay with Lindsey") → Done.

### Staff page (kiosk and desktop web)
Sidebar on every screen, linked in Play.
- **Today:** the day's appointments with badges, an Up next card with that client's private notes, and Needs attention for older unpaid visits.
- **Calendar (interactive):** month grid with booking and unpaid counts, Closed days, partial and full-day blocks; tap a day to see its appointments and blocks; **Block time** dialog (part of day with 30-minute From/Until steppers, or all day; private reason; overlap warning).
- **Clients:** list with search, plus the selected client's private notes and bookings.
- **To mark paid:** every visit that has happened but isn't paid, across clients.
- **Schedule:** weekly hours, time off, booking rules, and a link to block part of a day.
- **Record payment (interactive):** **Amount paid** and **Tip** as separate fields on a number pad, quick tips (No tip, 15%, 20%, 25%), live **Total**; after saving, the booking shows paid, tip and total, with Edit payment.
- Also on the page: Staff home (tiles) and Finish a visit. **Open:** keep Staff home as the landing screen or drop it and land on Today; Finish a visit's "Payment taken?" overlaps Record payment.

### Website page (desktop)
- **Home:** hero, next open times, services, hours and location, About Lindsey, footer with Staff sign-in.
- **Book:** one page in four steps: length, then month calendar and times for that length, then treatment, then details; summary card with Confirm booking.
- **Booked:** confirmation, Add to calendar (opens the appointment page), reminder to check out at the office screen. Needs a confirmation email and a change/cancel option (not built).
- **Staff sign-in:** passkey or email + password + authenticator, then the same staff screens as the kiosk.

### Mobile web page (phone)
- **Client:** Home (compact header with Book and a menu), Book (same four steps stacked), Booked (calendar buttons inline), Staff sign-in, and **Your appointment** (opened from the kiosk QR code: details, directions, Apple/Outlook and Google Calendar buttons, call/text for changes; no client name).
- **Staff:** Today, Calendar (interactive, Block time as a bottom sheet), Clients, Client (Call/Text, bookings, notes), To record, Record payment (interactive bottom sheet with Amount, Tip, quick tips, Total), Schedule. Bottom tab bar: Today, Calendar, Clients, To pay, Schedule.

### Site admin page (Nov 30)
- **Concept A (chosen):** A1 Website overview (readiness checklist: "2 of 6 ready to go live", a card per section), A2 Services & prices (treatments × 30/60/90 table with an edit panel for lengths, prices and visibility), A3 Business details & policies (contact, location, "Getting here", cancellation policy; hours read-only from Schedule), A4 About & photos (home page top text, Lindsey's photo with description, bio, share image), A5 Search & Google (search title and description with a Google preview; Site settings IDs with snippet detection; consent toggle), plus Services & prices on a phone.
- **Concept B (not chosen):** B1 edit on a live page preview, B2 review and publish. Kept for reference.

### What the payment processor changes in these designs
- **Kiosk checkout:** "Next, pay with Lindsey" becomes **pay on the card reader**; most readers can prompt for a tip on the device.
- **Record payment:** card payments and tips arrive from the processor (webhook), so the dialog is mainly for **cash** or corrections. Keep the separate Amount, Tip and Total.
- **Website Book:** may gain a pay step, depending on whether clients pay at booking or at the appointment.

### What building them needs in `kiosk-core`
- Booking order: availability already takes `minutes`; add "services offered at a length" and reject a booking whose treatment isn't offered at its length.
- Staff-only "bookings in a date range" query for the calendar (behind the staff session token; the client month view keeps returning only open/unavailable).
- Blocks with a private reason: add and remove commands, stored with the schedule (`Schedule.blocks` already makes blocked times Unavailable).
- Payments: `paid_cents` and `tip_cents` on each booking (totals derived, never stored), a processor reference for card payments, and an edit history for corrections.
- Appointment tokens: random, expiring links for the QR code and the appointment page.
- Checkout lookup: today's visit by phone or email, returning only first name, treatment, length, time and amount due.
- Website admin (Nov 30): services as editable data (name, description, lengths with prices, visible, order), business info, home content, SEO per page, images; booking snapshots of treatment name and price; readiness per section. Details in the site admin spec.

---

## Payment processor (Nov 25, not chosen)

Requirements: in-person card payments at the office, online payments on the website, ideally gift cards, and no card data in our code (keeps PCI scope small).

| | Square | Stripe |
|---|---|---|
| In-person rate (US, standard) | 2.6% + 15¢ (Square Free) | 2.7% + 5¢ |
| Online rate | 3.3% + 30¢ (Free), 2.9% + 30¢ (Plus/Premium) | 2.9% + 30¢ |
| On a $95 massage | $2.62 in person · $3.44 online (Free) | $2.61 in person · $3.06 online |
| Reader that works with a Linux kiosk | Square Terminal via **Terminal API** (cloud: our server sends the checkout, Square pushes it to the paired device) | S700/S710 or WisePOS E via **server-driven integration** (our server calls the Stripe API; built-in simulated reader for development) |
| Website | Web Payments SDK (hosted card fields) | Elements / Checkout (hosted) |
| Gift cards | **Built in:** Gift Cards API + Gift Card Activities API (create, activate, redeem, balance, webhooks) | None built in: we'd build gift cards in `kiosk-core` |
| Rust | Community crate `squareup`; plain HTTP also fine | Community crate `async-stripe`; plain HTTP also fine |

Leaning: **Square**, mainly for built-in gift cards and because Lindsey may already use it on her phone (to confirm). Fees are effectively the same in person.

What changes in the app:
- The booking flow can get a pay step back (the POC guide's `start_reader_payment` / `payment-status` pattern fits both processors). Whether clients **pay when booking or at the appointment** is still open.
- Orders gain a processor reference; payment status comes from the processor's webhook, not a manual Mark paid (keep Record payment for cash).
- Webhooks need a public HTTPS endpoint on the shared backend, which affects hosting.
- Refunds and cancellations need a policy and a staff action.

---

## MassageBook (Nov 25, eliminated)

Investigated and then dropped. Findings, for reference: no public API, webhooks or Zapier app; booking and gift certificate widgets can be embedded on a website; a two-way Google Calendar sync exists (up to 30 min delay, blocked time doesn't sync, all-day events don't sync). Moving off MassageBook means migrating Lindsey's existing clients, upcoming appointments and any outstanding gift certificates (exports only, by hand).

---

## Persistence plan: Microsoft SQL Server

_This plan is for the Rust kiosk's side. The website builds the database and uses EF Core (website POC spec, section 2.1)._

**Driver:** `tiberius-ng` (maintained fork of `tiberius`; `tiberius = { package = "tiberius-ng", ... }`) with `bb8` for pooling. The original `tiberius` dependencies are listed, commented out, in the root `Cargo.toml`; switch them to the fork.

Choices already made so adding the database doesn't force a refactor:
- **Store boundary.** Data access goes through a store trait (`PosStore` in `pos`; `kiosk-core`'s `Store` will move behind the same pattern). Adding SQL Server means one new implementation.
- **Async from day one** in the trait, so call sites don't change.
- **Atomic writes.** Booking creation re-checks availability and inserts in one T-SQL transaction (`BEGIN TRAN … COMMIT`).
- **SQL-friendly types.** Times are `DATETIMEOFFSET` in Central time (Nov 30). Money is integer cents (`BIGINT`, not `MONEY`); no floats. Price snapshots are stored on each booking; paid and tip amounts are separate `BIGINT` columns.
- **Connection string:** `DATABASE_URL` in ADO.NET format (see `.env.example`), parsed with `tiberius::Config::from_ado_string`. `TrustServerCertificate=true` is for local dev only.
- **Local dev:** the `mcr.microsoft.com/mssql/server` container image.

Steps when that phase starts:
1. Add `tiberius-ng` (as `tiberius`), `bb8`, a `bb8` manager for it, `tokio-util`, and `"net"` in tokio's features.
2. ✓ **Nov 30:** `migrations/` with T-SQL scripts (V1 schema, V2 views and procedures, V3 seed, plus `dev/sample-data.sql`) saved in `claude/migrations/` in this project (not yet committed to the repo). Gift cards and processor orders come later as new migrations. Scripts use `GO` batches: run with `sqlcmd`, or a runner that splits on `GO`.
3. Add an `MssqlStore` implementing the store trait (login `pos_kiosk`), calling `hh.fn_day_slots` / `hh.fn_month_days` for open times and `hh.usp_create_booking` / `hh.usp_record_payment`, plus `Database` and pool error variants.
4. Run the existing tests against both the in-memory and SQL Server stores.
5. Add audit logging for staff actions. (Encryption: not now, decided Nov 30; see Decisions.)

---

## Open questions

- **Payment processor:** Square or Stripe (see above). Does Lindsey already have a Square (or other) account on her phone?
- **When clients pay:** at booking (deposit or full), or at the appointment on the reader.
- **Tips on card payments:** prompt on the reader, or enter in Record payment.
- **Cancellation / refund policy** now that payments run through the system. (The website admin has a place to enter it once decided.)
- **Migration off MassageBook:** clients, upcoming appointments and outstanding gift certificates.
- ~~**In-office device:** keep the Tauri app, or switch to the touch web kiosk.~~ **Decided Dec 2:** keep the Rust (Tauri) app, connected directly to the database.
- **Staff home:** keep the tiles screen as the landing page after sign-in, or land on Today.
- **Business details:** services, lengths, prices (placeholders are $0), weekly hours, lunch breaks and booking rules. Being collected with `docs/healing-hideaway-business-details.xlsx`. Which treatments are offered at which lengths matters more now that length comes first. Once the website admin exists, these are entered there (a workbook import is planned for later).
- **Treatment descriptions:** one description shared by the website and the kiosk (assumed in the admin spec), or separate ones.
- **Gift cards:** how they're sold, issued and redeemed. Square's Gift Cards API is a candidate.
- **Required client details:** placeholder rule is name plus a phone or email.
- **Hosting:** the database is on the business network (Dec 2). Still open: where the website runs, and the public HTTPS endpoint for processor webhooks.
- **npm audit:** 3 findings in SvelteKit server features this static app doesn't use; the only fix is SvelteKit 3. Revisit before going live.

---

## Next steps

1. Pick the processor (ask Lindsey what she uses now), open a sandbox account, and prototype one in-person charge from Rust against the sandbox or simulated reader.
2. Decide when clients pay, how tips are taken on cards, and the cancellation policy.
3. Install 0.2.0 on the office machine (SSH first) and run the checks in `kiosk/deploy/README.md`.
4. Get the business details workbook filled in, then load the real menu, prices and hours.
5. Build the website POC (.NET 10 Blazor) from `claude/healing-hideaway-website-poc-spec.md`: first build `healing_hideaway_dev` from the migration scripts with DbUp, then the site, the kiosk booking-order change, and the Website admin section from `claude/healing-hideaway-site-admin-spec.md`.
6. Build the remaining Nov 20 designs into the kiosk app: Check out from Home, staff sidebar on every screen, staff Calendar with Block time, Record payment with amount and tip, QR code on Done. Add the Concept C startup splash (`kiosk/src/lib/Splash.svelte`).
7. Connect the kiosk to SQL Server (`MssqlStore`, see the plan above) so bookings survive restarts and match the website.
8. Decide hosting and connect the payment processor (webhooks need public HTTPS).
9. Gift cards in both the app and the site.
10. Plan the migration off MassageBook, then remove the sample clients before real use.
