# Healing Hideaway: Website Admin Build Spec

_For a coding agent. Written Mon Nov 30, 2026; updated Wed Dec 2 (**.NET 10 Blazor**; content tables already exist in the database scripts). Extends `claude/healing-hideaway-website-poc-spec.md` (read that first; its ground rules, design system, security rules and stack all apply here). Database: `claude/healing-hideaway-database-design.md` and `claude/migrations/`._

**Decision (Nov 30): Concept A.** Staff manage the site's content in a **Website** section of the staff area: one plain form per kind of content, and a save goes live within a minute. There is no draft and publish step (Concept B was considered and not chosen).

The section manages **site content only**: services and prices, business details, policies, home page text, photos, search listing and Google tag. Appointments, clients, payments and schedule stay in the existing staff screens.

| Reference | Where |
|---|---|
| Designs | Canvas https://claude.ai/artifact/1icYNL4LKo48pPNp7kcbfC, page **Site admin**, row **Concept A**: A1 Overview, A2 Services & prices, A3 Business details & policies, A4 About & photos, A5 Search & Google, Phone · Services & prices. (Row B is the rejected concept: ignore it.) |
| Website POC spec | `claude/healing-hideaway-website-poc-spec.md` in this project |
| Code | https://github.com/Wolvie1975/PointofSale |

> **Ground rules**
> - Content lives in the shared SQL Server database (tables already created by `V1__schema.sql`). The website and the Rust kiosk read the **same** rows, so one edit changes both. Any schema change is a new numbered migration script.
> - **Hours stay in Schedule.** The Website section shows them read-only and links to Schedule. Never store hours twice.
> - Treatments are **hidden, never deleted**. Bookings keep a snapshot of the treatment name and price they were booked at.
> - Text is plain text. No HTML or Markdown from staff; everything is escaped on output.
> - Empty fields fall back to the existing placeholders (`[PRICE]`, `[ADDRESS]`, `[PHONE]`, `[EMAIL]`, `[PHOTO]`, `[BIO]`) on the site, and are **left out** of the JSON-LD.

---

## 1. Scope

| In this build | Later |
|---|---|
| Overview with readiness checklist | Import from the business details workbook (show the button disabled, "Coming soon") |
| Services & prices: add, edit, hide, reorder; lengths and prices per treatment | Gift cards section (waits on the payment processor) |
| Business details: contact, location, "Getting here", policies | Editing hours from the Website section (they stay in Schedule) |
| About & photos: home page top text, Lindsey's photo, bio, credentials, share image | Drafts, preview-before-publish, version restore (Concept B) |
| Search & Google: search title and description for Home and Book, plus the Site settings fields from section 13.2 of the POC spec | Multiple staff users and roles |
| Phone layouts for every screen | |

---

## 2. Routes and navigation

| Route | Artboard | Replaces |
|---|---|---|
| `/staff/site` | A1 · Website overview | |
| `/staff/site/services` | A2 · Services & prices (phone: Phone · Services & prices) | |
| `/staff/site/business` | A3 · Business details & policies | |
| `/staff/site/about` | A4 · About & photos | |
| `/staff/site/search` | A5 · Search & Google | `/staff/settings` from POC spec 13.2 (redirect the old route here) |

- **Desktop sidebar:** after Schedule, a small "Website" label, then Overview, Services & prices, Business details, About & photos, Search & Google. Current item gets `aria-current="page"`.
- **Phone:** the tab bar keeps its five items. The account menu gains **Website**, which opens `/staff/site`; inner pages show a "‹ Website" back link in the top bar.
- Header label reads "Staff · Website". **View website** opens `/` in a new tab.
- All routes need a staff session (redirect to sign-in), send `noindex`, and never load the Google tag.

---

## 3. Screens

