# Healing Hideaway website: HTML proof of concept

A clickable, static version of the website, built from the canvas designs (Website, Mobile web and Staff pages) before the real .NET + SQL Server site. It has no server or build step: plain HTML, CSS and JavaScript.

## Run it

Serve the folder with any static server, then open http://localhost:8000:

```bash
cd HTML
python3 -m http.server 8000
```

Opening the files directly (`file://`) mostly works, but some browsers keep `localStorage` separate per file, so use a server.

**Staff sign-in:** `lindsey@example.com` / `hideaway` (POC only).

## Pages

| Page | File |
|---|---|
| Home | `index.html` |
| Book (length → calendar + times → treatment → details, with summary) | `book.html` |
| Booked | `booked.html?t=<token>` |
| Your appointment (kiosk QR target; never shows the client's name) | `appointment.html?t=<token>` |
| Staff sign-in | `staff-sign-in.html` |
| Staff · Today | `staff.html` |
| Staff · Calendar + Block time | `staff-calendar.html` |
| Staff · Clients + client (private notes, bookings) | `staff-clients.html[?id=]` |
| Staff · To mark paid | `staff-to-mark-paid.html` |
| Staff · Schedule (read-only) | `staff-schedule.html` |

Each page has one layout that adapts to the screen width. Phone layout starts below 700px: the staff sidebar becomes a bottom tab bar and dialogs become bottom sheets.

## How it works

- `assets/js/data.js` is the stand-in for the future API and database. It keeps everything in the browser's `localStorage` and follows the kiosk's booking rules: lengths of 30, 60 or 90 min, start times every 30 min, 24 hours' notice, 15 min between clients, a lunch break, closed Tue/Thu/Fri, and blocks. Its public functions map roughly to the endpoints the .NET site will need.
- All times are in business time, **America/Chicago**.
- Sample data (Avery Example, Jordan Sample, Riley Test) is created around today's date on first load. Reset it from **Staff › Schedule › Reset sample data**.
- **Payment is a toggle**: **Mark paid** / **Mark unpaid**. Payment itself happens in the third-party mobile app.
- Add to calendar: `.ics` download (with a 2-hour reminder) and a Google Calendar link.
- Confirmation emails are logged to the browser console, not sent.
- To test at a fixed time, add `?now=2026-11-21T09:30` to any URL. It lasts for the browser tab.

## Not real (on purpose)

- No security. The sign-in, session timeout (30 min) and lock-out after 5 failed tries are imitations in the browser. The .NET site has to do all of this on the server.
- Data is per browser. Two browsers don't see each other's bookings.
- Placeholders stay as they are until the business details arrive: `[PRICE]`, `[ADDRESS]`, `[PHONE]`, `[EMAIL]`, `[PHOTO]`, `[BIO]`, and the hours.
- Not built yet: passkeys and authenticator codes, editing hours and rules, adding time off, online change/cancel, gift cards.
