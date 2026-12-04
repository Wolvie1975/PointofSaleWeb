using System.Security.Claims;
using System.Text.Encodings.Web;
using HealingHideaway.Core;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace HealingHideaway.Web.Security;

public sealed class StaffCookieAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    StaffAuthService authService)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "StaffSession";
    public const string CookieName = "hh_staff";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.TryGetValue(CookieName, out string? sessionKey) ||
            string.IsNullOrWhiteSpace(sessionKey))
        {
            return AuthenticateResult.NoResult();
        }

        var session = await authService.ValidateAndSlideAsync(sessionKey, Context.RequestAborted);
        if (session is null)
        {
            return AuthenticateResult.Fail("Invalid or expired staff session.");
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, session.StaffUserId.ToString()),
            new Claim(ClaimTypes.Email, session.Email),
            new Claim(ClaimTypes.Name, session.DisplayName),
            new Claim("hh_session_key", sessionKey),
        };

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);
        return AuthenticateResult.Success(ticket);
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        string returnUrl = Uri.EscapeDataString(Request.Path + Request.QueryString);
        Response.Redirect($"/staff/sign-in?returnUrl={returnUrl}");
        return Task.CompletedTask;
    }
}
