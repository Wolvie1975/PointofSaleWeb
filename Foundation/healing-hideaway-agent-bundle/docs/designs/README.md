# Designs

Every screen from the Healing Hideaway design canvas, exported Dec 2, 2026. **These are the source of truth for layout and copy.** Match them; don't redesign.

> [!NOTE]
> These are design files, not production code. Rebuild each screen in the app's own stack (Razor components for the website, Svelte for the kiosk) using the design tokens in `website-poc-spec.md` section 3 and `tokens.json`.

## How to read a `.dc.html` file

Each file is one screen as HTML:

- The markup inside `<x-dc> … </x-dc>` is the screen. Read the structure, the text, and the inline `style="…"` values (colors, sizes, spacing, radii).
- `<helmet><style>` holds shared classes for that screen (buttons, cards, badges).
- `{{name}}` is a template placeholder filled by the small `<script type="text/x-dc">` block at the bottom, which also shows any interactive behavior (selected states, toggles). Use it to understand behavior; don't copy it.
- `<a href="Other.dc.html">` links show where a button goes in the flow.
- `[PRICE]`, `[ADDRESS]`, `[PHONE]`, `[EMAIL]`, `[PHOTO]`, `[BIO]` are placeholders for real content (website POC spec, section 9).
- Kiosk screens are drawn at **1422×800** and scaled to the 1920×1080 office screen (18px root). Website screens are fluid: desktop at **1440** wide, phone at **390** wide (16px root).
- `tokens.json` is the design system (Evening Retreat): colors, type, spacing, radii.

The files load `./support.js` and fonts from Google Fonts; that's only for the design tool. The apps self-host the fonts.

## Website (.NET 10 Blazor): public pages

| Route | Desktop | Phone |
|---|---|---|
| `/` | `Web-Home.dc.html` | `Web-M-Home.dc.html` |
| `/book` | `Web-Book.dc.html` | `Web-M-Book.dc.html` |
| `/booked/{token}` | `Web-Booked.dc.html` | `Web-M-Booked.dc.html` |
| `/appointment/{token}` | `Web-Appointment.dc.html` (same design at all widths) | `Web-Appointment.dc.html` |
| `/staff/sign-in` | `Web-StaffSignIn.dc.html` | `Web-M-StaffSignIn.dc.html` |

## Website: staff area

On the web, staff screens use the same designs as the kiosk's staff screens (desktop, sidebar) and the phone designs below (bottom tab bar).

| Route | Desktop (sidebar) | Phone (tab bar) |
|---|---|---|
| `/staff` (Today) | `Staff-A1-Today.dc.html` | `Web-M-Staff-Today.dc.html` |
| `/staff/calendar` (with Block time) | `Staff-A3-Calendar.dc.html` | `Web-M-Staff-Calendar.dc.html` |
| `/staff/clients` | `Staff-B1-Clients.dc.html` (list part) | `Web-M-Staff-Clients.dc.html` |
| `/staff/clients/{id}` | `Staff-B1-Clients.dc.html` (detail part) | `Web-M-Staff-Client.dc.html` |
| `/staff/to-record` | `Staff-B2-Unpaid.dc.html` | `Web-M-Staff-ToPay.dc.html` |
| Record payment dialog / sheet | `Staff-Payment-Record.dc.html` | `Web-M-Staff-RecordPayment.dc.html` |
| `/staff/schedule` | `Staff-A2-Schedule.dc.html` | `Web-M-Staff-Schedule.dc.html` |

The desktop staff designs were drawn at kiosk size (1422×800, with a "Close app" button). On the web, make them fluid and leave out "Close app".

## Website: Website admin (site admin spec)

| Route | Desktop | Phone |
|---|---|---|
| `/staff/site` (Overview) | `Admin-A1-Overview.dc.html` | stack to one column |
| `/staff/site/services` | `Admin-A2-Services.dc.html` | `Admin-M1-Services.dc.html` |
| `/staff/site/business` | `Admin-A3-Business.dc.html` | stack to one column |
| `/staff/site/about` | `Admin-A4-About.dc.html` | stack to one column |
| `/staff/site/search` | `Admin-A5-Search.dc.html` | stack to one column |

(Concept B, "edit on the page", was not chosen and isn't included.)

## Kiosk (Rust / Tauri + Svelte)

Booking order is **length → time → treatment → details**.

| Screen | File |
|---|---|
| Home (Book a massage, Check out) | `Main.dc.html` |
| 1 · Length | `Service.dc.html` |
| 2 · Time (full month calendar) | `Calendar.dc.html` |
| 2 · Time, alternate (next 7 days) | `Time.dc.html` |
| 3 · Treatment | `Treatment.dc.html` |
| 4 · Your details | `Details.dc.html` (its title still says "Step 3"; it's step 4) |
| Done (with QR code) | `Done.dc.html` |
| Check out 1 · Find your visit | `CO1-Find.dc.html` |
| Check out 2 · Your visit | `CO2-Visit.dc.html` |
| Staff: Today, Schedule, Calendar, Clients, To mark paid, Record payment | `Staff-A1-Today`, `Staff-A2-Schedule`, `Staff-A3-Calendar`, `Staff-B1-Clients`, `Staff-B2-Unpaid`, `Staff-Payment-Record` (`.dc.html`) |
| Staff home (tiles), Finish a visit | `Staff-C1-Home.dc.html`, `Staff-C2-FinishVisit.dc.html`. **Open question:** keep Staff home or land on Today; Finish a visit overlaps Record payment. Ask before building these two |
