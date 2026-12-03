/*
  Healing Hideaway: schema (V1)
  Target: SQL Server 2019+ (temporal tables, AT TIME ZONE).
  Design notes: docs/database.md

  Conventions
  - Everything lives in schema [hh]; automatic history tables in [hh_history].
  - Times: DATETIMEOFFSET(0) in US Central time (offset -06:00 or -05:00),
    e.g. 2026-12-05 10:00:00 -06:00. A CHECK keeps every stored offset Central.
    Automatic history periods (valid_from / valid_to) are UTC: SQL Server sets them.
    Use the hh.v_*_history views to read them in Central time.
  - Money: BIGINT cents. Never MONEY or floats.
  - IDs: UNIQUEIDENTIFIER (matches uuid::Uuid in kiosk-core), except services (INT).
  - Phone numbers are stored as digits only; emails lowercased by the app.
  - Nothing is encrypted (decision Nov 30). TDE or column encryption can be added
    later without changing this schema (see docs/database.md).

  Run batches separated by GO (sqlcmd, SSMS, Azure Data Studio, or the store's runner).
*/

SET XACT_ABORT ON;
GO

CREATE SCHEMA hh AUTHORIZATION dbo;
GO
CREATE SCHEMA hh_history AUTHORIZATION dbo;
GO

/* ---------------------------------------------------------------------------
   Staff
--------------------------------------------------------------------------- */

CREATE TABLE hh.staff_user (
    staff_user_id   UNIQUEIDENTIFIER NOT NULL CONSTRAINT df_staff_user_id DEFAULT NEWSEQUENTIALID(),
    email           NVARCHAR(254)    NOT NULL,
    display_name    NVARCHAR(60)     NOT NULL,
    password_hash   VARCHAR(255)     NOT NULL,   -- argon2 PHC string
    created_at      DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_staff_user_created DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    disabled_at     DATETIMEOFFSET(0) NULL,
    CONSTRAINT pk_staff_user PRIMARY KEY (staff_user_id),
    CONSTRAINT uq_staff_user_email UNIQUE (email),
    CONSTRAINT ck_staff_user_created_central CHECK (DATEPART(TZOFFSET, created_at) IN (-360, -300))
);
GO

-- Server-side sessions (web and kiosk). Only a SHA-256 of the session ID is stored.
CREATE TABLE hh.staff_session (
    session_hash    BINARY(32)       NOT NULL,
    staff_user_id   UNIQUEIDENTIFIER NOT NULL,
    channel         VARCHAR(5)       NOT NULL,   -- Web | Kiosk
    csrf_token      CHAR(43)         NOT NULL,   -- base64url, 32 random bytes
    created_at      DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_staff_session_created DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    last_seen_at    DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_staff_session_seen DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    expires_at      DATETIMEOFFSET(0) NOT NULL,
    CONSTRAINT pk_staff_session PRIMARY KEY (session_hash),
    CONSTRAINT fk_staff_session_user FOREIGN KEY (staff_user_id) REFERENCES hh.staff_user (staff_user_id),
    CONSTRAINT ck_staff_session_channel CHECK (channel IN ('Web', 'Kiosk'))
);
GO
CREATE INDEX ix_staff_session_expires ON hh.staff_session (expires_at);
GO

/* ---------------------------------------------------------------------------
   Services and prices (Website admin: Services & prices)
--------------------------------------------------------------------------- */

CREATE TABLE hh.service (
    service_id      INT IDENTITY(1, 1) NOT NULL,
    name            NVARCHAR(40)     NOT NULL,
    description     NVARCHAR(120)    NOT NULL CONSTRAINT df_service_description DEFAULT (N''),
    is_visible      BIT              NOT NULL CONSTRAINT df_service_visible DEFAULT (1),
    sort_order      INT              NOT NULL,
    updated_at      DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_service_updated DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    updated_by      UNIQUEIDENTIFIER NULL,
    valid_from      DATETIME2(3) GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
    valid_to        DATETIME2(3) GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
    PERIOD FOR SYSTEM_TIME (valid_from, valid_to),
    CONSTRAINT pk_service PRIMARY KEY (service_id),
    CONSTRAINT uq_service_name UNIQUE (name),
    CONSTRAINT fk_service_updated_by FOREIGN KEY (updated_by) REFERENCES hh.staff_user (staff_user_id),
    CONSTRAINT ck_service_name CHECK (LEN(name) > 0)
)
WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = hh_history.service));
GO

