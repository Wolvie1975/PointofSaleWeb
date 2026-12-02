# Healing Hideaway: Website POC Build Spec

_For a coding agent. Written Wed Nov 25, 2026._

Build a **working proof of concept of the Healing Hideaway website**: the public client pages (home, booking, confirmation, appointment page) and the **staff area** (today, calendar with time blocking, clients and private notes, payments with tips, schedule). It must be **responsive**: the same pages work on desktop and phone.

| Reference | Where |
|---|---|
| Designs (source of truth for layout and copy) | Canvas https://claude.ai/artifact/1icYNL4LKo48pPNp7kcbfC. Pages: **Website** (desktop), **Mobile web** (phone), **Staff** (desktop staff screens) |
| Design system (colors, type, spacing) | https://claude.ai/code/artifact/65b8b5a7-4789-4452-addf-09b6e6d5cdeb (Healing Hideaway Kiosk, "Evening Retreat") |
| Code | https://github.com/Wolvie1975/PointofSale (Cargo workspace: `pos`, `kiosk-core`, `kiosk/src-tauri`) |
| Project decisions | `claude/healing-hideaway-pos-progress.md` in this project |

> **Ground rules for the agent**
> - Read the repo first, especially `kiosk-core` (availability, store, clients, notes, staff PIN) and `claude/healing-hideaway-pos-progress.md`. Reuse `kiosk-core`; don't rewrite booking rules.
> - Work on a branch. Keep the kiosk app building and its tests passing.
> - Don't invent business facts. Use the placeholders listed under **Content placeholders**.
> - No card data anywhere. Payment processing is **out of scope** for this POC (see **Payments**).

---

## 1. Scope

| In the POC | Not in the POC (later) |
|---|---|
| Public pages: Home, Book, Booked, Your appointment | Real payment processor (Square or Stripe, not chosen) |
| Add to calendar: `.ics` file and Google Calendar link | Sending real email or SMS (log to console instead) |
| Staff sign-in (email + password) and staff session | Passkeys and authenticator codes (show the buttons, disabled, "Coming soon") |
| Staff: Today, Calendar + Block time, Clients, Client (notes + bookings), To record, Record payment (amount + tip), Schedule (read-only) | Editing weekly hours and booking rules; adding time off |
| Desktop layout with sidebar; phone layout with bottom tab bar | Gift cards; client accounts; change/cancel online |
| In-memory store seeded with sample data, behind a store trait | SQL Server persistence (planned; keep the trait ready) |
| Rust API (Axum) using `kiosk-core` | Hosting and deployment |

---

## 2. Stack and repo layout

| Layer | Choice | Notes |
|---|---|---|
| API | **Rust, Axum**, new crate `web-api` in the workspace | Depends on `kiosk-core`. Async (`tokio`). JSON with `serde` |
| Frontend | **SvelteKit + Svelte 5 + TypeScript** in `web/` | Same framework as the kiosk so staff screens can be shared later. Use `adapter-node` or `adapter-static` with SPA fallback; the API is separate |
| Fonts | `@fontsource/dm-sans` (400, 700), `@fontsource/dm-serif-display` (400) | Self-hosted, no Google Fonts requests |
| Dates | `chrono` + `chrono-tz` (Rust); store **UTC**, business time zone **America/Chicago** | |
| QR (later use) | `qrcode` crate | Only needed by the kiosk; the website only serves the linked page |
| Passwords | `argon2` | |
| Tests | `cargo test`; Playwright for a few end-to-end checks | |

```
PointofSale/
├── Cargo.toml              add "web-api" to [workspace] members
├── kiosk-core/             extend (see section 6); keep it UI-free and clock-free
├── web-api/
│   ├── Cargo.toml
│   └── src/
│       ├── main.rs         config, router, server
│       ├── routes_public.rs
│       ├── routes_staff.rs
│       ├── auth.rs         staff sign-in, sessions, CSRF check
│       ├── ics.rs          .ics text + Google Calendar URL
│       └── state.rs        AppState { store: Arc<dyn Store>, ... }
└── web/
    ├── package.json
    └── src/
        ├── app.css             tokens + base styles (section 3)
        ├── lib/api.ts          typed fetch wrappers
        ├── lib/ui/             Button, Choice, Card, Badge, Field, Sheet/Dialog, MoneyInput
        ├── lib/booking/        ServicePicker, MonthCalendar, SlotGrid, DetailsForm, Summary
        ├── lib/staff/          StaffShell (sidebar ↔ tab bar), Today, Calendar, BlockTimeDialog,
        │                       ClientList, ClientDetail, ToRecord, RecordPaymentDialog, Schedule
        └── routes/             see section 4
```