### 3.1 Overview (`/staff/site`)
- "N of 6 ready to go live" with a progress bar (`role="img"` plus a text label). The six required sections: Services & prices, Business details, Hours, About Lindsey, Home page text, Policies.
- A card per section with a **Ready / To fill in** badge (word, never color alone), one line saying what's missing, and a link to its screen. Search & Google shows **Optional**; Gift cards shows **Later** (dashed, no link).
- Readiness comes from the server (`SiteContentService.GetStatusAsync()`):

| Section | Ready when |
|---|---|
| Services & prices | Every visible treatment has a price on every length it offers, and each of 30/60/90 has at least one visible treatment |
| Business details | Phone or email set, and street, city, state and ZIP set |
| Hours | Schedule has at least one open day (always true with the placeholder hours) |
| About Lindsey | Photo with description, and bio set |
| Home page text | Heading and intro set (seeded, so ready by default) |
| Policies | Cancellation policy set |

- "One edit, every place" card explaining where content shows (website, office screen, Google).

### 3.2 Services & prices (`/staff/site/services`)
- **Menu table:** rows = treatments in display order; columns 30 / 60 / 90 min (price, `[PRICE]` if missing, or "Not offered"), and ↑/↓ reorder buttons (disabled at the ends). Hidden treatments show a **Hidden** badge and sit at the bottom.
- Below the table: "What clients see at each length" (one line per length, generated) and a warning if any length has no visible treatment ("No treatment is offered at 30 min, so 30 min can't be booked.").
- **Edit panel** (desktop: beside the table; phone: the card expands in place):
  - Name (required, ≤ 40 chars), short description (≤ 120 chars, live count; shown on Home, Book and the office screen).
  - Lengths and prices: a checkbox per length plus a money input (`inputmode="decimal"`, stored as integer cents). At least one length required. An offered length needs a price > 0 to save.
  - "Show on the website and office screen" checkbox. Turning it off hides the treatment from booking; existing bookings keep it.
  - Generated note for lengths not offered, e.g. "Deep tissue is offered as a 60- or 90-minute session." (the same text Book uses).
  - **Save {name}** (disabled until valid) and **Cancel**. Footnote: "Price changes apply to new bookings. Upcoming bookings keep the price they were booked at."
- **Add a treatment** opens the panel empty.
- There is **no delete**. If a treatment has never been booked, a "Remove" action may be added later; not in this build.

### 3.3 Business details (`/staff/site/business`)
- **Contact:** business name (seeded "Healing Hideaway"), therapist's name (seeded "Lindsey"; used for "With Lindsey"), phone, email, "Clients can text this number" (switches "Call or text" / "Call" in copy).
- **Location:** street, suite/unit (optional), city, state, ZIP; "Getting here" (≤ 300 chars, shown on Your appointment).
- **Policies:** cancellation policy (≤ 600 chars; shown on Book above Confirm booking and on Booked), "Before your visit" (optional, ≤ 300 chars; shown on Booked and Your appointment).
- **Hours** card: read-only summary from `Schedule`, badge "From Schedule", button "Change hours in Schedule ›".
- **Preview** of the Your appointment address block, updating as you type.
- One **Save business details** button and **Discard changes**. Validation: phone 7+ digits if set; email format if set; ZIP 5 digits or ZIP+4.

### 3.4 About & photos (`/staff/site/about`)
- **Top of the home page:** small line above the heading (≤ 60), heading (≤ 60, line breaks allowed, max 2 lines), intro (≤ 240). "Payment is taken at your appointment." is appended by the site, not editable. Seeded with the current Home copy.
- **About Lindsey:** photo, photo description (**required** once a photo is set), bio (≤ 600), credentials (optional, ≤ 120).
- **Picture for shared links** (`og:image`, 1200×630): falls back to Lindsey's photo, then to the static placeholder.
- **Preview** of the hero and About section, updating as you type.
- **Save home page** and **Discard changes**.

