using HealingHideaway.Data;
using HealingHideaway.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace HealingHideaway.Web.Security;

public sealed class StaffSessionPurgeService(
    IServiceProvider services,
    ILogger<StaffSessionPurgeService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = services.CreateScope();
                var dbFactory = scope.ServiceProvider.GetService<IDbContextFactory<HhDbContext>>();
                if (dbFactory is null) continue;

                await using var db = await dbFactory.CreateDbContextAsync(stoppingToken);
                await db.PurgeExpiredAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Error purging expired sessions and tokens");
            }
        }
    }
}
