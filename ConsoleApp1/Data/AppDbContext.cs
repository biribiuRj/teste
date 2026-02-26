using ConsoleApp1.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ConsoleApp1.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Invite> Invites => Set<Invite>();
    public DbSet<FileEntry> Files => Set<FileEntry>();
    public DbSet<SecurityEvent> SecurityEvents => Set<SecurityEvent>();
    public DbSet<RateLimitCounter> RateLimitCounters => Set<RateLimitCounter>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<FileEntry>().HasIndex(x => x.Hash).IsUnique();
        builder.Entity<Invite>().HasIndex(x => x.Code).IsUnique();
        builder.Entity<RateLimitCounter>().HasIndex(x => x.Key).IsUnique();
    }
}
