using System.Text;
using HealingHideaway.Core;

namespace HealingHideaway.Web.Endpoints;

public static class PublicEndpoints
{
    public static void MapPublicEndpoints(this WebApplication app)
    {
        app.MapGet("/appointment/{token}.ics", async (
            string token,
            HttpContext httpContext,
            BookingService bookings,
            SiteContentService siteContent,
            TimeProvider timeProvider,
            CancellationToken ct) =>
        {
            var appt = await bookings.GetAppointmentByTokenAsync(token, ct);
            if (appt is null)
            {
                return Results.NotFound();
            }

            var business = await siteContent.GetBusinessInfoAsync(ct);
            string ics = IcsGenerator.BuildIcs(
                appt.BookingId,
                appt.ServiceName,
                appt.Minutes,
                appt.StartsAt,
                appt.EndsAt,
                business.TherapistName,
                business.Address,
                timeProvider.GetUtcNow());

            httpContext.Response.Headers.CacheControl = "no-store";
            return Results.Text(ics, "text/calendar; charset=utf-8", Encoding.UTF8);
        });

        app.MapGet("/appointment/{token}/google", async (
            string token,
            BookingService bookings,
            SiteContentService siteContent,
            CancellationToken ct) =>
        {
            var appt = await bookings.GetAppointmentByTokenAsync(token, ct);
            if (appt is null)
            {
                return Results.NotFound();
            }

            var business = await siteContent.GetBusinessInfoAsync(ct);
            string url = IcsGenerator.BuildGoogleCalendarUrl(
                appt.ServiceName,
                appt.Minutes,
                appt.StartsAt,
                appt.EndsAt,
                business.TherapistName,
                business.Address);

            return Results.Redirect(url);
        });

        app.MapGet("/images/{id:guid}/{width:int}.webp", async (
            Guid id,
            int width,
            HttpContext httpContext,
            ImageService images,
            CancellationToken ct) =>
        {
            if (width is < 100 or > 2000)
            {
                return Results.NotFound();
            }

            byte[]? bytes = await images.GetVariantAsync(id, (short)width, ct);
            if (bytes is null)
            {
                return Results.NotFound();
            }

            httpContext.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            return Results.File(bytes, "image/webp");
        });

        app.MapGet("/staff/settings", () => Results.Redirect("/staff/site/search"));

        app.MapGet("/robots.txt", (IConfiguration config) =>
        {
            string baseUrl = (config["PublicSiteUrl"] ?? "").TrimEnd('/');
            var sb = new StringBuilder();
            sb.AppendLine("User-agent: *");
            sb.AppendLine("Disallow: /staff");
            sb.AppendLine("Disallow: /booked/");
            sb.AppendLine("Disallow: /appointment/");
            sb.AppendLine("Disallow: /images/");
            if (!string.IsNullOrWhiteSpace(baseUrl))
            {
                sb.AppendLine($"Sitemap: {baseUrl}/sitemap.xml");
            }
            return Results.Text(sb.ToString(), "text/plain; charset=utf-8");
        });

        app.MapGet("/sitemap.xml", (IConfiguration config) =>
        {
            string baseUrl = (config["PublicSiteUrl"] ?? "https://localhost").TrimEnd('/');
            string xml = $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
                  <url><loc>{System.Security.SecurityElement.Escape(baseUrl + "/")}</loc></url>
                  <url><loc>{System.Security.SecurityElement.Escape(baseUrl + "/book")}</loc></url>
                </urlset>
                """;
            return Results.Text(xml, "application/xml; charset=utf-8");
        });
    }
}
