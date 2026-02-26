using ConsoleApp1.Data;
using ConsoleApp1.Models;
using Microsoft.EntityFrameworkCore;

namespace ConsoleApp1.Services;

public class RateLimitService(AppDbContext db)
{
    public async Task<bool> IsBlockedAsync(string key, DateTime now, CancellationToken ct)
    {
        var counter = await db.RateLimitCounters.FirstOrDefaultAsync(x => x.Key == key, ct);
        return counter?.BlockedUntil is { } blockedUntil && blockedUntil > now;
    }

    public async Task<bool> CheckAndIncrementAsync(string key, int maxRequests, TimeSpan window, int blockHours, DateTime now, CancellationToken ct)
    {
        var counter = await db.RateLimitCounters.FirstOrDefaultAsync(x => x.Key == key, ct);
        if (counter is null)
        {
            db.RateLimitCounters.Add(new RateLimitCounter { Key = key, Count = 1, WindowStart = now });
            await db.SaveChangesAsync(ct);
            return true;
        }

        if (counter.BlockedUntil is { } blocked && blocked > now)
        {
            return false;
        }

        if (now - counter.WindowStart > window)
        {
            counter.Count = 0;
            counter.WindowStart = now;
        }

        counter.Count++;
        if (counter.Count > maxRequests)
        {
            counter.BlockedUntil = now.AddHours(blockHours);
            await db.SaveChangesAsync(ct);
            return false;
        }

        await db.SaveChangesAsync(ct);
        return true;
    }
}
