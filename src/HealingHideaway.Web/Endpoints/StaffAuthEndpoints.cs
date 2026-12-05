using HealingHideaway.Core;
using HealingHideaway.Web.Security;
using Microsoft.AspNetCore.Mvc;

namespace HealingHideaway.Web.Endpoints;

public static class StaffAuthEndpoints
{
    public static void MapStaffAuthEndpoints(this WebApplication app)
    {
        app.MapPost("/staff/sign-in", async (
            HttpContext httpContext,
            [FromForm] string email,
            [FromForm] string password,
            [FromForm] string? returnUrl,
            StaffAuthService authService,
            IWebHostEnvironment env,
            CancellationToken ct) =>
        {
            string clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var result = await authService.SignInAsync(email ?? "", password ?? "", clientIp, ct);

            if (!result.Succeeded || result.SessionKey is null)
            {
                string err = Uri.EscapeDataString(result.ErrorMessage ?? "That email and password don't match.");
                string ret = string.IsNullOrWhiteSpace(returnUrl) ? "" : $"&returnUrl={Uri.EscapeDataString(returnUrl)}";
                return Results.Redirect($"/staff/sign-in?error={err}{ret}");
            }

            httpContext.Response.Cookies.Append(
                StaffCookieAuthHandler.CookieName,
                result.SessionKey,
                new CookieOptions
                {
                    HttpOnly = true,
                    Secure = !env.IsDevelopment(),
                    SameSite = SameSiteMode.Strict,
                    Path = "/",
                    IsEssential = true,
                });

            string target = !string.IsNullOrWhiteSpace(returnUrl) && Uri.IsWellFormedUriString(returnUrl, UriKind.Relative) && returnUrl.StartsWith("/staff", StringComparison.OrdinalIgnoreCase)
                ? returnUrl
                : "/staff";

            return Results.Redirect(target);
        });

        if (app.Environment.IsDevelopment())
        {
            app.MapPost("/staff/dev-sign-in", async (
                HttpContext httpContext,
                [FromForm] string? returnUrl,
                StaffAuthService authService,
                CancellationToken ct) =>
            {
                var result = await authService.SignInDevAsync(ct);
                if (!result.Succeeded || result.SessionKey is null)
                {
                    return Results.Redirect("/staff/sign-in");
                }

                httpContext.Response.Cookies.Append(
                    StaffCookieAuthHandler.CookieName,
                    result.SessionKey,
                    new CookieOptions
                    {
                        HttpOnly = true,
                        Secure = false,
                        SameSite = SameSiteMode.Strict,
                        Path = "/",
                        IsEssential = true,
                    });

                string target = !string.IsNullOrWhiteSpace(returnUrl) && Uri.IsWellFormedUriString(returnUrl, UriKind.Relative) && returnUrl.StartsWith("/staff", StringComparison.OrdinalIgnoreCase)
                    ? returnUrl
                    : "/staff";

                return Results.Redirect(target);
            });
        }

        app.MapPost("/staff/sign-out", async (
            HttpContext httpContext,
            StaffAuthService authService,
            CancellationToken ct) =>
        {
            if (httpContext.Request.Cookies.TryGetValue(StaffCookieAuthHandler.CookieName, out string? key) &&
                !string.IsNullOrWhiteSpace(key))
            {
                await authService.RevokeAsync(key, ct);
            }

            httpContext.Response.Cookies.Delete(StaffCookieAuthHandler.CookieName, new CookieOptions { Path = "/" });
            return Results.Redirect("/staff/sign-in");
        });
    }
}
