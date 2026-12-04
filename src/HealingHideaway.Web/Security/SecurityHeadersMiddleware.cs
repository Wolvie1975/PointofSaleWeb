using HealingHideaway.Core;

namespace HealingHideaway.Web.Security;

public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, SiteContentService siteContent)
    {
        var headers = context.Response.Headers;

        headers["X-Content-Type-Options"] = "nosniff";
        headers["Referrer-Policy"] = "same-origin";

        string path = context.Request.Path.Value ?? "/";
        bool isTagEligiblePage =
            string.Equals(path, "/", StringComparison.Ordinal) ||
            string.Equals(path, "/book", StringComparison.OrdinalIgnoreCase);

        string scriptSrc = "'self'";
        string imgSrc = "'self' data:";
        string connectSrc = "'self'";

        if (isTagEligiblePage)
        {
            var settings = await siteContent.GetSiteSettingsAsync(context.RequestAborted);
            if (!string.IsNullOrWhiteSpace(settings.GoogleTagId))
            {
                scriptSrc += " https://www.googletagmanager.com";
                imgSrc += " https://www.googletagmanager.com https://*.google-analytics.com";
                connectSrc += " https://*.google-analytics.com https://*.analytics.google.com https://www.googletagmanager.com";
            }
            if (!string.IsNullOrWhiteSpace(settings.GoogleAdsId))
            {
                scriptSrc += " https://www.googleadservices.com https://googleads.g.doubleclick.net";
                imgSrc += " https://www.google.com https://googleads.g.doubleclick.net";
                connectSrc += " https://www.google.com";
            }
        }

        headers["Content-Security-Policy"] =
            $"default-src 'self'; script-src {scriptSrc}; style-src 'self'; img-src {imgSrc}; font-src 'self'; connect-src {connectSrc}; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";

        if (path.StartsWith("/staff", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/booked", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/appointment", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/images", StringComparison.OrdinalIgnoreCase))
        {
            headers["X-Robots-Tag"] = "noindex, nofollow";
        }

        await next(context);
    }
}
