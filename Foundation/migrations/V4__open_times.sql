/*
  Healing Hideaway: open times in the database (V4)
  Decided Dec 2: the Rust kiosk and the .NET 10 Blazor website both connect to this
  database, so the booking rules live here once instead of in two codebases.

  - hh.fn_day_slots   : a day's start times for a length, each open or unavailable
  - hh.fn_month_days  : a month's day states (Past, Closed, Open, Limited, Full)
  - hh.usp_create_booking (replaced): also refuses a start time that isn't an open slot

  Same rules as kiosk-core's slots_for_day / month_availability (Nov 2026):
  starts every step_minutes from opening, the session must end by closing, unavailable
  if it touches lunch, overlaps a booking (counting the time between clients on both
  sides), overlaps blocked time, or starts before now + minimum notice. Also honors
  max_advance_days when set. Times are Central; @now is passed in so tests can fix it.

  Clients only ever see is_open; never who booked or why a time is blocked.
*/

/* ---------------------------------------------------------------------------
   One day's start times. Returns no rows on a closed day.
   ISO weekday is computed from a known Monday (1900-01-01), so it doesn't depend
   on SET DATEFIRST.
--------------------------------------------------------------------------- */
CREATE OR ALTER FUNCTION hh.fn_day_slots
(
    @date    DATE,
    @minutes SMALLINT,
    @now     DATETIMEOFFSET(0)      -- current Central time
)
RETURNS TABLE
AS
RETURN
WITH rules AS (
    SELECT buffer_minutes, step_minutes, min_notice_minutes, max_advance_days
    FROM hh.booking_rules
    WHERE rules_id = 1
),
hours AS (
    SELECT h.opens_at, h.closes_at, h.lunch_start, h.lunch_end
    FROM hh.weekly_hours AS h
    WHERE h.iso_weekday = (DATEDIFF(DAY, '19000101', @date) % 7) + 1
),
tally AS (   -- 0..99: enough for a 15-minute grid across 24 hours
    SELECT a.n * 10 + b.n AS n
    FROM (VALUES (0),(1),(2),(3),(4),(5),(6),(7),(8),(9)) AS a(n)
    CROSS JOIN (VALUES (0),(1),(2),(3),(4),(5),(6),(7),(8),(9)) AS b(n)
),
candidates AS (
    SELECT
        DATEADD(MINUTE, t.n * r.step_minutes,
                DATEADD(SECOND, DATEDIFF(SECOND, CAST('00:00' AS TIME(0)), h.opens_at), CAST(@date AS DATETIME2(0)))) AS local_start,
        DATEADD(SECOND, DATEDIFF(SECOND, CAST('00:00' AS TIME(0)), h.closes_at), CAST(@date AS DATETIME2(0)))      AS local_close,
        CASE WHEN h.lunch_start IS NULL THEN NULL
             ELSE DATEADD(SECOND, DATEDIFF(SECOND, CAST('00:00' AS TIME(0)), h.lunch_start), CAST(@date AS DATETIME2(0))) END AS lunch_from,
        CASE WHEN h.lunch_end IS NULL THEN NULL
             ELSE DATEADD(SECOND, DATEDIFF(SECOND, CAST('00:00' AS TIME(0)), h.lunch_end), CAST(@date AS DATETIME2(0))) END   AS lunch_to,
        r.buffer_minutes, r.min_notice_minutes, r.max_advance_days
    FROM hours AS h
    CROSS JOIN rules AS r
    CROSS JOIN tally AS t
),
slots AS (
    SELECT
        c.local_start,
        DATEADD(MINUTE, @minutes, c.local_start) AS local_end,
        c.local_start AT TIME ZONE 'Central Standard Time' AS starts_at,
        DATEADD(MINUTE, @minutes, c.local_start) AT TIME ZONE 'Central Standard Time' AS ends_at,
        c.lunch_from, c.lunch_to, c.buffer_minutes, c.min_notice_minutes, c.max_advance_days
    FROM candidates AS c
    WHERE DATEADD(MINUTE, @minutes, c.local_start) <= c.local_close
)
SELECT
    CAST(s.local_start AS TIME(0)) AS start_time,     -- e.g. 10:30, sent back when booking
    s.starts_at,
    s.ends_at,
    CAST(CASE
        WHEN s.lunch_from IS NOT NULL AND s.local_start < s.lunch_to AND s.lunch_from < s.local_end THEN 0
        WHEN s.starts_at < DATEADD(MINUTE, s.min_notice_minutes, @now) THEN 0
        WHEN s.max_advance_days IS NOT NULL AND @date > DATEADD(DAY, s.max_advance_days, CAST(@now AS DATE)) THEN 0
        WHEN EXISTS (SELECT 1 FROM hh.booking AS b
                     WHERE b.status = 'Booked'
                       AND s.starts_at < DATEADD(MINUTE, s.buffer_minutes, b.ends_at)
                       AND b.starts_at < DATEADD(MINUTE, s.buffer_minutes, s.ends_at)) THEN 0
        WHEN EXISTS (SELECT 1 FROM hh.time_block AS k
                     WHERE s.starts_at < k.ends_at AND k.starts_at < s.ends_at) THEN 0
        ELSE 1
    END AS BIT) AS is_open
