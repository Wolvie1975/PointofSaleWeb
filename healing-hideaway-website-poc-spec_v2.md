# Healing Hideaway: Website POC Build Spec

_For a coding agent. Written Wed Nov 25, 2026; updated Thu Nov 26 (booking order: length → time → treatment → details; stack: .NET 10, Blazor, SQL Server)._

Build a **working proof of concept of the Healing Hideaway website**: the public client pages (home, booking, confirmation, appointment page) and the **staff area** (today, calendar with time blocking, clients and private notes, payments with tips, schedule). It must be **responsive**: the same pages work on desktop and phone.

| Reference | Where |
|---|---|
| Designs (source of truth for layout and copy) | Canvas https://claude.ai/artifact/1icYNL4LKo48pPNp7kcbfC. Pages: **Website** (desktop), **Mobile web** (phone), **Staff** (desktop staff screens) |
| Design system (colors, type, spacing) | https://claude.ai/code/artifact/65b8b5a7-4789-4452-addf-09b6e6d5cdeb (Healing Hideaway Kiosk, "Evening Retreat") |
| Website code (this build) | The `PointofSaleWeb` repo. Branch off `development` |
| Clickable HTML POC | `HTML/` in this repo. Static pages built from the canvas, with the booking rules in `HTML/assets/js/data.js` and the finished styles in `HTML/assets/css/site.css`. Use it as the reference for layout, copy and behavior |
| Kiosk code (reference for booking rules) | https://github.com/Wolvie1975/PointofSale (Rust: `kiosk-core`, `kiosk/src-tauri`, Svelte UI in `kiosk/src`) |
| Project decisions | `claude/healing-hideaway-pos-progress.md` in this project |

> **Ground rules for the agent**
> - Read `HTML/` and the kiosk repo's `kiosk-core` (availability, store, clients, notes, staff PIN) and `claude/healing-hideaway-pos-progress.md` first. The website **ports** the kiosk's booking rules to C#; it must give the same answers, not new rules (see section 6).
> - Work on a branch off `development`. Don't change the kiosk repo except for step 5a.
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
| SQL Server schema and EF Core migrations; a store interface with an in-memory store (seeded) and a SQL Server store | A production SQL Server (not in the infrastructure yet) |
| .NET 10 Blazor Web App with the booking rules ported from `kiosk-core` | Moving the kiosk onto the shared SQL Server; hosting and deployment |

---

## 2. Stack and repo layout

| Layer | Choice | Notes |
|---|---|---|
| Runtime | **.NET 10 (LTS)**, C# | One solution, `HealingHideaway.slnx`, at the repo root |
| Web | **Blazor Web App** (`dotnet new blazor`), **Interactive Server** render mode per page | Static server rendering (SSR) for pages that don't need interactivity (Home, Booked, Your appointment, Staff sign-in); `@rendermode InteractiveServer` for Book and the staff pages. No WebAssembly, so there's no public JSON API to secure |
| HTTP endpoints | ASP.NET Core minimal APIs, only where a plain URL is needed | `.ics` download, Google Calendar redirect, staff sign-in and sign-out (see section 5) |
| Data | **SQL Server** through **EF Core 10** (`Microsoft.EntityFrameworkCore.SqlServer`) | The same database will be shared with the kiosk later, so this project owns the schema through EF Core migrations |
| Store | `IHideawayStore` with `MemoryStore` (seeded) and `SqlStore` (EF Core) | Pick with config `Store:Provider = Memory \| SqlServer`. `Memory` is the default until the SQL Server exists. For local SQL work, use the `mcr.microsoft.com/mssql/server:2022-latest` container |
| Fonts | DM Sans (400, 700) and DM Serif Display (400) woff2 files in `wwwroot/fonts` | Self-hosted, no Google Fonts requests. Copy them from `HTML/assets/fonts` |
| Dates | `TimeProvider` (injected, so tests can fix "now"); store **UTC** (`datetime2`); business time zone **America/Chicago** via `TimeZoneInfo.FindSystemTimeZoneById("America/Chicago")` | Never call `DateTime.Now` in the rules |
| Staff auth | ASP.NET Core **cookie authentication** (not full Identity) with an `ITicketStore` so sessions live on the server; passwords hashed with `PasswordHasher<T>` from `Microsoft.Extensions.Identity.Core` | Details in section 7 |
| QR (later use) | Not needed | Only the kiosk draws QR codes; the website only serves the linked page |
| Tests | **xUnit**; **bUnit** for components; `WebApplicationFactory` for endpoint and privacy tests; **Playwright for .NET** for a few end-to-end checks | |