### 3.5 Search & Google (`/staff/site/search`)
- **Search listing:** a Home / Book toggle; page title (≤ 60) and description (≤ 160) with live counts and a rough Google result preview. Seeded with the titles and descriptions in POC spec 13.1. Badge "Always on".
- **Google tag:** the three fields, validation, snippet detection, Clear buttons and save message from POC spec 13.2, unchanged. Snippet detection shows the inline warning "That looks like the whole snippet. Paste just the ID." with a **Use G-…** button when an ID can be pulled out.
- "Ask visitors before measuring" checkbox (default on) controls whether the consent banner shows. If off, consent stays **denied** for everything (no banner, no measuring); it never defaults to granted.
- **Right now** card: what's on (search listing, sitemap, business info) and whether the Google tag is on, plus the note that it only loads on Home and Book.
- **Outside this site** card: the owner tasks from POC spec 13.5.

### Shared behavior
- Unsaved changes: leaving the page asks "Leave without saving?" (Blazor `NavigationLock` with `ConfirmExternalNavigation`).
- After save: "Saved. The site will use these within a minute." and the form resets its dirty state.
- Each screen keeps the design system rules: selected = accent fill + ✓, badges carry words, 44px+ targets, visible focus, vertical scrolling only.

---

## 4. Data (already in the database)

The tables, constraints and history for this section are in `V1__schema.sql`; no new tables are needed. Scaffolded EF Core entities in `HealingHideaway.Data` map them.

| Screen | Tables | Notes |
|---|---|---|
| Services & prices | `hh.service`, `hh.service_option` | `price_cents` NULL = `[PRICE]`. `is_visible` hides; there's no delete. `sort_order` for ↑/↓. Temporal history kept automatically; set `updated_at` / `updated_by` on each save |
| Business details | `hh.business_info` (single row, id 1) | CHECKs enforce phone digits, email shape, state code, ZIP format |
| About & photos | `hh.home_content` (single row), `hh.image`, `hh.image_variant` | CHECK: a photo needs `photo_alt` |
| Search & Google | `hh.seo_page` (`Home`, `Book`), `hh.site_settings` (single row; `ask_consent`) | CHECKs enforce ID shapes; full formats validated in C# |
| Hours (read-only) | `hh.weekly_hours`, `hh.booking_rules` | Edited in Schedule (later) |

- **Booking snapshots** already exist: `hh.booking.service_name` and `price_cents` are copied by `hh.usp_create_booking`. Editing or hiding a service never changes existing bookings.
- **Booking rules:** `usp_create_booking` refuses a service that's hidden, not offered at that length, or has no price (`price_not_set`), unless `@allow_unpriced = 1` in Development (`HH_ALLOW_UNPRICED`).
- **Readiness** (section 3.1) is computed in `SiteContentService.GetStatusAsync()` from these tables (a SQL view is fine too, as a new migration, if the kiosk ever needs it).
- **Phone numbers** are stored as digits only (`phone_digits`); format them for display.

Unit and integration tests: service validation (lengths, prices, name), hidden services excluded from `v_service_menu`, booking snapshot unchanged after an edit, readiness for each section, history rows written on each edit.

---

## 5. Services and endpoints

No JSON API (website POC spec, section 5). Site admin pages are Interactive Server components calling these services, all requiring an authenticated staff session:

| Service | Does |
|---|---|
| `SiteContentService` | Get/save business info, home content, SEO pages, site settings; readiness status; history via `TemporalAll()` |
| `MenuService` | List all services (including hidden) in order; create; update name, description, options, visibility; reorder. Validation in 3.2 |
| `ImageService` | Upload, re-encode and store images; set the home photo and share image (section 6) |

Public reads (Home, Book, footer, JSON-LD, `Seo.razor`) go through the same services' public methods, cached **60 seconds** in `IMemoryCache` and returning only public fields. Saving clears the cache entry so this server shows the change at once; the kiosk picks it up within its own 60-second cache.

HTTP endpoint: `GET /images/{id}/{width}.webp` serves `hh.image_variant` with `Cache-Control: public, max-age=31536000, immutable`.

Validation failures show inline field errors (no HTTP status codes involved). The server re-validates everything the browser checks, and the database CHECKs are the last line.

