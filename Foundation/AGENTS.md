# AGENTS.md — Healing Hideaway POS

Instructions for coding agents working in this repo (Copilot, Claude, Codex, or any agent that reads `AGENTS.md`).

## What this is

A booking and point-of-sale system for **Healing Hideaway**, a one-therapist massage practice (therapist: Lindsey). It's replacing MassageBook. Three parts share one database:

| Part | Stack | Where |
|---|---|---|
| **Kiosk**: touch screen in the office (book, check out, staff area behind a PIN) | Rust: Tauri 2 + SvelteKit (Svelte 5), `kiosk-core` crate | `kiosk/`, `kiosk-core/` |
| **Website**: public booking, staff area, Website admin | **.NET 10 Blazor Web App** | `web/` (not built yet) |
| **Database**: shared by both apps, no API in between | **SQL Server 2025** on the business network | schema in `migrations/` |

## Start here

1. **`docs/BUILD-PLAN.md`**: the order of work. Find the first phase that isn't done and work only on that phase.
2. The documents that phase lists under **Read first**.

| Document | What it is |
|---|---|
| `docs/BUILD-PLAN.md` | Phases, tasks, "done when" checks, progress log |
| `docs/project-notes.md` | Every decision so far and the reasoning (read the Decisions table) |
| `docs/database.md` | Database design: tables, functions, procedures, which app uses what |
| `docs/specs/website-poc-spec.md` | Website build spec (.NET 10 Blazor) |
| `docs/specs/site-admin-spec.md` | Website admin section spec |
| `docs/designs/` | Every screen design, with `README.md` mapping screens to routes |
| `migrations/README.md` | Databases, logins, how to run the scripts |
| `healing-hideaway-kiosk-poc-guide.md` | Original kiosk build guide (historical; phases 1–7 are done) |

If documents disagree: the decisions in `docs/project-notes.md` (latest date wins) override the specs; the site admin spec overrides the website spec on site content.

## Rules that always apply

**Database**
- The schema is defined **only** by the SQL scripts in `migrations/` (database-first). Never use EF Core migrations, `EnsureCreated()` or code-first models to create or change tables.
- A schema change is a **new numbered script** (`V5__short_name.sql`). Never edit a script that has run on `healing_hideaway`. (V1–V4 haven't run anywhere real yet; fixing them during Phase 1 is expected.)
- Booking rules live in SQL and are shared by both apps: get open times from `hh.fn_month_days` / `hh.fn_day_slots`, create bookings with `hh.usp_create_booking`, record payments with `hh.usp_record_payment`. Don't reimplement availability in C# or Rust.
- Databases: **`healing_hideaway_dev`** for development, **`healing_hideaway_test`** for automated tests (rebuilt by the test fixture). **Never connect to `healing_hideaway`** (production) unless the owner explicitly asks in this session.
- Times are **Central time** stored as `DATETIMEOFFSET` (`-06:00` / `-05:00`). Use `America/Chicago`. No UTC storage, no `DateTime.Now`.
- Money is integer **cents** (`BIGINT` / `long` / `i64`). No floats, no `decimal` for stored money.

**Privacy and security**
- Public pages and public code paths never expose another client's name, contact details, notes, or why a time is unavailable. Clients only ever see "Unavailable".
- No card data anywhere. Payment processing isn't built yet.
- No secrets in the repo: connection strings, passwords, PINs. Use .NET user secrets / environment variables, and root-only files on the kiosk.
- Don't log client names or contact details; log IDs.
- Content from staff is plain text; always encode on output.

**Design**
- Match `docs/designs/` for layout and copy. Use the design tokens in `docs/specs/website-poc-spec.md` section 3. One dark theme; selected options get the accent fill and a ✓; badges always carry a word, not just a color; touch targets ≥ 44px; vertical scrolling only.
- Don't invent business facts (prices, hours, address, bio). Use the placeholders: `[PRICE]`, `[ADDRESS]`, `[PHONE]`, `[EMAIL]`, `[PHOTO]`, `[BIO]`.

**Working**
- Work on a branch per phase (`phase-1-database`, `phase-2-public-booking`, …). Small commits with clear messages.
- Before finishing any task, run what applies and make sure it passes:
  ```bash
  cargo test                                   # Rust workspace (always keep green)
  dotnet test web/HealingHideaway.sln          # once web/ exists
  (cd kiosk && npm run check)                  # if kiosk/ changed
  ```
- When you finish a task: tick its box in `docs/BUILD-PLAN.md` and add one line to the **Progress log** at the bottom (date, phase.task, what changed, anything left open).
- **Stop and ask the owner** instead of guessing when: a step needs a password, a server change or production; a spec is ambiguous or contradicts a decision; or a task marked 👤 (owner) isn't done.

## Commands

```bash
# Rust
cargo test
cargo run                                      # pos demo
cd kiosk && npm install && npm run tauri dev   # kiosk app (development)

# Website (after Phase 1 creates web/)
dotnet run --project web/src/HealingHideaway.Migrations -- --connection "$HH_DEPLOY_CONNECTION" --dev-sample-data
dotnet run --project web/src/HealingHideaway.Web
dotnet test web/HealingHideaway.sln
```
