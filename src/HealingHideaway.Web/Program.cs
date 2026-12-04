using HealingHideaway.Core;
using HealingHideaway.Data.Entities;
using HealingHideaway.Web.Components;
using HealingHideaway.Web.Endpoints;
using HealingHideaway.Web.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

string? connectionString =
    builder.Configuration.GetConnectionString("Default")
    ?? Environment.GetEnvironmentVariable("HH_WEB_CONNECTION")
    ?? Environment.GetEnvironmentVariable("HH_WEB_DEV_CONNECTION")
    ?? (builder.Environment.IsDevelopment() ? ReadEnvFileValue("HH_WEB_DEV_CONNECTION") : null);

if (!string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddDbContextFactory<HhDbContext>(options =>
        options.UseSqlServer(connectionString));
}

builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<MenuService>();
builder.Services.AddScoped<SiteContentService>();
builder.Services.AddScoped<AvailabilityService>();
builder.Services.AddScoped<INotifier, ConsoleNotifier>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<StaffAuthService>();
builder.Services.AddScoped<StaffScheduleService>();
builder.Services.AddScoped<StaffClientService>();
builder.Services.AddScoped<StaffPaymentService>();
builder.Services.AddScoped<SiteAdminService>();
builder.Services.AddScoped<ImageService>();
builder.Services.AddScoped<StaffCircuitSession>();

builder.Services.AddAuthentication(StaffCookieAuthHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, StaffCookieAuthHandler>(StaffCookieAuthHandler.SchemeName, _ => { });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddHostedService<StaffSessionPurgeService>();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseStatusCodePages(async statusCodeContext =>
{
    var http = statusCodeContext.HttpContext;
    if (http.Response.StatusCode == StatusCodes.Status404NotFound &&
        !http.Response.HasStarted &&
        (http.Request.Path.StartsWithSegments("/appointment") ||
         http.Request.Path.StartsWithSegments("/booked")))
    {
        http.Response.ContentType = "text/html; charset=utf-8";
        await http.Response.WriteAsync(
            """<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1.0"><meta name="robots" content="noindex, nofollow"><title>This link has expired · Healing Hideaway</title><link rel="stylesheet" href="/app.css"></head><body><main class="hh-narrow" style="padding-top:4rem;padding-bottom:4rem;text-align:center;display:flex;flex-direction:column;align-items:center;gap:1.1rem"><h1 style="font-size:2.2rem">This link has expired</h1><p style="color:var(--muted)">This appointment link is no longer active or couldn’t be found.</p><a href="/" class="wbtn p">Back to home</a></main></body></html>""");
    }
});
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapPublicEndpoints();
app.MapStaffAuthEndpoints();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

static string? ReadEnvFileValue(string key)
{
    var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
    while (dir is not null)
    {
        var envPath = Path.Combine(dir.FullName, ".env");
        if (File.Exists(envPath))
        {
            foreach (var rawLine in File.ReadAllLines(envPath))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith('#'))
                    continue;

                int eq = line.IndexOf('=');
                if (eq <= 0)
                    continue;

                if (!string.Equals(line[..eq].Trim(), key, StringComparison.Ordinal))
                    continue;

                var val = line[(eq + 1)..].Trim();
                if (val.Length >= 2 &&
                    ((val[0] == '"' && val[^1] == '"') || (val[0] == '\'' && val[^1] == '\'')))
                {
                    val = val[1..^1];
                }
                return val;
            }
            return null;
        }
        dir = dir.Parent;
    }
    return null;
}

public partial class Program;
