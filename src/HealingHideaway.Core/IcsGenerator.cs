using System.Text;

namespace HealingHideaway.Core;

public static class IcsGenerator
{
    public static string BuildIcs(
        Guid bookingId,
        string serviceName,
        short minutes,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        string therapistName,
        string location,
        DateTimeOffset utcNow)
    {
        string summary = Escape($"{serviceName} massage ({minutes} min) — Healing Hideaway");
        string description = Escape($"With {therapistName}. Payment is taken at your appointment.");
        string escapedLocation = Escape(location);

        string dtStamp = utcNow.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'");
        string dtStart = startsAt.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'");
        string dtEnd = endsAt.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'");

        var sb = new StringBuilder();
        sb.Append("BEGIN:VCALENDAR\r\n");
        sb.Append("VERSION:2.0\r\n");
        sb.Append("PRODID:-//Healing Hideaway//Booking//EN\r\n");
        sb.Append("CALSCALE:GREGORIAN\r\n");
        sb.Append("METHOD:PUBLISH\r\n");
        sb.Append("BEGIN:VEVENT\r\n");
        sb.Append($"UID:{bookingId:D}@healinghideaway\r\n");
        sb.Append($"DTSTAMP:{dtStamp}\r\n");
        sb.Append($"DTSTART:{dtStart}\r\n");
        sb.Append($"DTEND:{dtEnd}\r\n");
        sb.Append($"SUMMARY:{summary}\r\n");
        sb.Append($"DESCRIPTION:{description}\r\n");
        sb.Append($"LOCATION:{escapedLocation}\r\n");
        sb.Append("BEGIN:VALARM\r\n");
        sb.Append("ACTION:DISPLAY\r\n");
        sb.Append("DESCRIPTION:Massage appointment in 2 hours\r\n");
        sb.Append("TRIGGER:-PT2H\r\n");
        sb.Append("END:VALARM\r\n");
        sb.Append("END:VEVENT\r\n");
        sb.Append("END:VCALENDAR\r\n");
        return sb.ToString();
    }

    public static string BuildGoogleCalendarUrl(
        string serviceName,
        short minutes,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        string therapistName,
        string location)
    {
        string text = Uri.EscapeDataString($"{serviceName} massage ({minutes} min) — Healing Hideaway");
        string dates = $"{startsAt.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}/{endsAt.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}";
        string details = Uri.EscapeDataString($"With {therapistName}. Payment is taken at your appointment.");
        string loc = Uri.EscapeDataString(location);

        return $"https://calendar.google.com/calendar/render?action=TEMPLATE&text={text}&dates={dates}&details={details}&location={loc}";
    }

    public static string Escape(string value) =>
        value
            .Replace("\\", "\\\\")
            .Replace("\r\n", "\\n")
            .Replace("\n", "\\n")
            .Replace("\r", "\\n")
            .Replace(";", "\\;")
            .Replace(",", "\\,");
}
