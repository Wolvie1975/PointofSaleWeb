/*
  Healing Hideaway: views and procedures (V2)
  Booking rules that need the calendar (hours, lunch, 24-hour notice, 30-minute grid)
  stay in kiosk-core. The database guards what must be atomic: no double booking,
  no booking into blocked time, a treatment offered at that length, a price snapshot.
*/

/* ---------------------------------------------------------------------------
   Public menu: visible treatments and the lengths they're offered at.
   price_cents NULL = not set yet (show [PRICE]).
--------------------------------------------------------------------------- */
CREATE OR ALTER VIEW hh.v_service_menu
AS
SELECT s.service_id,
       s.name,
       s.description,
       s.sort_order,
       o.minutes,
       o.price_cents
FROM hh.service AS s
JOIN hh.service_option AS o ON o.service_id = s.service_id
WHERE s.is_visible = 1;
GO

/* ---------------------------------------------------------------------------
   Bookings as staff see them (Today, Calendar, Client, To record).
   Staff only: includes client name and contact.
--------------------------------------------------------------------------- */
CREATE OR ALTER VIEW hh.v_booking_staff
AS
SELECT b.booking_id,
       b.starts_at,
       b.ends_at,
       b.minutes,
       b.service_id,
       b.service_name,
       b.price_cents,
       b.status,
       b.source,
       b.created_at,
       c.client_id,
       c.full_name,
       c.phone_digits,
       c.email,
       p.paid_cents,
       p.tip_cents,
       p.paid_cents + p.tip_cents AS total_cents,   -- derived, never stored
       p.method,
       p.paid_at,
       CASE
           WHEN b.status <> 'Booked' THEN b.status
           WHEN p.booking_id IS NOT NULL THEN 'Paid'
           WHEN b.starts_at <= (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time') THEN 'Unpaid'
           ELSE 'Upcoming'
       END AS payment_state
FROM hh.booking AS b
JOIN hh.client AS c ON c.client_id = b.client_id
LEFT JOIN hh.payment AS p ON p.booking_id = b.booking_id;
GO

-- Visits that have started and have no payment recorded.
CREATE OR ALTER VIEW hh.v_to_record
AS
SELECT booking_id, starts_at, ends_at, minutes, service_name, price_cents, client_id, full_name, phone_digits, email
FROM hh.v_booking_staff
WHERE payment_state = 'Unpaid';
GO

-- Client list rows.
CREATE OR ALTER VIEW hh.v_client_summary
AS
SELECT c.client_id,
       c.full_name,
       c.phone_digits,
       c.email,
       (SELECT COUNT(*) FROM hh.booking AS b WHERE b.client_id = c.client_id AND b.status <> 'Cancelled') AS booking_count,
       (SELECT COUNT(*) FROM hh.v_to_record AS r WHERE r.client_id = c.client_id) AS unpaid_count,
       (SELECT COUNT(*) FROM hh.client_note AS n WHERE n.client_id = c.client_id) AS note_count,
       (SELECT MIN(b.starts_at) FROM hh.booking AS b
         WHERE b.client_id = c.client_id AND b.status = 'Booked'
           AND b.starts_at > (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time')) AS next_visit
FROM hh.client AS c;
GO

/* ---------------------------------------------------------------------------
   History, shown in Central time. (SQL Server keeps history periods in UTC.)
--------------------------------------------------------------------------- */
CREATE OR ALTER VIEW hh.v_payment_history
AS
SELECT p.booking_id,
       p.paid_cents,
       p.tip_cents,
       p.method,
       p.processor_ref,
       p.recorded_by,
       (p.valid_from AT TIME ZONE 'UTC') AT TIME ZONE 'Central Standard Time' AS changed_at,
       CASE WHEN p.valid_to >= '9999-12-31' THEN CAST(NULL AS DATETIMEOFFSET(3))
            ELSE (p.valid_to AT TIME ZONE 'UTC') AT TIME ZONE 'Central Standard Time' END AS replaced_at
FROM hh.payment FOR SYSTEM_TIME ALL AS p;
GO

CREATE OR ALTER VIEW hh.v_price_history
AS
SELECT o.service_id,
       o.minutes,
       o.price_cents,
       o.updated_by,
       (o.valid_from AT TIME ZONE 'UTC') AT TIME ZONE 'Central Standard Time' AS changed_at,
       CASE WHEN o.valid_to >= '9999-12-31' THEN CAST(NULL AS DATETIMEOFFSET(3))
            ELSE (o.valid_to AT TIME ZONE 'UTC') AT TIME ZONE 'Central Standard Time' END AS replaced_at
FROM hh.service_option FOR SYSTEM_TIME ALL AS o;
GO

/* ---------------------------------------------------------------------------
   Create a booking atomically.
   Errors (THROW): 50001 slot_taken, 50002 service_not_offered,
                   50003 price_not_set, 50004 slot_blocked,
                   50005 contact_required, 50006 booking_rules_missing.
   Clients are matched by phone, then email; an existing client's name is kept.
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
    @allow_unpriced BIT              = 0,       -- HH_ALLOW_UNPRICED (development only)
    @booking_id     UNIQUEIDENTIFIER OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @ends_at DATETIMEOFFSET(0) = DATEADD(MINUTE, @minutes, @starts_at);
    DECLARE @buffer INT = (SELECT buffer_minutes FROM hh.booking_rules WHERE rules_id = 1);
    DECLARE @service_name NVARCHAR(40), @price BIGINT, @client_id UNIQUEIDENTIFIER;
    DECLARE @ids TABLE (id UNIQUEIDENTIFIER);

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

    -- Another booking (plus the time between clients) overlaps? Range-locked until commit,
    -- so two requests for the same time can't both get through.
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
        -- Fill in contact details we didn't have, unless another client already uses them.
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

/* ---------------------------------------------------------------------------
   Record or edit a payment (amount + tip). History is kept automatically.
   Errors: 50010 booking_not_found, 50011 invalid_payment.
--------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE hh.usp_record_payment
    @booking_id     UNIQUEIDENTIFIER,
    @paid_cents     BIGINT,
    @tip_cents      BIGINT,
    @recorded_by    UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @paid_cents IS NULL OR @paid_cents <= 0 OR @tip_cents IS NULL OR @tip_cents < 0
        THROW 50011, 'invalid_payment', 1;

    BEGIN TRANSACTION;

    IF NOT EXISTS (SELECT 1 FROM hh.booking WHERE booking_id = @booking_id AND status <> 'Cancelled')
        THROW 50010, 'booking_not_found', 1;

    UPDATE hh.payment WITH (UPDLOCK, HOLDLOCK)
    SET paid_cents = @paid_cents,
        tip_cents = @tip_cents,
        recorded_by = @recorded_by          -- paid_at keeps the first recording time
    WHERE booking_id = @booking_id;

    IF @@ROWCOUNT = 0
        INSERT INTO hh.payment (booking_id, paid_cents, tip_cents, method, recorded_by)
        VALUES (@booking_id, @paid_cents, @tip_cents, 'Manual', @recorded_by);

    COMMIT TRANSACTION;
END;
GO

/* ---------------------------------------------------------------------------
   Housekeeping: run on a timer (e.g. hourly) from web-api.
--------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE hh.usp_purge_expired
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @now DATETIMEOFFSET(0) = SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time';
    DELETE FROM hh.staff_session WHERE expires_at < @now;
    DELETE FROM hh.appointment_token WHERE expires_at < @now;
END;
GO

/* ---------------------------------------------------------------------------
   Least-privilege role for the app login. Create the login and user in
   migrations/README.md, then: ALTER ROLE hh_app ADD MEMBER pos_app;
--------------------------------------------------------------------------- */
CREATE ROLE hh_app AUTHORIZATION dbo;
GO
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::hh TO hh_app;
GRANT EXECUTE ON SCHEMA::hh TO hh_app;
GRANT SELECT ON SCHEMA::hh_history TO hh_app;
GO