FROM slots AS s;
GO

/* ---------------------------------------------------------------------------
   One month's day states for the booking calendar.
   Limited = 1 or 2 open start times ("Few left"); Full = none (including all-day blocks).
--------------------------------------------------------------------------- */
CREATE OR ALTER FUNCTION hh.fn_month_days
(
    @year    SMALLINT,
    @month   TINYINT,
    @minutes SMALLINT,
    @now     DATETIMEOFFSET(0)
)
RETURNS TABLE
AS
RETURN
WITH days AS (
    SELECT DATEADD(DAY, d.n, DATEFROMPARTS(@year, @month, 1)) AS day_date
    FROM (SELECT TOP (31) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1 AS n
          FROM (VALUES (0),(1),(2),(3),(4),(5),(6),(7)) AS a(x)
          CROSS JOIN (VALUES (0),(1),(2),(3)) AS b(x)) AS d
    WHERE MONTH(DATEADD(DAY, d.n, DATEFROMPARTS(@year, @month, 1))) = @month
)
SELECT
    d.day_date,
    CASE
        WHEN d.day_date < CAST(@now AS DATE) THEN 'Past'
        WHEN NOT EXISTS (SELECT 1 FROM hh.weekly_hours AS h
                         WHERE h.iso_weekday = (DATEDIFF(DAY, '19000101', d.day_date) % 7) + 1) THEN 'Closed'
        WHEN o.open_count = 0 THEN 'Full'
        WHEN o.open_count <= 2 THEN 'Limited'
        ELSE 'Open'
    END AS day_status,
    o.open_count
FROM days AS d
CROSS APPLY (SELECT COUNT(*) AS open_count
             FROM hh.fn_day_slots(d.day_date, @minutes, @now) AS s
             WHERE s.is_open = 1) AS o;
GO

