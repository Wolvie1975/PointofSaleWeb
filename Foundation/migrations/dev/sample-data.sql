/*
  DEVELOPMENT ONLY. Never run against the office or production database.
  The same obviously fake clients as kiosk-core's Store::add_sample_data():
  past visits relative to today, with notes, so the staff screens have something to show.
  Paid sample visits use $1.00 because real prices aren't set yet.
*/

SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @today DATETIME2(0) = CAST(CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time' AS DATE) AS DATETIME2(0));
DECLARE @avery UNIQUEIDENTIFIER = NEWID(), @jordan UNIQUEIDENTIFIER = NEWID(), @riley UNIQUEIDENTIFIER = NEWID();
DECLARE @b1 UNIQUEIDENTIFIER = NEWID(), @b2 UNIQUEIDENTIFIER = NEWID(), @b3 UNIQUEIDENTIFIER = NEWID();

INSERT INTO hh.client (client_id, full_name, phone_digits, email)
VALUES (@avery,  N'Avery Example', '5550101', N'avery@example.com'),
       (@jordan, N'Jordan Sample', '5550102', NULL),
       (@riley,  N'Riley Test',    NULL,      N'riley@example.com');

-- 10:00 AM Central, 14 / 7 / 3 days ago.
INSERT INTO hh.booking (booking_id, client_id, service_id, service_name, minutes, price_cents, starts_at, source)
VALUES (@b1, @avery,  1, N'Swedish',     60, 0, DATEADD(HOUR, 10, DATEADD(DAY, -14, @today)) AT TIME ZONE 'Central Standard Time', 'Kiosk'),
       (@b2, @jordan, 2, N'Deep tissue', 90, 0, DATEADD(HOUR, 10, DATEADD(DAY, -7,  @today)) AT TIME ZONE 'Central Standard Time', 'Web'),
       (@b3, @riley,  3, N'Hot stone',   90, 0, DATEADD(HOUR, 10, DATEADD(DAY, -3,  @today)) AT TIME ZONE 'Central Standard Time', 'Web');

-- Avery and Riley paid; Jordan is "to record".
INSERT INTO hh.payment (booking_id, paid_cents, tip_cents, method)
VALUES (@b1, 100, 0, 'Manual'),
       (@b3, 100, 0, 'Manual');

INSERT INTO hh.client_note (client_id, body)
VALUES (@avery,  N'Prefers lighter pressure on the shoulders.'),
       (@avery,  N'Mentioned lower back stiffness from desk work. Check in next visit.'),
       (@jordan, N'Allergic to nut oils: use the unscented, nut-free lotion.');

COMMIT TRANSACTION;
GO