> **Note:** Build `lib/staff/*` so it doesn't depend on website-only code. A later step moves it into a shared package that the kiosk also uses ("staff screens are the same on kiosk and web").

---

## 3. Design system

Use these as CSS custom properties in `web/src/app.css`. All sizes in `rem` off a 16px root on the web (the kiosk uses 18px).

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
- Touch targets **≥ 44px** on phone (designs use ~48–56px). Visible keyboard focus (3px `--text` outline, 3px offset) on everything.
- **Vertical scrolling only.** Nothing scrolls sideways at any width.

### Breakpoints

| Width | Public pages | Staff area |
|---|---|---|
| ≥ 1000px | Desktop layouts (canvas **Website** page) | Left **sidebar** (canvas **Staff** page) |
| 700–999px | Desktop layouts, columns wrap | Sidebar, narrower content; two-column screens stack |
| < 700px | Phone layouts (canvas **Mobile web** page) | **Bottom tab bar** (canvas **Mobile web**, second row); dialogs become **bottom sheets** |

---

## 4. Pages and routes

Artboard names refer to the canvas. Build each page to match its artboard's layout and copy.

### Public

| Route | Desktop artboard | Phone artboard | What it does |
|---|---|---|---|
| `/` | Web · Home | Home | Hero with "Book a massage"; **Next open times** card (next 3 open slots from the API); Services (4 cards with lengths and `[PRICE]`); Hours & location; About Lindsey (`[PHOTO]`, `[BIO]`); footer with **Staff sign-in**. Phone: compact header with **Book** and a **Menu** button that opens a simple nav sheet |
| `/book` | Web · Book | Book | One page, three steps: **1** service (cards) + length (choices with price); **2** month calendar + times for the chosen day; **3** name, phone, email. Summary card with **Confirm booking**. Desktop: steps left, summary right. Phone: one column, summary at the end |
| `/booked/:token` | Web · Booked | Booked | Confirmation: details, "We've sent the details to …" (POC: log the email), **Add to calendar** (desktop links to `/appointment/:token`; phone shows the two calendar buttons inline), check-out reminder, change/cancel = "Call or text `[PHONE]`" |
| `/appointment/:token` | (phone design works at all widths) | Your appointment | Opened from the kiosk QR code and from Booked. Treatment, day, time range, "With Lindsey", address + **Get directions**, price + "Paid at your appointment". Buttons: **Apple Calendar or Outlook** (`/api/appointments/:token.ics`) and **Google Calendar** (template URL). **Never show the client's name.** "This link stops working after your appointment." Expired or unknown token → friendly "This link has expired" page with a link home |