```
PointofSaleWeb/
├── HealingHideaway.slnx
├── HTML/                              clickable POC (reference only; leave as is)
├── src/
│   ├── HealingHideaway.Core/          booking rules and domain; no ASP.NET, no EF, no clock (section 6)
│   │   ├── Schedule.cs  Availability.cs  Services.cs  Validation.cs
│   │   ├── Booking.cs  Block.cs  Client.cs  Note.cs  AppointmentToken.cs
│   │   ├── Calendar/IcsWriter.cs      .ics text + Google Calendar URL
│   │   ├── IHideawayStore.cs  INotifier.cs
│   │   └── HideawayService.cs         the operations listed in section 5
│   ├── HealingHideaway.Data/          EF Core: HideawayDbContext, entity configs, Migrations/, SqlStore, MemoryStore + seed
│   └── HealingHideaway.Web/           Blazor Web App
│       ├── Program.cs                 DI, auth, antiforgery, rate limits, headers, endpoints
│       ├── Endpoints/                 AppointmentEndpoints.cs (.ics, Google), StaffAuthEndpoints.cs
│       ├── Auth/                      sign-in throttle, ticket store, idle timeout
│       ├── Components/
│       │   ├── App.razor  Routes.razor
│       │   ├── Layout/                PublicLayout, StaffLayout (StaffShell: sidebar ↔ tab bar)
│       │   ├── UI/                    Choice, Card, Badge, Field, Sheet/Dialog
│       │   ├── Booking/               LengthPicker, MonthCalendar, SlotGrid, TreatmentPicker, DetailsForm, Summary
│       │   ├── Pages/                 Home, Book, Booked, Appointment, Expired
│       │   └── Staff/                 Today, Calendar, BlockTimeDialog, ClientList, ClientDetail,
│       │                              ToRecord, RecordPaymentDialog, Schedule, SignIn
│       └── wwwroot/                   app.css (tokens + styles, section 3), fonts/
└── tests/
    ├── HealingHideaway.Core.Tests/    rules, plus the shared rule cases (section 6)
    ├── HealingHideaway.Web.Tests/     bUnit + WebApplicationFactory
    └── HealingHideaway.E2E/           Playwright
```

> **Note:** Keep `Components/Staff/*` free of public-only code. If the kiosk ever moves to .NET (for example .NET MAUI Blazor Hybrid), these components can move into a Razor class library and be shared, which is how "staff screens are the same on kiosk and web" would become shared code. Until then the kiosk (Svelte) and the website share the design, not the components.

---

## 3. Design system

Use these as CSS custom properties in `src/HealingHideaway.Web/wwwroot/app.css` (start from `HTML/assets/css/site.css`, which already has them). All sizes in `rem` off a 16px root on the web (the kiosk uses 18px).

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
| `/book` | Web · Book | Book | One page, **four steps in this order**: **1** length (30 / 60 / 90 min, each listing the treatments offered at that length); **2** month calendar + open times **for that length**; **3** treatment (only those offered at the chosen length, with price); **4** name, phone, email. Summary card with **Confirm booking**. Desktop: steps left, summary right. Phone: one column, summary at the end |
| `/booked/:token` | Web · Booked | Booked | Confirmation: details, "We've sent the details to …" (POC: log the email), **Add to calendar** (desktop links to `/appointment/:token`; phone shows the two calendar buttons inline), check-out reminder, change/cancel = "Call or text `[PHONE]`" |
| `/appointment/:token` | (phone design works at all widths) | Your appointment | Opened from the kiosk QR code and from Booked. Treatment, day, time range, "With Lindsey", address + **Get directions**, price + "Paid at your appointment". Buttons: **Apple Calendar or Outlook** (`/api/appointments/:token.ics`) and **Google Calendar** (template URL). **Never show the client's name.** "This link stops working after your appointment." Expired or unknown token → friendly "This link has expired" page with a link home |