/* ---------------------------------------------------------------------------
   usp_create_booking, now also checking the start time is an open slot
   (grid, hours, lunch, notice, how far ahead). New error: 50007 slot_not_offered.
   Everything else is unchanged from V2.
--------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE hh.usp_create_booking
    @client_name    NVARCHAR(100),
    @phone_digits   VARCHAR(15)      = NULL,
    @email          NVARCHAR(254)    = NULL,
    @service_id     INT,
    @minutes        SMALLINT,
    @starts_at      DATETIMEOFFSET(0),          -- Central time
    @source         VARCHAR(5),                 -- Kiosk | Web | Staff
    @token_hash     BINARY(32),                 -- SHA-256 of the appointment link token
    @allow_unpriced BIT              = 0,       -- development only
    @now            DATETIMEOFFSET(0) = NULL,   -- tests only; NULL = current Central time
    @booking_id     UNIQUEIDENTIFIER OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @ends_at DATETIMEOFFSET(0) = DATEADD(MINUTE, @minutes, @starts_at);
    DECLARE @buffer INT = (SELECT buffer_minutes FROM hh.booking_rules WHERE rules_id = 1);
    DECLARE @service_name NVARCHAR(40), @price BIGINT, @client_id UNIQUEIDENTIFIER;
    DECLARE @ids TABLE (id UNIQUEIDENTIFIER);

    IF @now IS NULL
        SET @now = SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time';

    IF @phone_digits IS NULL AND @email IS NULL
        THROW 50005, 'contact_required', 1;

    IF @buffer IS NULL
        THROW 50006, 'booking_rules_missing', 1;

    BEGIN TRANSACTION;

    -- Treatment offered at this length, and its current price.
    SELECT @service_name = s.name, @price = o.price_cents
    FROM hh.service AS s
    JOIN hh.service_option AS o ON o.service_id = s.service_id
    WHERE s.service_id = @service_id AND o.minutes = @minutes AND s.is_visible = 1;

    IF @service_name IS NULL
        THROW 50002, 'service_not_offered', 1;

    IF @price IS NULL
    BEGIN
        IF @allow_unpriced = 1
            SET @price = 0;
        ELSE
            THROW 50003, 'price_not_set', 1;
    END;

    -- Lock nearby bookings and blocks first, so the checks below can't race.
    IF EXISTS (
        SELECT 1
        FROM hh.booking WITH (UPDLOCK, HOLDLOCK)
        WHERE status = 'Booked'
          AND starts_at > DATEADD(MINUTE, -(90 + @buffer), @starts_at)
          AND starts_at < DATEADD(MINUTE, @buffer, @ends_at)
          AND @starts_at < DATEADD(MINUTE, @buffer, ends_at))
        THROW 50001, 'slot_taken', 1;

    IF EXISTS (
        SELECT 1
        FROM hh.time_block WITH (UPDLOCK, HOLDLOCK)
        WHERE starts_at < @ends_at AND @starts_at < ends_at)
        THROW 50004, 'slot_blocked', 1;

    -- On the grid, within hours, not over lunch, enough notice, not too far ahead.
    IF NOT EXISTS (
        SELECT 1
        FROM hh.fn_day_slots(CAST(@starts_at AS DATE), @minutes, @now) AS s
        WHERE s.starts_at = @starts_at AND s.is_open = 1)
        THROW 50007, 'slot_not_offered', 1;

    -- Find or create the client (one record per person).
    SELECT @client_id = client_id FROM hh.client WITH (UPDLOCK, HOLDLOCK)
    WHERE @phone_digits IS NOT NULL AND phone_digits = @phone_digits;

    IF @client_id IS NULL
        SELECT @client_id = client_id FROM hh.client WITH (UPDLOCK, HOLDLOCK)
        WHERE @email IS NOT NULL AND email = @email;

    IF @client_id IS NULL
    BEGIN
        INSERT INTO hh.client (full_name, phone_digits, email)
        OUTPUT inserted.client_id INTO @ids
        VALUES (@client_name, @phone_digits, @email);
        SELECT @client_id = id FROM @ids;
        DELETE FROM @ids;
    END
    ELSE
    BEGIN
        UPDATE hh.client
        SET phone_digits = CASE WHEN phone_digits IS NULL AND @phone_digits IS NOT NULL
                                 AND NOT EXISTS (SELECT 1 FROM hh.client WHERE phone_digits = @phone_digits)
                                THEN @phone_digits ELSE phone_digits END,
            email        = CASE WHEN email IS NULL AND @email IS NOT NULL
                                 AND NOT EXISTS (SELECT 1 FROM hh.client WHERE email = @email)
                                THEN @email ELSE email END,
            updated_at   = SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'
        WHERE client_id = @client_id;
    END;

    INSERT INTO hh.booking (client_id, service_id, service_name, minutes, price_cents, starts_at, source)
    OUTPUT inserted.booking_id INTO @ids
    VALUES (@client_id, @service_id, @service_name, @minutes, @price, @starts_at, @source);
    SELECT @booking_id = id FROM @ids;

    INSERT INTO hh.appointment_token (token_hash, booking_id, expires_at)
    VALUES (@token_hash, @booking_id, @ends_at);

    COMMIT TRANSACTION;
END;
GO