-- One row per length a treatment is offered at. price_cents NULL = not set yet ([PRICE]).
CREATE TABLE hh.service_option (
    service_id      INT              NOT NULL,
    minutes         SMALLINT         NOT NULL,
    price_cents     BIGINT           NULL,
    updated_at      DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_service_option_updated DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    updated_by      UNIQUEIDENTIFIER NULL,
    valid_from      DATETIME2(3) GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
    valid_to        DATETIME2(3) GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
    PERIOD FOR SYSTEM_TIME (valid_from, valid_to),
    CONSTRAINT pk_service_option PRIMARY KEY (service_id, minutes),
    CONSTRAINT fk_service_option_service FOREIGN KEY (service_id) REFERENCES hh.service (service_id),
    CONSTRAINT fk_service_option_updated_by FOREIGN KEY (updated_by) REFERENCES hh.staff_user (staff_user_id),
    CONSTRAINT ck_service_option_minutes CHECK (minutes IN (30, 60, 90)),
    CONSTRAINT ck_service_option_price CHECK (price_cents IS NULL OR price_cents > 0)
)
WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = hh_history.service_option));
GO

/* ---------------------------------------------------------------------------
   Clients and private notes (staff only)
--------------------------------------------------------------------------- */

CREATE TABLE hh.client (
    client_id       UNIQUEIDENTIFIER NOT NULL CONSTRAINT df_client_id DEFAULT NEWSEQUENTIALID(),
    full_name       NVARCHAR(100)    NOT NULL,
    phone_digits    VARCHAR(15)      NULL,       -- digits only, 7+ (matches kiosk-core rule)
    email           NVARCHAR(254)    NULL,       -- lowercased by the app
    created_at      DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_client_created DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    updated_at      DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_client_updated DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    CONSTRAINT pk_client PRIMARY KEY (client_id),
    CONSTRAINT ck_client_contact CHECK (phone_digits IS NOT NULL OR email IS NOT NULL),
    CONSTRAINT ck_client_phone CHECK (phone_digits IS NULL OR (LEN(phone_digits) >= 7 AND phone_digits NOT LIKE '%[^0-9]%')),
    CONSTRAINT ck_client_email CHECK (email IS NULL OR email LIKE '%_@_%._%'),
    CONSTRAINT ck_client_name CHECK (LEN(full_name) > 0)
);
GO
-- One record per person: a phone or an email belongs to one client.
CREATE UNIQUE INDEX ux_client_phone ON hh.client (phone_digits) WHERE phone_digits IS NOT NULL;
CREATE UNIQUE INDEX ux_client_email ON hh.client (email) WHERE email IS NOT NULL;
CREATE INDEX ix_client_name ON hh.client (full_name);
GO

CREATE TABLE hh.client_note (
    note_id         UNIQUEIDENTIFIER NOT NULL CONSTRAINT df_client_note_id DEFAULT NEWSEQUENTIALID(),
    client_id       UNIQUEIDENTIFIER NOT NULL,
    body            NVARCHAR(2000)   NOT NULL,
    created_at      DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_client_note_created DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    created_by      UNIQUEIDENTIFIER NULL,
    edited_at       DATETIMEOFFSET(0) NULL,
    CONSTRAINT pk_client_note PRIMARY KEY (note_id),
    CONSTRAINT fk_client_note_client FOREIGN KEY (client_id) REFERENCES hh.client (client_id),
    CONSTRAINT fk_client_note_created_by FOREIGN KEY (created_by) REFERENCES hh.staff_user (staff_user_id),
    CONSTRAINT ck_client_note_body CHECK (LEN(body) > 0)
);
GO
CREATE INDEX ix_client_note_client ON hh.client_note (client_id, created_at DESC);
GO

/* ---------------------------------------------------------------------------
   Bookings, appointment links, payments
--------------------------------------------------------------------------- */

