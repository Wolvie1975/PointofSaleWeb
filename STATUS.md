# Healing Hideaway website: status

_Last updated Thu Nov 26, 2026. Branch: `poc-html`._

## Where we are

**Phase 1, clickable HTML POC: done.** A static version of the whole site is in [`HTML/`](HTML/README.md). It's plain HTML, CSS and JavaScript with no build step, and it stores its data in the browser. To run it:

```bash
cd HTML && python3 -m http.server 8090
```

Then open http://localhost:8090. Staff sign-in: `lindsey@example.com` / `hideaway` (POC only).

What it covers:
- **Public pages:** Home, Book, Booked, Your appointment (the kiosk QR target), and the expired-link page.
- **Book** uses the order decided Nov 26: **length → time → treatment → details**. Times are shown for the chosen length, and the treatment step offers only what's available at that length.
- **Staff area:** sign-in, Today, Calendar with Block time, Clients with private notes, To mark paid, and a read-only Schedule. There's a sidebar on desktop and a bottom tab bar on phone.
- **Booking rules** are ported from the kiosk's `kiosk-core`:
  - 30, 60 or 90 min; start times every 30 min
  - 24 hours' notice; 15 min between clients
  - lunch breaks; closed Tue, Thu and Fri
  - blocked time, with all-day blocks closing the whole day
- **Payment is a "Mark paid" toggle.** Payment itself is taken in the third-party mobile app.
- **Add to calendar:** an `.ics` file with a 2-hour reminder, and a Google Calendar link.
- **Responsive:** phone layout below 700px, with no sideways scrolling from 320px to 1440px.
- **Smoke tests pass:**
  - the booking flow and booking order
  - double-booking rejection
  - privacy: no client names or block reasons on public pages
  - `.ics` format
  - expired links
  - sign-in redirect and lock-out
  - mark paid
  - blocks closing public times
  - notes

The test script isn't in the repo yet; see "What's next".

**Spec for the real site: updated.** [healing-hideaway-website-poc-spec_v2.md](healing-hideaway-website-poc-spec_v2.md) now has the new booking order and the .NET stack.

## Decisions so far

| Decision | Choice |
|---|---|
| Repo and branching | This repo (`PointofSaleWeb`); branch off `development` |
| Stack | .NET 10, Blazor Web App (Interactive Server), EF Core 10, SQL Server |
| Database | One SQL Server shared with the kiosk. The website owns the schema through EF Core migrations. Until the SQL Server exists, the site runs on an in-memory store |
| Booking rules | Ported from the kiosk's `kiosk-core` to C#, kept in step with shared test cases (`rule-cases.json`) |
| Booking order | Length → time → treatment → details, on the web and the kiosk |
| Payments | Taken in a third-party mobile app. The site only marks a visit paid or unpaid |
| Time zone | America/Chicago |

## What's next

### Before building the .NET site
- [ ] **Fix the payments part of the spec.** The v2 spec still describes "Record payment" with an amount and a tip (Today, Clients, To record, the Payments section and the acceptance checklist). Change it to the mark-paid toggle the POC uses, or decide to keep amounts and tips.
- [ ] Walk through the HTML POC on desktop and phone and note any changes to layout or copy.
- [ ] Merge `poc-html` into `development`.
- [ ] Optionally, add the smoke-test script to the repo (Puppeteer today; it would become Playwright for .NET with the real site).

### Building the .NET site (spec section 10)
- [ ] Create the solution: `HealingHideaway.Core`, `.Data`, `.Web` and the test projects.
- [ ] Port the booking rules to `HealingHideaway.Core`, with the shared rule cases.
- [ ] Add the in-memory store with seed data, then the EF Core schema, the first migration and the SQL store.
- [ ] Web foundation: styles from `HTML/assets/css/site.css`, fonts, layouts and base components.
- [ ] Public pages, plus the `.ics` and Google Calendar endpoints.
- [ ] Staff sign-in and sessions, the staff shell, then the staff pages.
- [ ] Polish: accessibility, empty and error states, rate limits, security headers.

### Infrastructure
- [ ] Set up SQL Server (it isn't in the infrastructure yet).
- [ ] Decide on hosting: homelab or cloud.

### Kiosk (separate repo)
- [ ] Reorder the kiosk booking flow to length → time → treatment → details.
- [ ] Move the kiosk onto the shared SQL Server, and run the shared rule cases in `kiosk-core`.

### Business details still needed
Real prices, address, phone, email, photo, bio and hours. Every page uses placeholders until these arrive.

### Later
Passkeys and authenticator codes, editing hours and rules in the app, adding time off, online change and cancel (and the cancellation policy), gift cards, client accounts.