Booking behavior (must match the kiosk):
- Lengths 30, 60 or 90 min per service; start times every 30 min; **24 hours' notice**; 15 min between clients; closed Tue, Thu, Fri; lunch and blocks unavailable. All of this comes from `HealingHideaway.Core` (ported from `kiosk-core`), not from the components.
- Calendar day states: past and closed (bare, dim), open, **Few left** (1–2 open slots, accent label), **Full** (dashed). Can't go before the current month.
- **Order is fixed: length → time → treatment → details** (decided Nov 26). Times are computed for the chosen length only. The treatment step lists only treatments offered at that length (placeholder menu: 30 min Swedish; 60 min Swedish, Deep tissue, Prenatal; 90 min Swedish, Deep tissue, Hot stone) and says which aren't, e.g. "Hot stone is only offered as a 90-minute session."
- Changing the length refetches availability and clears the time (and the treatment if it isn't offered at the new length). Changing the time keeps the treatment.
- **Confirm booking** is disabled until a length, time, treatment and name plus phone or email are set. `CreateBooking` re-checks the slot inside a database transaction; if it was just taken, show "That time was just taken. Please pick another." and refresh the times.
- Web forms **may** use browser autocomplete (`name`, `tel`, `email`). (The kiosk turns it off; the web doesn't need to.)
- No payment on booking: "Payment is taken at your appointment."

### Kiosk: same booking order

The in-office app must use the same order. Canvas **Client** page: **1 · Length** (`Service.dc.html`: three large 30 / 60 / 90 choices), **2 · Time** (full calendar, "Showing open times for 60 min · Change length"; 7-day strip as the alternate), **3 · Treatment** (`Treatment.dc.html`: treatments for the chosen length with prices), **4 · Your details**, then Done. Top bar reads "Step N of 4". In the repo this means reordering the screens in `kiosk/src/lib/flow.svelte.ts` (screen order and `backFrom`), splitting the current Service screen into Length and Treatment, and updating step labels and footer hints. `kiosk-core` availability already takes `minutes`, so no rule changes are needed there. This step happens in the kiosk repo, not this one.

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

Staff navigation (`StaffShell`, in `StaffLayout`):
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

## 5. Services and endpoints

With Interactive Server rendering, components call `HideawayService` (in `HealingHideaway.Core`) directly; there is no public JSON API. The operations below match the routes a JSON API would have, so one can be added later (for example, if the kiosk ever calls the website instead of the database). Times are `DateTimeOffset` in UTC, shown in America/Chicago; money is integer cents. Rule failures throw or return a result with a code: `slot_taken`, `service_not_offered`, `invalid`, `not_found`.

### Public operations

| Operation | Returns / does |
|---|---|
| `GetServices(int? minutes)` | Services with options `{Minutes, PriceCents}`. With `minutes`, only services offered at that length (for step 3) |
| `NextOpen(int count = 3)` | Next open slots (for Home), using the shortest length |
| `MonthAvailability(year, month, minutes)` | Per day: `Past \| Closed \| Open \| Limited \| Full` |
| `DayAvailability(date, minutes)` | Slots `{Start, Label, Status: Open \| Unavailable}`. **No names, no reasons** |
| `CreateBooking(minutes, date, start, serviceId, client {Name, Phone?, Email?})` | Validates (`service_not_offered` if the treatment isn't offered at that length), re-checks the slot atomically, creates the booking, returns `{Token, summary}`. `slot_taken` if taken |
| `GetAppointment(token)` | Treatment, length, start/end, address, price, status. **No client name or contact**. `null` for unknown or expired tokens |

Public results use their own record types (`PublicSlot`, `PublicAppointment`, …) that have no name, contact or reason fields, so leaking them can't happen by accident.

### HTTP endpoints (minimal APIs)

| Method | Path | Does |
|---|---|---|
| GET | `/appointments/{token}.ics` | `text/calendar; charset=utf-8`, `Cache-Control: no-store`. UID stable per booking; 2-hour reminder; CRLF line endings; escape `, ; \` and newlines |
| GET | `/appointments/{token}/google` | 302 to the Google Calendar template URL (`action=TEMPLATE&text&dates=START/END&details&location`, UTC `YYYYMMDDTHHMMSSZ`) |
| POST | `/staff/sign-in` | Form post from the static sign-in page (antiforgery token required). Sets the session cookie. Cookies can't be set from an interactive circuit, so sign-in must be a real form post |
| POST | `/staff/sign-out` | Form post (antiforgery token required). Deletes the server-side session and the cookie |

Unknown or expired tokens → 404 with no detail.

### Staff operations (signed-in staff only; `[Authorize]` on every staff page)

| Operation | Returns / does |
|---|---|
| `StaffDay(date)` | Appointments (with client name, service, price, payment) + blocks + hours for that day |
| `StaffMonth(year, month)` | Per day: booking count, unpaid count, closed, partial/full block |
| `ListClients(query)` | Client list rows |
| `GetClient(id)` | Client, bookings, notes |
| `AddNote(clientId, text)` / `EditNote(id, text)` / `DeleteNote(id)` | Notes |
| `RecordPayment(bookingId, paidCents, tipCents)` | `invalid` if paid ≤ 0 or tip < 0. Records who/when; keeps previous values in history |
| `ToRecord()` | Past and today's bookings with no payment |
| `Blocks(from, to)` | Blocks in range |
| `AddBlock(date, allDay, start?, end?, reason)` | Returns the block plus any overlapping bookings (for the warning) |
| `RemoveBlock(id)` | Remove block |
| `GetSchedule()` | Weekly hours, lunch, rules, time off (read-only in POC) |

Every staff operation checks the signed-in user in the service layer too, not only in the page.

---

## 6. `HealingHideaway.Core` and the database

Port the rules from the kiosk's `kiosk-core`; don't redesign them. Keep the project free of UI, HTTP, EF Core and the system clock (inject `TimeProvider`).

1. **Rules:** schedule and weekly hours, lunch, 30-minute start times, 24 hours' notice, 15 minutes between clients, closed days, blocks, month day states. Match `kiosk-core` exactly. `HTML/assets/js/data.js` has a working JavaScript version to compare against.
2. **Shared rule cases:** put the rule checks in a data file (`tests/rule-cases.json`: inputs → expected open slots and day states) and run it from the C# tests. Offer the same file to the kiosk repo so `kiosk-core` runs it too. That's how the two stay in step while both write to the same database.
3. **Store:** `IHideawayStore` (async). `MemoryStore` holds seed data and locks around writes. `SqlStore` uses EF Core.
4. **Payments on bookings:** `PaidCents` (`int?`), `TipCents` (`int`), `PaidAt`, `PaidBy`, plus a `PaymentEdits` table for history. A booking is "to record" when it has started and `PaidCents` is null. Totals are derived.
5. **Blocks with reasons:** `Block { Id, Date, AllDay, Start, End, Reason, CreatedAt }`. All-day blocks close the whole day, and the public month view shows such a day as `Full` (never "Blocked").
6. **Appointment tokens:** random 128-bit from `RandomNumberGenerator`, base64url, stored with a unique index, valid until the appointment ends. Never derived from the booking ID.
7. **Validation:** name required; phone (7+ digits) or email required; same rules as the kiosk.

**Database (SQL Server, EF Core migrations in `HealingHideaway.Data`):** tables `Services`, `ServiceOptions` (service, minutes, price), `Clients`, `Bookings`, `PaymentEdits`, `Blocks`, `Notes`, `WeeklyHours`, `BookingRules`. Times in `datetime2` UTC; money in `int` cents. The kiosk will share this database later, so keep names plain and documented, and don't put rules in stored procedures or triggers.

**No double booking:** `CreateBooking` and `AddBlock` run in a transaction that takes an application lock per business day (`sp_getapplock`, resource `day:{yyyy-MM-dd}`), re-reads that day, then inserts. A unique index can't express "no overlap", so don't rely on one.

Add unit tests for: the shared rule cases; payment validation and history; to-record selection; block overlap detection; all-day block making a day unavailable; token expiry; `.ics` escaping and CRLF. Add one `SqlStore` test that books the same slot from two tasks at once and expects one `slot_taken` (Testcontainers for SQL Server, skipped when Docker isn't there).

---

## 7. Security and privacy

> **These are requirements, not suggestions.**
> - **Public endpoints never return another client's name, contact or the reason a time is unavailable.** Test this.
> - **Staff auth:** one staff user from config: `HH:StaffEmail`, `HH:StaffPasswordHash` (from `PasswordHasher<T>`). Keep real values in user secrets or environment variables (`HH__StaffEmail`, `HH__StaffPasswordHash`), never in `appsettings*.json` or the repo; add a dummy `appsettings.Development.example.json`. Connection strings follow the same rule.
> - **Sessions:** cookie authentication with `HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/`; the ticket is kept server-side through `ITicketStore`, so the cookie only holds a random key. Idle timeout **30 minutes** (sliding). Sign-out removes the server-side ticket. Interactive circuits must notice the timeout too: use a revalidating `AuthenticationStateProvider` that checks the session every minute and sends the user to sign-in once it's gone.
> - **CSRF:** every form post and minimal-API mutation requires the ASP.NET Core antiforgery token (`app.UseAntiforgery()`, `<AntiforgeryToken />`), plus SameSite=Strict. Interactive staff actions run over the signed-in circuit and also check the user in `HideawayService`.
> - **Rate limits:** sign-in 5 failures per 15 minutes per IP + email, then "Too many attempts. Try again in a few minutes." (and 429 on the endpoint). Booking creation about 10 per hour per IP: since booking runs inside a circuit, capture the IP when the circuit starts and check it in the booking path. Use `Microsoft.AspNetCore.RateLimiting` for the endpoints.
> - **Tokens:** unguessable, expiring, single-booking; 404 for anything invalid.
> - **Headers:** `Content-Security-Policy` (`default-src 'self'`; no inline scripts; Blazor's `blazor.web.js` and its WebSocket are same-origin), `X-Content-Type-Options: nosniff`, `Referrer-Policy: same-origin`, HSTS (`app.UseHsts()`) when served over HTTPS.
> - **No card data** fields anywhere. No logging of client contact details beyond what's needed (log booking IDs, not names).
> - Private notes are staff-only in every operation and never in a public record type.

---

## 8. Payments

Payment processing is **out of scope** for this POC; card payments will later go through a third-party processor (Square or Stripe, undecided). For now:
- Booking takes no payment.
- Staff record payments manually with **Record payment** (amount + tip).
- Design the payment record so a later processor integration can fill it: add an optional `ProcessorRef` and `Method: Manual | Card` now, always `Manual` in the POC.

---

## 9. Content placeholders

Use exactly these until real content arrives: `[PRICE]` (all prices; seed data may use 0 internally but display `[PRICE]`), `[ADDRESS]`, `[PHONE]`, `[EMAIL]`, `[PHOTO]`, `[BIO]`. Hours are the placeholders from the kiosk's `Schedule::healing_hideaway_default` (also in `HTML/assets/js/data.js`), labeled "Placeholder hours until the business details are filled in." Sample clients: Avery Example, Jordan Sample, Riley Test (the repo's seed data).

Email/SMS: write an `INotifier` interface with a `LogNotifier` that writes through `ILogger`: "Would email {masked address}: Booking confirmed …".

---

## 10. Build order

1. **Read** `HTML/`, the kiosk repo's `kiosk-core` and the progress notes; run the kiosk's tests to see the rules pass.
2. **Solution:** `HealingHideaway.slnx` with the projects in section 2; `dotnet build` and `dotnet test` run clean.
3. **`HealingHideaway.Core`:** rules port, shared rule cases, payments, blocks with reasons, tokens, staff queries, `HideawayService`, tests.
4. **`HealingHideaway.Data`:** `MemoryStore` + seed first; then `HideawayDbContext`, the first migration, `SqlStore`, and the double-booking test.
5. **Web foundation:** `app.css` tokens and fonts, layouts, base components, breakpoints, security headers.
6. **Public pages:** Home → Book → Booked → Your appointment, then the `.ics` and Google endpoints. Desktop then phone.
6a. **Kiosk booking order:** in the kiosk repo, reorder the flow to Length → Time → Treatment → Details (see "Kiosk: same booking order"); keep its tests passing.
7. **Staff shell:** sign-in and sign-out endpoints, sidebar ↔ tab bar, session expiry (including in the circuit).
8. **Staff pages:** Today → Calendar + Block time → Clients + Client + notes → To record + Record payment → Schedule.
9. **Polish:** accessibility pass, empty and error states, rate limits.
10. **README:** how to run (`dotnet run --project src/HealingHideaway.Web`; SQL Server container and `dotnet ef database update` for the SQL store), config keys and secrets, seed data, and known gaps.

---

## 11. Acceptance checklist

| # | Check |
|---|---|
| 1 | Home, Book, Booked and Your appointment match their canvas artboards at 1440px and 390px |
| 2 | No horizontal scrolling at any width from 320px to 1920px |
| 3 | A full booking works on desktop and phone with keyboard only and with touch |
| 4 | Closed days, past days, Few left, Full and Unavailable slots show as designed; times respect 24 hours' notice |
| 5 | Booking the same slot twice: the second request gets "That time was just taken…" |
| 6 | Public pages and public operation results contain no client names, contact details or block reasons (automated test) |
| 7 | `/appointment/{token}` shows no client name; the `.ics` imports into Apple Calendar and Google Calendar at the right local time with a 2-hour reminder |
| 8 | Expired/unknown token shows the expired page; the `.ics` and Google endpoints return 404 |
| 9 | Staff pages redirect to sign-in without a session; 5 bad passwords trigger the rate limit |
| 10 | Staff sidebar on desktop and tab bar on phone, on every staff page, with the current item marked |
| 11 | Calendar: tapping a day shows its appointments and blocks; blocks appear/disappear immediately and make public slots Unavailable |
| 12 | Block time warns about overlapping bookings and still saves |
| 13 | Record payment: amount and tip separate, quick tips correct, total correct, save disabled at $0, edit keeps history; booking shows Paid with the breakdown and leaves To record |
| 14 | Notes: add, edit, delete; never visible outside staff routes |
| 15 | Staff form posts and endpoints fail without a valid antiforgery token; staff operations fail without a signed-in user; an idle circuit is sent to sign-in after 30 minutes |
| 16 | `dotnet test` passes, including the shared rule cases and (with Docker) the SQL Server double-booking test |
| 17 | Booking order on web (desktop and phone) and kiosk is length → time → treatment → details; times reflect the chosen length; the treatment step only offers treatments available at that length |

---

## 12. Open questions (don't block the POC; note assumptions in the README)

- When clients pay (at booking or at the appointment) and how card tips are taken.
- Change/cancel online, and the cancellation policy.
- Real hours, prices, address and bio.
- Hosting (homelab or cloud) and where the shared SQL Server runs; the POC runs locally.
- How the kiosk moves from its own store to the shared SQL Server (a SQL store behind its store trait), and which side runs migrations (this spec assumes the website does).
- Gift cards and client accounts.