CREATE TABLE hh.booking (
    booking_id      UNIQUEIDENTIFIER NOT NULL CONSTRAINT df_booking_id DEFAULT NEWSEQUENTIALID(),
    client_id       UNIQUEIDENTIFIER NOT NULL,
    service_id      INT              NOT NULL,
    service_name    NVARCHAR(40)     NOT NULL,   -- snapshot at booking time
    minutes         SMALLINT         NOT NULL,
    price_cents     BIGINT           NOT NULL,   -- snapshot at booking time (0 only with HH_ALLOW_UNPRICED in dev)
    starts_at       DATETIMEOFFSET(0) NOT NULL,
    ends_at         AS DATEADD(MINUTE, minutes, starts_at) PERSISTED,
    status          VARCHAR(9)       NOT NULL CONSTRAINT df_booking_status DEFAULT ('Booked'),
    source          VARCHAR(5)       NOT NULL,
    created_at      DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_booking_created DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    cancelled_at    DATETIMEOFFSET(0) NULL,
    CONSTRAINT pk_booking PRIMARY KEY (booking_id),
    CONSTRAINT fk_booking_client FOREIGN KEY (client_id) REFERENCES hh.client (client_id),
    CONSTRAINT fk_booking_service FOREIGN KEY (service_id) REFERENCES hh.service (service_id),
    CONSTRAINT ck_booking_minutes CHECK (minutes IN (30, 60, 90)),
    CONSTRAINT ck_booking_price CHECK (price_cents >= 0),
    CONSTRAINT ck_booking_status CHECK (status IN ('Booked', 'Cancelled', 'NoShow')),
    CONSTRAINT ck_booking_source CHECK (source IN ('Kiosk', 'Web', 'Staff')),
    CONSTRAINT ck_booking_cancelled CHECK ((status = 'Cancelled' AND cancelled_at IS NOT NULL) OR (status <> 'Cancelled' AND cancelled_at IS NULL)),
    CONSTRAINT ck_booking_starts_central CHECK (DATEPART(TZOFFSET, starts_at) IN (-360, -300))
);
GO
CREATE INDEX ix_booking_starts ON hh.booking (starts_at) INCLUDE (ends_at, status, minutes);
CREATE INDEX ix_booking_client ON hh.booking (client_id, starts_at DESC);
GO

-- Link for the kiosk QR code and the Booked page. Only a SHA-256 of the token is stored.
CREATE TABLE hh.appointment_token (
    token_hash      BINARY(32)       NOT NULL,
    booking_id      UNIQUEIDENTIFIER NOT NULL,
    expires_at      DATETIMEOFFSET(0) NOT NULL,   -- when the appointment ends
    CONSTRAINT pk_appointment_token PRIMARY KEY (token_hash),
    CONSTRAINT uq_appointment_token_booking UNIQUE (booking_id),
    CONSTRAINT fk_appointment_token_booking FOREIGN KEY (booking_id) REFERENCES hh.booking (booking_id)
);
GO

-- At most one payment per booking. History of edits is kept automatically.
CREATE TABLE hh.payment (
    booking_id      UNIQUEIDENTIFIER NOT NULL,
    paid_cents      BIGINT           NOT NULL,
    tip_cents       BIGINT           NOT NULL CONSTRAINT df_payment_tip DEFAULT (0),
    method          VARCHAR(6)       NOT NULL CONSTRAINT df_payment_method DEFAULT ('Manual'),
    processor_ref   NVARCHAR(100)    NULL,        -- Square/Stripe payment ID, later
    paid_at         DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_payment_paid DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    recorded_by     UNIQUEIDENTIFIER NULL,        -- NULL when a processor webhook records it
    valid_from      DATETIME2(3) GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
    valid_to        DATETIME2(3) GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
    PERIOD FOR SYSTEM_TIME (valid_from, valid_to),
    CONSTRAINT pk_payment PRIMARY KEY (booking_id),
    CONSTRAINT fk_payment_booking FOREIGN KEY (booking_id) REFERENCES hh.booking (booking_id),
    CONSTRAINT fk_payment_recorded_by FOREIGN KEY (recorded_by) REFERENCES hh.staff_user (staff_user_id),
    CONSTRAINT ck_payment_paid CHECK (paid_cents > 0),
    CONSTRAINT ck_payment_tip CHECK (tip_cents >= 0),
    CONSTRAINT ck_payment_method CHECK (method IN ('Manual', 'Card')),
    CONSTRAINT ck_payment_card_ref CHECK (method = 'Manual' OR processor_ref IS NOT NULL)
)
WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = hh_history.payment));
GO

/* ---------------------------------------------------------------------------
   Schedule: weekly hours, booking rules, blocked time
--------------------------------------------------------------------------- */