Booking behavior (must match the kiosk):
- Lengths 30, 60 or 90 min per service; start times every 30 min; **24 hours' notice**; 15 min between clients; closed Tue, Thu, Fri; lunch and blocks unavailable. All of this comes from `kiosk-core`, not the frontend.
- Calendar day states: past and closed (bare, dim), open, **Few left** (1–2 open slots, accent label), **Full** (dashed). Can't go before the current month.
- Changing service or length clears an incompatible time and refetches availability.
- **Confirm booking** is disabled until a service, length, time and name plus phone or email are set. The server re-checks the slot inside the create call; if it was just taken, show "That time was just taken. Please pick another." and refresh the times.
- Web forms **may** use browser autocomplete (`name`, `tel`, `email`). (The kiosk turns it off; the web doesn't need to.)
- No payment on booking: "Payment is taken at your appointment."

### Staff

All staff routes require a staff session; otherwise redirect to `/staff/sign-in`.

| Route | Desktop artboard (Staff page) | Phone artboard (Mobile web) | What it does |
|---|---|---|---|
| `/staff/sign-in` | Web · Staff sign-in | Staff sign-in | Email + password. Passkey button shown but disabled ("Coming soon"). Errors: "That email and password don't match." Rate limit (section 7) |
| `/staff` | A1 · Today | Staff · Today | Today's appointments in time order (with lunch and open gaps as dashed rows), badges, **Record payment** on unpaid ones; **Up next** card with that client's latest private note; **Needs attention** for earlier unpaid visits. Phone: Up next first |
| `/staff/calendar` | A3 · Calendar | Staff · Calendar | Month grid: booking count (desktop text, phone dots), unpaid count on past/today, Closed, partial block ("Block"), fully blocked (dashed). Tap a day → its appointments and blocks in time order with badges. **Block time** (open days from today on) opens the Block time dialog/sheet. **Remove** on a block |
| `/staff/clients` | B1 · Clients (list part) | Staff · Clients | Search by name, phone or email; rows show contact, booking count, notes count, unpaid count, next visit. Desktop: list and selected client side by side. Phone: list → `/staff/clients/:id` |
| `/staff/clients/:id` | B1 · Clients (detail part) | Staff · Client | Contact (phone: **Call** and **Text** links), **Bookings** (newest first, badges, Record payment / Edit payment), **Private notes** ("🔒 Staff only. Clients never see these."): add, edit, delete, with created/edited times |
| `/staff/to-record` | B2 · To mark paid | Staff · To record | Visits that have happened and have no payment recorded, split **Today** / **Earlier**. Sidebar/tab shows the count |
| `/staff/schedule` | A2 · Schedule | Staff · Schedule | Read-only in POC: weekly hours, lunch, closed days, booking rules, upcoming time off; **Block part of a day ›** links to the calendar. Edit buttons disabled with a tooltip "Not in the POC" |

Staff navigation (`StaffShell`):
- Items: **Today, Calendar, Clients, To record (count), Schedule**. Desktop: sidebar on every staff page, current item highlighted (`aria-current="page"`). Phone: bottom tab bar with icon + label, same items.
- Top bar uses `--staff-band` with an accent bottom border and a "Staff · {section}" label, so it's obvious this is the staff area. Account button → **Sign out**.
- No "Close app" on the web (kiosk only).

Dialogs (desktop centered dialog; phone bottom sheet; both trap focus, close on Esc and on Cancel):

**Record payment** (artboards: Record payment, Staff · Record payment)
- Header: client, treatment, date/time, "Booked at `[PRICE]`".
- **Amount paid** and **Tip**: separate money inputs (`inputmode="decimal"`), stored as integer cents. Amount starts empty; offer "Use booked price" as a quick fill.
- Quick tips: **No tip / 15% / 20% / 25%** of the amount paid; typing a tip switches to custom.
- **Total** = amount + tip, shown live, never stored.
- **Save payment** disabled until amount > 0. Tip ≥ 0. After saving, the booking shows **Paid** and "Paid $X + $Y tip = $Z"; **Edit payment** reopens with the saved values. Keep an edit history server-side.
- Footnote: "Take payment on your phone first." (Card processing comes later.)

**Block time** (artboards: A3 · Calendar, Staff · Calendar)
- **Part of the day** (From / Until steppers in 30-min steps, inside that day's hours, Until > From) or **All day**.
- Reason (private): **Personal, Break, Errand, Admin**.
- If it overlaps a booking: warning "Overlaps a booking: {name} at {time}. Their booking stays. Contact them if you need to move it." Saving is still allowed.
- Save button label states the action: "Block 2:00 PM – 3:30 PM" / "Block the whole day".
- Blocked time is **Unavailable** on public pages immediately.

---

## 5. API

Base path `/api`. JSON. Times are ISO 8601; money is integer cents. Errors: `{ "error": "<code>", "message": "<human text>" }`.

### Public (no auth)

| Method | Path | Returns / does |
|---|---|---|
| GET | `/services` | Services with options `{minutes, priceCents}` |
| GET | `/availability/next?count=3` | Next open slots (for Home), using the shortest length |
| GET | `/availability/month?year&month&minutes` | Per day: `past | closed | open | limited | full` |
| GET | `/availability/day?date&minutes` | Slots `{start, label, status: open | unavailable}`. **No names, no reasons** |
| POST | `/bookings` | Body: serviceId, minutes, date, start, client `{name, phone?, email?}`. Validates, re-checks the slot atomically, creates the booking, returns `{ token, booking summary }`. 409 `slot_taken` if taken |
| GET | `/appointments/:token` | Treatment, length, start/end, address, price, status. **No client name or contact** |
| GET | `/appointments/:token.ics` | `text/calendar; charset=utf-8`, `Cache-Control: no-store`. UID stable per booking; 2-hour reminder; CRLF line endings; escape `, ; \` and newlines |
| GET | `/appointments/:token/google` | 302 to the Google Calendar template URL (`action=TEMPLATE&text&dates=START/END&details&location`, UTC `YYYYMMDDTHHMMSSZ`) |

Unknown or expired tokens → 404 with no detail.

### Staff (session cookie + CSRF header required)

| Method | Path | Returns / does |
|---|---|---|
| POST | `/staff/session` | Sign in (email, password) → sets session cookie |
| DELETE | `/staff/session` | Sign out |
| GET | `/staff/day?date` | Appointments (with client name, service, price, payment) + blocks + hours for that day |
| GET | `/staff/month?year&month` | Per day: booking count, unpaid count, closed, partial/full block |
| GET | `/staff/clients?q` | Client list rows |
| GET | `/staff/clients/:id` | Client, bookings, notes |
| POST | `/staff/clients/:id/notes` | Add note |
| PATCH / DELETE | `/staff/notes/:id` | Edit / delete note |
| PUT | `/staff/bookings/:id/payment` | Body `{paidCents, tipCents}`. 422 if paid ≤ 0 or tip < 0. Records who/when; keeps previous values in history |
| GET | `/staff/to-record` | Past and today's bookings with no payment |
| GET | `/staff/blocks?from&to` | Blocks in range |
| POST | `/staff/blocks` | Body `{date, allDay, start?, end?, reason}`. Returns the block plus any overlapping bookings (for the warning) |
| DELETE | `/staff/blocks/:id` | Remove block |
| GET | `/staff/schedule` | Weekly hours, lunch, rules, time off (read-only in POC) |

Generate `web/src/lib/api.ts` types from the Rust structs (e.g. `ts-rs` or hand-written to match). Keep field names camelCase on the wire (`#[serde(rename_all = "camelCase")]`).

---

## 6. `kiosk-core` changes

Extend, don't fork. Keep it free of UI, HTTP and the system clock (pass `now` in).

1. **Store trait.** If the store isn't behind a trait yet, put it behind one (async-ready, as planned for SQL Server). Implement `MemoryStore` with seed data. `web-api` holds `Arc<dyn Store>` behind a lock or uses interior locking.
2. **Payments on bookings:** `paid_cents: Option<i64>`, `tip_cents: i64`, `paid_at`, `paid_by`, plus `payment_history: Vec<PaymentEdit>`. A booking is "to record" when it has started and `paid_cents` is `None`. Totals are derived.
3. **Blocks with reasons:** `Block { id, date, all_day, start, end, reason, created_at }`. Availability already treats blocks as unavailable; make sure all-day blocks close the whole day and that the client month view shows such a day as `full`/unavailable (not as "Blocked").
4. **Appointment tokens:** random 128-bit (base62/base64url), mapped to a booking, valid until the appointment ends. Never derived from the booking ID.
5. **Staff queries:** bookings by date range with client and payment; month summary; client search; to-record list.
6. **Validation:** name required; phone (7+ digits) or email required; same rules as the kiosk.

Add unit tests for: payment validation and history; to-record selection; block overlap detection; all-day block making a day unavailable; token expiry; `.ics` escaping and CRLF.

---

## 7. Security and privacy

> **These are requirements, not suggestions.**
> - **Public endpoints never return another client's name, contact or the reason a time is unavailable.** Test this.
> - **Staff auth:** one staff user from env: `HH_STAFF_EMAIL`, `HH_STAFF_PASSWORD_HASH` (argon2). Never commit real values; add them to `.env.example` with dummy values.
> - **Sessions:** random session ID in an `HttpOnly; Secure; SameSite=Strict; Path=/` cookie; server-side session store; idle timeout **30 minutes** on the web; sign-out deletes it.
> - **CSRF:** all staff mutations require an `X-HH-CSRF` header matching a per-session token (plus SameSite=Strict).
> - **Rate limits:** sign-in 5 failures per 15 minutes per IP + email, then 429 with "Too many attempts. Try again in a few minutes." Booking creation ~10/hour per IP.
> - **Tokens:** unguessable, expiring, single-booking; 404 for anything invalid.
> - **Headers:** `Content-Security-Policy` (self only; no inline scripts), `X-Content-Type-Options: nosniff`, `Referrer-Policy: same-origin`, `Strict-Transport-Security` when served over HTTPS.
> - **No card data** fields anywhere. No logging of client contact details beyond what's needed (log booking IDs, not names).
> - Private notes are staff-only on every endpoint.

---

## 8. Payments

Payment processing is **out of scope** for this POC; card payments will later go through a third-party processor (Square or Stripe, undecided). For now:
- Booking takes no payment.
- Staff record payments manually with **Record payment** (amount + tip).
- Design the payment record so a later processor integration can fill it: add an optional `processor_ref` and `method: Manual | Card` now, always `Manual` in the POC.

---

## 9. Content placeholders

Use exactly these until real content arrives: `[PRICE]` (all prices; seed data may use 0 internally but display `[PRICE]`), `[ADDRESS]`, `[PHONE]`, `[EMAIL]`, `[PHOTO]`, `[BIO]`. Hours are the placeholders in `Schedule::healing_hideaway_default`, labeled "Placeholder hours until the business details are filled in." Sample clients: Avery Example, Jordan Sample, Riley Test (the repo's seed data).

Email/SMS: write a `Notifier` trait with a `ConsoleNotifier` that logs "Would email {masked address}: Booking confirmed …".

---

## 10. Build order

1. **Read** the repo and the progress notes; run the existing tests.
2. **`kiosk-core`:** store trait (if needed), payments, blocks with reasons, tokens, staff queries, tests.
3. **`web-api`:** public routes, `.ics` and Google link, then staff auth and staff routes. Integration tests with `axum::Router` + `tower::ServiceExt`.
4. **`web/` foundation:** tokens, fonts, base components, API client, breakpoints.
5. **Public pages:** Home → Book → Booked → Your appointment, desktop then phone.
6. **Staff shell:** sign-in, sidebar ↔ tab bar, sign-out, session expiry.
7. **Staff pages:** Today → Calendar + Block time → Clients + Client + notes → To record + Record payment → Schedule.
8. **Polish:** accessibility pass, empty and error states, rate limits, headers.
9. **README:** how to run (`cargo run -p web-api`, `npm run dev` in `web/`), env vars, seed data, and known gaps.

---

## 11. Acceptance checklist

| # | Check |
|---|---|
| 1 | Home, Book, Booked and Your appointment match their canvas artboards at 1440px and 390px |
| 2 | No horizontal scrolling at any width from 320px to 1920px |
| 3 | A full booking works on desktop and phone with keyboard only and with touch |
| 4 | Closed days, past days, Few left, Full and Unavailable slots show as designed; times respect 24 hours' notice |
| 5 | Booking the same slot twice: the second request gets "That time was just taken…" |
| 6 | Public API responses contain no client names, contact details or block reasons (automated test) |
| 7 | `/appointment/:token` shows no client name; the `.ics` imports into Apple Calendar and Google Calendar at the right local time with a 2-hour reminder |
| 8 | Expired/unknown token shows the expired page; API returns 404 |
| 9 | Staff pages redirect to sign-in without a session; 5 bad passwords trigger the rate limit |
| 10 | Staff sidebar on desktop and tab bar on phone, on every staff page, with the current item marked |
| 11 | Calendar: tapping a day shows its appointments and blocks; blocks appear/disappear immediately and make public slots Unavailable |
| 12 | Block time warns about overlapping bookings and still saves |
| 13 | Record payment: amount and tip separate, quick tips correct, total correct, save disabled at $0, edit keeps history; booking shows Paid with the breakdown and leaves To record |
| 14 | Notes: add, edit, delete; never visible outside staff routes |
| 15 | All staff mutations fail without the CSRF header |
| 16 | `cargo test` passes for the whole workspace, including the kiosk |

---

## 12. Open questions (don't block the POC; note assumptions in the README)

- When clients pay (at booking or at the appointment) and how card tips are taken.
- Change/cancel online, and the cancellation policy.
- Real hours, prices, address and bio.
- Hosting (homelab or cloud); the POC runs locally.
- Gift cards and client accounts.