---

## 6. Photos

- Accept JPEG or PNG up to 10 MB (Blazor `InputFile` with `maxAllowedSize`), at least 1200 px on the long side. Check the real type from the file's bytes, not the name or header.
- Decode and **re-encode** server-side with **SkiaSharp** to WebP at fixed sizes (400, 800, 1200 px wide; 1200×630 for the share image). This strips EXIF/GPS data and any embedded content. Never store or serve the original upload.
- Store in `hh.image` and `hh.image_variant`. Served from our own origin (`/images/{id}/{width}.webp`), so the self-only CSP doesn't change.
- Crop: the POC may center-crop to 4:5 (portrait) and 1200:630 (share image); a crop tool can come later.
- Upload rate limit: 20 per hour per staff session.

---

## 7. Security

All of POC spec section 7 applies. In addition:
- Every site admin page and service method requires an authenticated staff session; re-check it on each save so an expired session can't save through an open circuit. Test it.
- Plain text only: reject nothing for containing `<`, but always encode on output (Razor does by default). Never render content with `MarkupString`.
- Length limits enforced in the service, not just the browser; the database CHECKs and column sizes back them up.
- Content history records who and when (`updated_by`, temporal history); log record ids, not content.
- Public content methods never return history, `updated_by`, or Site settings fields other than what POC spec 13.2 makes public.

---

## 8. Build order

Fits after step 7 of the POC spec's build order (staff pages), before polish. The tables already exist from the migrations.

1. `HealingHideaway.Core`: `MenuService`, `SiteContentService`, `ImageService` with validation and readiness; integration tests against `healing_hideaway_test`.
2. Public pages read their content from these services (Home, Book, Booked, Your appointment, footer, JSON-LD, `Seo.razor`), replacing any hard-coded copy.
3. Staff sidebar group, then Overview → Services & prices → Business details → About & photos → Search & Google (with the Site settings fields), desktop then phone.
4. `/images/{id}/{width}.webp` endpoint.
5. README: where content is edited, the Development flag for unpriced bookings.

The Rust kiosk reading the same content is part of the kiosk's own database work, not this build.

---

## 9. Acceptance checklist

| # | Check |
|---|---|
| 1 | Each screen matches its Concept A artboard at 1440px and 390px; no horizontal scrolling from 320px to 1920px |
| 2 | Changing a price shows on Home and Book within a minute (immediately on this server), with no restart |
| 3 | An existing booking keeps its old price and treatment name after the service is edited or hidden |
| 4 | Hiding a treatment removes it from Book and the JSON-LD (`v_service_menu`); it stays on past and upcoming bookings in staff screens |
| 5 | A length with no visible treatment shows the warning in admin and can't be chosen on Book |
| 6 | Save is disabled until every offered length has a price > 0; the service also rejects it |
| 7 | Empty business fields show placeholders on the site and are absent from the JSON-LD |
| 8 | Hours appear read-only in the Website section and only change from Schedule |
| 9 | Overview readiness matches the rules in 3.1 for each section |
| 10 | Photo upload rejects non-images and small images, strips metadata, and serves WebP from our origin; a photo can't be saved without a description |
| 11 | Text containing `<script>` is shown literally on the site, never run |
| 12 | Site admin pages redirect to sign-in without a session, and saves fail once the session has expired |
| 13 | `/staff/settings` redirects to `/staff/site/search`; POC spec checks 20 and 21 still pass |
| 14 | `dotnet test` and `cargo test` pass; edits leave rows in the `hh_history` tables |

---

## 10. Open questions

- Should the kiosk ever show different (shorter) descriptions than the website? Assumed **no**: one description, ≤ 120 chars, works for both.
- Real menu, prices, address, bio and photo: still being collected in `docs/healing-hideaway-business-details.xlsx`. The workbook import (later) would fill these screens.
- Whether gift cards get their own admin screen depends on the payment processor (Square's Gift Cards API vs. building them ourselves).