-- One row per open weekday (ISO: 1 = Monday ... 7 = Sunday). No row = closed.
CREATE TABLE hh.weekly_hours (
    iso_weekday     TINYINT          NOT NULL,
    opens_at        TIME(0)          NOT NULL,
    closes_at       TIME(0)          NOT NULL,
    lunch_start     TIME(0)          NULL,
    lunch_end       TIME(0)          NULL,
    updated_at      DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_weekly_hours_updated DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    updated_by      UNIQUEIDENTIFIER NULL,
    valid_from      DATETIME2(3) GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
    valid_to        DATETIME2(3) GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
    PERIOD FOR SYSTEM_TIME (valid_from, valid_to),
    CONSTRAINT pk_weekly_hours PRIMARY KEY (iso_weekday),
    CONSTRAINT fk_weekly_hours_updated_by FOREIGN KEY (updated_by) REFERENCES hh.staff_user (staff_user_id),
    CONSTRAINT ck_weekly_hours_day CHECK (iso_weekday BETWEEN 1 AND 7),
    CONSTRAINT ck_weekly_hours_range CHECK (opens_at < closes_at),
    CONSTRAINT ck_weekly_hours_lunch CHECK (
        (lunch_start IS NULL AND lunch_end IS NULL)
        OR (lunch_start IS NOT NULL AND lunch_end IS NOT NULL
            AND lunch_start >= opens_at AND lunch_end <= closes_at AND lunch_start < lunch_end))
)
WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = hh_history.weekly_hours));
GO

-- Single row (id = 1).
CREATE TABLE hh.booking_rules (
    rules_id            TINYINT      NOT NULL CONSTRAINT df_booking_rules_id DEFAULT (1),
    buffer_minutes      SMALLINT     NOT NULL,   -- time between clients
    step_minutes        SMALLINT     NOT NULL,   -- spacing of start times
    min_notice_minutes  INT          NOT NULL,   -- how far ahead a booking must be made
    max_advance_days    SMALLINT     NULL,       -- NULL = no limit
    updated_at      DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_booking_rules_updated DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    updated_by      UNIQUEIDENTIFIER NULL,
    valid_from      DATETIME2(3) GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
    valid_to        DATETIME2(3) GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
    PERIOD FOR SYSTEM_TIME (valid_from, valid_to),
    CONSTRAINT pk_booking_rules PRIMARY KEY (rules_id),
    CONSTRAINT fk_booking_rules_updated_by FOREIGN KEY (updated_by) REFERENCES hh.staff_user (staff_user_id),
    CONSTRAINT ck_booking_rules_single CHECK (rules_id = 1),
    CONSTRAINT ck_booking_rules_values CHECK (buffer_minutes >= 0 AND step_minutes IN (15, 30, 60) AND min_notice_minutes >= 0
                                             AND (max_advance_days IS NULL OR max_advance_days > 0))
)
WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = hh_history.booking_rules));
GO

-- Blocked time: part of a day, a whole day, or several days off. Reason is private.
CREATE TABLE hh.time_block (
    block_id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT df_time_block_id DEFAULT NEWSEQUENTIALID(),
    starts_at       DATETIMEOFFSET(0) NOT NULL,
    ends_at         DATETIMEOFFSET(0) NOT NULL,
    all_day         BIT              NOT NULL,
    reason          VARCHAR(8)       NOT NULL,
    note            NVARCHAR(100)    NULL,        -- private, e.g. "Holidays"
    created_at      DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_time_block_created DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    created_by      UNIQUEIDENTIFIER NULL,
    CONSTRAINT pk_time_block PRIMARY KEY (block_id),
    CONSTRAINT fk_time_block_created_by FOREIGN KEY (created_by) REFERENCES hh.staff_user (staff_user_id),
    CONSTRAINT ck_time_block_range CHECK (starts_at < ends_at),
    CONSTRAINT ck_time_block_reason CHECK (reason IN ('Personal', 'Break', 'Errand', 'Admin', 'TimeOff')),
    CONSTRAINT ck_time_block_central CHECK (DATEPART(TZOFFSET, starts_at) IN (-360, -300) AND DATEPART(TZOFFSET, ends_at) IN (-360, -300))
);
GO
CREATE INDEX ix_time_block_range ON hh.time_block (starts_at, ends_at);
GO

