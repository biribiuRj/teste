using ConsoleApp1.Data;
using Microsoft.EntityFrameworkCore;

namespace ConsoleApp1.Services;

public class CleanupWorker(IServiceScopeFactory scopeFactory, ILogger<CleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var storage = scope.ServiceProvider.GetRequiredService<FileStorageService>();

                var now = DateTime.UtcNow;
                var expired = await db.Files.Where(f => !f.Deleted && (f.ExpiresAt < now || f.TimesDownloaded >= f.DownloadLimit)).ToListAsync(stoppingToken);
                foreach (var file in expired)
                {
                    storage.DeleteIfExists(file.Path);
                    file.Deleted = true;
                }

                await db.SaveChangesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Cleanup worker failed");
            }

            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
    }
}
