/*
  Healing Hideaway: seed data (V3)
  PLACEHOLDERS until Lindsey's business details are in. Same values as kiosk-core's
  Store::seed() and Schedule::healing_hideaway_default(). Prices are NULL ([PRICE]),
  so nothing invented can be charged. Staff replace all of this in the Website section
  and Schedule; this script only runs once, on an empty database.
*/

SET XACT_ABORT ON;
BEGIN TRANSACTION;

-- Booking rules: 15 min between clients, starts every 30 min, 24 hours' notice, no limit ahead.
INSERT INTO hh.booking_rules (rules_id, buffer_minutes, step_minutes, min_notice_minutes, max_advance_days)
VALUES (1, 15, 30, 1440, NULL);

-- Open Mon, Wed, Sat, Sun (ISO 1, 3, 6, 7). Closed Tue, Thu, Fri (no row).
INSERT INTO hh.weekly_hours (iso_weekday, opens_at, closes_at, lunch_start, lunch_end)
VALUES (1, '09:00', '19:00', '12:00', '12:30'),
       (3, '09:00', '19:00', '12:00', '12:30'),
       (6, '09:00', '17:00', '12:00', '12:30'),
       (7, '11:00', '17:00', NULL, NULL);

-- Treatments, same IDs as kiosk-core. Order matches the home page.
SET IDENTITY_INSERT hh.service ON;
INSERT INTO hh.service (service_id, name, description, is_visible, sort_order)
VALUES (1, N'Swedish',     N'Long, flowing strokes to relax the whole body.', 1, 1),
       (2, N'Deep tissue', N'Firm, focused pressure for tension and knots.',  1, 2),
       (3, N'Hot stone',   N'Heated stones to warm and loosen muscles.',      1, 3),
       (4, N'Prenatal',    N'Side-lying and supported for comfort.',          1, 4);
SET IDENTITY_INSERT hh.service OFF;

-- Lengths offered (placeholder menu). price_cents NULL = [PRICE].
INSERT INTO hh.service_option (service_id, minutes, price_cents)
VALUES (1, 30, NULL), (1, 60, NULL), (1, 90, NULL),
       (2, 60, NULL), (2, 90, NULL),
       (3, 90, NULL),
       (4, 60, NULL);

-- Business details: name and therapist only; the rest shows placeholders.
INSERT INTO hh.business_info (info_id, business_name, therapist_name, can_text)
VALUES (1, N'Healing Hideaway', N'Lindsey', 1);

-- Home page text (current design copy). Bio and photo empty ([BIO], [PHOTO]).
INSERT INTO hh.home_content (content_id, eyebrow, heading, intro)
VALUES (1,
        N'Massage therapy with Lindsey',
        N'Take a breath.' + NCHAR(10) + N'We’ll take it from here.',
        N'A quiet room, one therapist, and a massage shaped around you. Book online in about a minute.');

-- Search listing (website POC spec, section 13.1).
INSERT INTO hh.seo_page (page, title, description)
VALUES ('Home', N'Healing Hideaway · Massage therapy with Lindsey',
                N'Book Swedish, deep tissue, prenatal and hot stone massage with Lindsey at Healing Hideaway. See open times and book online.'),
       ('Book', N'Book a massage · Healing Hideaway',
                N'Choose 30, 60 or 90 minutes, pick an open time and book your massage online.');

-- Site settings: no Google IDs, ask before measuring.
INSERT INTO hh.site_settings (settings_id, ask_consent) VALUES (1, 1);

COMMIT TRANSACTION;
GO