/* ---------------------------------------------------------------------------
   Website content (Website admin: Business details, About & photos, Search & Google)
--------------------------------------------------------------------------- */

CREATE TABLE hh.image (
    image_id        UNIQUEIDENTIFIER NOT NULL CONSTRAINT df_image_id DEFAULT NEWSEQUENTIALID(),
    purpose         VARCHAR(8)       NOT NULL,   -- Portrait (4:5) | Share (1200x630)
    source_width    SMALLINT         NOT NULL,
    source_height   SMALLINT         NOT NULL,
    created_at      DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_image_created DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    created_by      UNIQUEIDENTIFIER NULL,
    CONSTRAINT pk_image PRIMARY KEY (image_id),
    CONSTRAINT fk_image_created_by FOREIGN KEY (created_by) REFERENCES hh.staff_user (staff_user_id),
    CONSTRAINT ck_image_purpose CHECK (purpose IN ('Portrait', 'Share')),
    CONSTRAINT ck_image_size CHECK (source_width >= 1200 OR source_height >= 1200)
);
GO

-- Re-encoded WebP sizes. The original upload is never stored.
CREATE TABLE hh.image_variant (
    image_id        UNIQUEIDENTIFIER NOT NULL,
    width           SMALLINT         NOT NULL,
    height          SMALLINT         NOT NULL,
    webp            VARBINARY(MAX)   NOT NULL,
    CONSTRAINT pk_image_variant PRIMARY KEY (image_id, width),
    CONSTRAINT fk_image_variant_image FOREIGN KEY (image_id) REFERENCES hh.image (image_id) ON DELETE CASCADE,
    CONSTRAINT ck_image_variant_size CHECK (width > 0 AND height > 0)
);
GO

-- Single row (id = 1). Empty fields show placeholders on the site.
CREATE TABLE hh.business_info (
    info_id             TINYINT       NOT NULL CONSTRAINT df_business_info_id DEFAULT (1),
    business_name       NVARCHAR(60)  NOT NULL,
    therapist_name      NVARCHAR(40)  NOT NULL,
    phone_digits        VARCHAR(15)   NULL,
    can_text            BIT           NOT NULL CONSTRAINT df_business_info_text DEFAULT (1),
    email               NVARCHAR(254) NULL,
    street              NVARCHAR(100) NULL,
    unit                NVARCHAR(30)  NULL,
    city                NVARCHAR(60)  NULL,
    state_code          CHAR(2)       NULL,
    zip                 VARCHAR(10)   NULL,
    getting_here        NVARCHAR(300) NULL,
    cancellation_policy NVARCHAR(600) NULL,
    before_visit        NVARCHAR(300) NULL,
    updated_at      DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_business_info_updated DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    updated_by      UNIQUEIDENTIFIER NULL,
    valid_from      DATETIME2(3) GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
    valid_to        DATETIME2(3) GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
    PERIOD FOR SYSTEM_TIME (valid_from, valid_to),
    CONSTRAINT pk_business_info PRIMARY KEY (info_id),
    CONSTRAINT fk_business_info_updated_by FOREIGN KEY (updated_by) REFERENCES hh.staff_user (staff_user_id),
    CONSTRAINT ck_business_info_single CHECK (info_id = 1),
    CONSTRAINT ck_business_info_phone CHECK (phone_digits IS NULL OR (LEN(phone_digits) >= 7 AND phone_digits NOT LIKE '%[^0-9]%')),
    CONSTRAINT ck_business_info_email CHECK (email IS NULL OR email LIKE '%_@_%._%'),
    CONSTRAINT ck_business_info_state CHECK (state_code IS NULL OR state_code COLLATE Latin1_General_BIN LIKE '[A-Z][A-Z]'),
    CONSTRAINT ck_business_info_zip CHECK (zip IS NULL OR zip LIKE '[0-9][0-9][0-9][0-9][0-9]' OR zip LIKE '[0-9][0-9][0-9][0-9][0-9]-[0-9][0-9][0-9][0-9]')
)
WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = hh_history.business_info));
GO

