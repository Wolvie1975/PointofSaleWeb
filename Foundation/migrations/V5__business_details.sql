/*
  Healing Hideaway: real treatments, prices, hours, booking rules, and policies (V5)
  Applies Lindsey's filled-in business details across dev, test, and production.
*/

SET XACT_ABORT ON;
BEGIN TRANSACTION;

-- 1. Hide the 4 placeholder treatments (never delete; keep historical references intact).
UPDATE hh.service
SET is_visible = 0,
    updated_at = SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'
WHERE service_id IN (1, 2, 3, 4);

-- 2. Add Lindsey's actual treatments and prices (cents).
IF NOT EXISTS (SELECT 1 FROM hh.service WHERE name = N'Massage')
BEGIN
    INSERT INTO hh.service (name, description, is_visible, sort_order)
    VALUES (N'Massage', N'Tailored therapeutic massage, from spot-specific work to full-body relaxation.', 1, 1);
END;

DECLARE @massage_id INT = (SELECT service_id FROM hh.service WHERE name = N'Massage');

MERGE hh.service_option AS target
USING (VALUES (@massage_id, CAST(30 AS SMALLINT), CAST(4500 AS BIGINT)),
              (@massage_id, CAST(60 AS SMALLINT), CAST(7500 AS BIGINT)),
              (@massage_id, CAST(90 AS SMALLINT), CAST(10000 AS BIGINT))) AS src (service_id, minutes, price_cents)
ON target.service_id = src.service_id AND target.minutes = src.minutes
WHEN MATCHED THEN UPDATE SET price_cents = src.price_cents
WHEN NOT MATCHED THEN INSERT (service_id, minutes, price_cents) VALUES (src.service_id, src.minutes, src.price_cents);

IF NOT EXISTS (SELECT 1 FROM hh.service WHERE name = N'Lymphatic Drainage')
BEGIN
    INSERT INTO hh.service (name, description, is_visible, sort_order)
    VALUES (N'Lymphatic Drainage', N'Ideal for people who have swelling systemically, or on a specific area of the body due to surgery or illness.', 1, 2);
END;

DECLARE @lymph_id INT = (SELECT service_id FROM hh.service WHERE name = N'Lymphatic Drainage');

MERGE hh.service_option AS target
USING (VALUES (@lymph_id, CAST(60 AS SMALLINT), CAST(10000 AS BIGINT)),
              (@lymph_id, CAST(90 AS SMALLINT), CAST(12000 AS BIGINT))) AS src (service_id, minutes, price_cents)
ON target.service_id = src.service_id AND target.minutes = src.minutes
WHEN MATCHED THEN UPDATE SET price_cents = src.price_cents
WHEN NOT MATCHED THEN INSERT (service_id, minutes, price_cents) VALUES (src.service_id, src.minutes, src.price_cents);

-- 3. Weekly hours: Mon, Wed, Sat, Sun 9:00 AM - 5:00 PM, no lunch break; Tue, Thu, Fri closed.
UPDATE hh.weekly_hours
SET opens_at = '09:00',
    closes_at = '17:00',
    lunch_start = NULL,
    lunch_end = NULL,
    updated_at = SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'
WHERE iso_weekday IN (1, 3, 6, 7);

-- 4. Booking rules: 15-min buffer, 15-min grid, 6-hour (360 min) notice, 1-year (365 days) advance.
UPDATE hh.booking_rules
SET buffer_minutes = 15,
    step_minutes = 15,
    min_notice_minutes = 360,
    max_advance_days = 365,
    updated_at = SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'
WHERE rules_id = 1;

-- 5. Policies and intake note.
UPDATE hh.business_info
SET cancellation_policy = N'Call at least 2 hours before appointment. 3 no call no shows will not be seen.',
    before_visit = N'Must fill out an Intake form.',
    updated_at = SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'
WHERE info_id = 1;

-- 6. Update Home SEO description to match real treatments.
UPDATE hh.seo_page
SET description = N'Book therapeutic massage and lymphatic drainage with Lindsey at Healing Hideaway. See open times and book online.',
    updated_at = SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'
WHERE page = 'Home';

COMMIT TRANSACTION;
GO
