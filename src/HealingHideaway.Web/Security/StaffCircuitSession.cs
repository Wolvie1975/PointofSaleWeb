using HealingHideaway.Core;
using Microsoft.AspNetCore.Components.Authorization;

namespace HealingHideaway.Web.Security;

public sealed class StaffCircuitSession(
    AuthenticationStateProvider authStateProvider,
    StaffAuthService authService)
{
    public async Task<StaffSessionInfo?> RequireValidSessionAsync(CancellationToken ct = default)
    {
        var state = await authStateProvider.GetAuthenticationStateAsync();
        string? sessionKey = state.User.FindFirst("hh_session_key")?.Value;
        if (string.IsNullOrWhiteSpace(sessionKey))
        {
            return null;
        }

        return await authService.ValidateAndSlideAsync(sessionKey, ct);
    }
}