-- Single row (id = 1): top of the home page and About Lindsey.
CREATE TABLE hh.home_content (
    content_id      TINYINT          NOT NULL CONSTRAINT df_home_content_id DEFAULT (1),
    eyebrow         NVARCHAR(60)     NOT NULL,
    heading         NVARCHAR(60)     NOT NULL,   -- may contain one line break
    intro           NVARCHAR(240)    NOT NULL,
    bio             NVARCHAR(600)    NULL,
    credentials     NVARCHAR(120)    NULL,
    photo_image_id  UNIQUEIDENTIFIER NULL,
    photo_alt       NVARCHAR(200)    NULL,
    share_image_id  UNIQUEIDENTIFIER NULL,
    updated_at      DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_home_content_updated DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    updated_by      UNIQUEIDENTIFIER NULL,
    valid_from      DATETIME2(3) GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
    valid_to        DATETIME2(3) GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
    PERIOD FOR SYSTEM_TIME (valid_from, valid_to),
    CONSTRAINT pk_home_content PRIMARY KEY (content_id),
    CONSTRAINT fk_home_content_photo FOREIGN KEY (photo_image_id) REFERENCES hh.image (image_id),
    CONSTRAINT fk_home_content_share FOREIGN KEY (share_image_id) REFERENCES hh.image (image_id),
    CONSTRAINT fk_home_content_updated_by FOREIGN KEY (updated_by) REFERENCES hh.staff_user (staff_user_id),
    CONSTRAINT ck_home_content_single CHECK (content_id = 1),
    CONSTRAINT ck_home_content_alt CHECK (photo_image_id IS NULL OR LEN(photo_alt) > 0)
)
WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = hh_history.home_content));
GO

-- Search listing per public page.
CREATE TABLE hh.seo_page (
    page            VARCHAR(4)       NOT NULL,   -- Home | Book
    title           NVARCHAR(60)     NOT NULL,
    description     NVARCHAR(160)    NOT NULL,
    updated_at      DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_seo_page_updated DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    updated_by      UNIQUEIDENTIFIER NULL,
    valid_from      DATETIME2(3) GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
    valid_to        DATETIME2(3) GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
    PERIOD FOR SYSTEM_TIME (valid_from, valid_to),
    CONSTRAINT pk_seo_page PRIMARY KEY (page),
    CONSTRAINT fk_seo_page_updated_by FOREIGN KEY (updated_by) REFERENCES hh.staff_user (staff_user_id),
    CONSTRAINT ck_seo_page_page CHECK (page IN ('Home', 'Book'))
)
WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = hh_history.seo_page));
GO

-- Single row (id = 1). IDs only, never script snippets. Full format checks live in web-api.
CREATE TABLE hh.site_settings (
    settings_id         TINYINT      NOT NULL CONSTRAINT df_site_settings_id DEFAULT (1),
    google_tag_id       VARCHAR(22)  NULL,       -- G-XXXX
    google_ads_id       VARCHAR(18)  NULL,       -- AW-123456
    site_verification   VARCHAR(100) NULL,
    ask_consent         BIT          NOT NULL CONSTRAINT df_site_settings_consent DEFAULT (1),
    updated_at      DATETIMEOFFSET(0) NOT NULL CONSTRAINT df_site_settings_updated DEFAULT (SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time'),
    updated_by      UNIQUEIDENTIFIER NULL,
    valid_from      DATETIME2(3) GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
    valid_to        DATETIME2(3) GENERATED ALWAYS AS ROW END HIDDEN NOT NULL,
    PERIOD FOR SYSTEM_TIME (valid_from, valid_to),
    CONSTRAINT pk_site_settings PRIMARY KEY (settings_id),
    CONSTRAINT fk_site_settings_updated_by FOREIGN KEY (updated_by) REFERENCES hh.staff_user (staff_user_id),
    CONSTRAINT ck_site_settings_single CHECK (settings_id = 1),
    CONSTRAINT ck_site_settings_tag CHECK (google_tag_id IS NULL OR (google_tag_id LIKE 'G-%' AND google_tag_id COLLATE Latin1_General_BIN NOT LIKE '%[^A-Z0-9-]%')),
    CONSTRAINT ck_site_settings_ads CHECK (google_ads_id IS NULL OR (google_ads_id LIKE 'AW-%' AND SUBSTRING(google_ads_id, 4, 20) NOT LIKE '%[^0-9]%')),
    CONSTRAINT ck_site_settings_verif CHECK (site_verification IS NULL OR (LEN(site_verification) >= 10 AND site_verification NOT LIKE '%[^A-Za-z0-9_-]%'))
)
WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = hh_history.site_settings));
GO
