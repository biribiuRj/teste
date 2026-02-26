using ConsoleApp1.Data;
using ConsoleApp1.Middleware;
using ConsoleApp1.Models;
using ConsoleApp1.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<AppOptions>(builder.Configuration.GetSection("App"));
var appOptions = builder.Configuration.GetSection("App").Get<AppOptions>() ?? new AppOptions();
builder.Services.AddSingleton(appOptions);

var connString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? builder.Configuration["APP__DB_CONNECTION"]
    ?? "Data Source=app.db";
var usePostgres = builder.Configuration["APP__USE_POSTGRES"]?.Equals("true", StringComparison.OrdinalIgnoreCase) == true;

builder.Services.AddDbContext<AppDbContext>(o =>
{
    if (usePostgres) o.UseNpgsql(connString);
    else o.UseSqlite(connString);
});

builder.Services
    .AddIdentityCore<ApplicationUser>(options =>
    {
        options.Password.RequiredLength = 10;
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.SignIn.RequireConfirmedAccount = false;
    })
    .AddRoles<IdentityRole>()
    .AddSignInManager()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();
builder.Services.AddAuthorization();
builder.Services.AddHostedService<CleanupWorker>();
builder.Services.AddScoped<FileStorageService>();
builder.Services.AddScoped<RateLimitService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

if (appOptions.StrictSecurity)
{
    app.UseHsts();
}
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", async (HttpContext ctx, UserManager<ApplicationUser> users, AppDbContext db) =>
{
    if (ctx.User.Identity?.IsAuthenticated != true)
    {
        return Results.Redirect("/login");
    }

    var user = await users.GetUserAsync(ctx.User);
    var files = await db.Files.Where(x => x.OwnerUserId == user!.Id && !x.Deleted).OrderByDescending(x => x.CreatedAt).Take(10).ToListAsync();

    var items = string.Join("", files.Select(f => $"<li>{f.OriginalFilename} - {f.DownloadLimit - f.TimesDownloaded} restantes - expira em {f.ExpiresAt:u} - <a href='/download/{f.Hash}'>link</a></li>"));
    return Results.Content($"""
<html class='dark'>
<head><meta name='viewport' content='width=device-width, initial-scale=1'/><script src='/theme.js'></script><link rel='stylesheet' href='/site.css'/></head>
<body><main class='card'><h1>FrankMega Private Share</h1>
<form action='/upload' method='post' enctype='multipart/form-data'>
<input type='file' name='file' required />
<input type='number' name='downloadLimit' value='{appOptions.DefaultDownloadLimit}' min='1' max='100' />
<input type='number' name='ttlHours' value='24' min='1' max='{appOptions.MaxExpiryHours}' />
<button type='submit'>Upload</button></form>
<h2>Uploads recentes</h2><ul>{items}</ul>
<a href='/account'>Minha conta</a> | <a href='/admin/invites'>Admin</a> | <a href='/logout'>Sair</a>
</main></body></html>
""", "text/html");
});

app.MapGet("/setup", async (UserManager<ApplicationUser> users) =>
{
    if (!appOptions.AllowInitialSetup || (await users.Users.AnyAsync())) return Results.NotFound();
    return Results.Content("""
<form method='post' action='/setup'>
<input name='username' placeholder='admin' />
<input name='password' type='password' />
<button>Criar admin inicial</button>
</form>
""", "text/html");
});

app.MapPost("/setup", async ([FromForm] string username, [FromForm] string password, UserManager<ApplicationUser> users) =>
{
    if (!appOptions.AllowInitialSetup || await users.Users.AnyAsync()) return Results.BadRequest("Setup desabilitado");
    var admin = new ApplicationUser { UserName = username, Email = $"{username}@local", IsAdmin = true };
    var result = await users.CreateAsync(admin, password);
    return result.Succeeded ? Results.Redirect("/login") : Results.BadRequest(result.Errors);
});

app.MapGet("/login", () => Results.Content("""
<form method='post' action='/login'>
<input name='username' />
<input name='password' type='password' />
<button>Entrar</button>
</form>
""", "text/html"));

app.MapPost("/login", async ([FromForm] string username, [FromForm] string password, SignInManager<ApplicationUser> signInManager, RateLimitService limiter, HttpContext ctx) =>
{
    var ip = ctx.Request.Headers["CF-Connecting-IP"].FirstOrDefault() ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    if (!await limiter.CheckAndIncrementAsync($"login:{ip}", 5, TimeSpan.FromMinutes(1), 1, DateTime.UtcNow, ctx.RequestAborted))
        return Results.StatusCode(429);

    var result = await signInManager.PasswordSignInAsync(username, password, true, true);
    if (!result.Succeeded) return Results.Unauthorized();
    return Results.Redirect("/");
});

app.MapGet("/logout", async (SignInManager<ApplicationUser> signInManager) =>
{
    await signInManager.SignOutAsync();
    return Results.Redirect("/login");
}).RequireAuthorization();

app.MapPost("/upload", async (HttpContext ctx, IFormFile file, [FromForm] int? downloadLimit, [FromForm] int? ttlHours, AppDbContext db, UserManager<ApplicationUser> users, FileStorageService storage) =>
{
    if (ctx.User.Identity?.IsAuthenticated != true) return Results.Unauthorized();
    if (file.Length > appOptions.MaxUploadMb * 1024L * 1024L) return Results.BadRequest("Arquivo muito grande");
    var hash = FileStorageService.NewHash();
    var (path, sha) = await storage.SaveAsync(file, hash, ctx.RequestAborted);
    var user = await users.GetUserAsync(ctx.User);
    var limit = downloadLimit is > 0 and <= 100 ? downloadLimit.Value : appOptions.DefaultDownloadLimit;
    var ttl = ttlHours is > 0 and <= 24 ? ttlHours.Value : appOptions.MaxExpiryHours;

    db.Files.Add(new FileEntry
    {
        OwnerUserId = user!.Id,
        Hash = hash,
        OriginalFilename = file.FileName,
        Path = path,
        SizeBytes = file.Length,
        ContentType = file.ContentType,
        DownloadLimit = limit,
        ExpiresAt = DateTime.UtcNow.AddHours(ttl),
        Sha256 = sha
    });
    await db.SaveChangesAsync(ctx.RequestAborted);
    return Results.Content($"Link: {appOptions.BaseUrl}/download/{hash}<br/>SHA-256: {sha}", "text/html");
}).RequireAuthorization();

app.MapGet("/download/{hash}", async (string hash, HttpContext ctx, AppDbContext db, RateLimitService limiter) =>
{
    var ip = ctx.Request.Headers["CF-Connecting-IP"].FirstOrDefault() ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    if (!await limiter.CheckAndIncrementAsync($"dl:{ip}:{hash}", 20, TimeSpan.FromMinutes(1), 1, DateTime.UtcNow, ctx.RequestAborted))
        return Results.StatusCode(429);

    var entry = await db.Files.FirstOrDefaultAsync(x => x.Hash == hash && !x.Deleted, ctx.RequestAborted);
    if (entry is null)
    {
        await limiter.CheckAndIncrementAsync($"missing-hash:{ip}", 10, TimeSpan.FromMinutes(5), 1, DateTime.UtcNow, ctx.RequestAborted);
        return Results.NotFound();
    }

    if (entry.ExpiresAt < DateTime.UtcNow || entry.TimesDownloaded >= entry.DownloadLimit)
    {
        return Results.StatusCode(410);
    }

    entry.TimesDownloaded++;
    entry.LastDownloadAt = DateTime.UtcNow;
    await db.SaveChangesAsync(ctx.RequestAborted);

    return Results.File(entry.Path, entry.ContentType, entry.OriginalFilename);
});

app.MapGet("/account", async (HttpContext ctx, UserManager<ApplicationUser> users) =>
{
    if (ctx.User.Identity?.IsAuthenticated != true) return Results.Unauthorized();
    var user = await users.GetUserAsync(ctx.User);
    return Results.Content($"API Key: {user!.ApiKey}<form method='post' action='/account/regenerate-key'><button>Regenerar API key</button></form>", "text/html");
}).RequireAuthorization();

app.MapPost("/account/regenerate-key", async (HttpContext ctx, UserManager<ApplicationUser> users) =>
{
    var user = await users.GetUserAsync(ctx.User);
    user!.ApiKey = Guid.NewGuid().ToString("N");
    await users.UpdateAsync(user);
    return Results.Redirect("/account");
}).RequireAuthorization();

app.MapGet("/admin/invites", async (HttpContext ctx, UserManager<ApplicationUser> users, AppDbContext db) =>
{
    var user = await users.GetUserAsync(ctx.User);
    if (user?.IsAdmin != true) return Results.Forbid();
    var invites = await db.Invites.OrderByDescending(x => x.CreatedAt).Take(50).ToListAsync();
    var list = string.Join("", invites.Select(i => $"<li>{i.Code} exp:{i.ExpiresAt:u} usado:{i.Used}</li>"));
    return Results.Content($"<form method='post' action='/admin/invites'><input name='ttlHours' value='24'/><button>Criar convite</button></form><ul>{list}</ul>", "text/html");
}).RequireAuthorization();

app.MapPost("/admin/invites", async ([FromForm] int ttlHours, HttpContext ctx, UserManager<ApplicationUser> users, AppDbContext db) =>
{
    var user = await users.GetUserAsync(ctx.User);
    if (user?.IsAdmin != true) return Results.Forbid();
    db.Invites.Add(new Invite
    {
        Code = Guid.NewGuid().ToString("N"),
        ExpiresAt = DateTime.UtcNow.AddHours(Math.Clamp(ttlHours, 1, 72)),
        CreatedByAdminId = user.Id
    });
    await db.SaveChangesAsync();
    return Results.Redirect("/admin/invites");
}).RequireAuthorization();

app.MapGet("/invite/accept", ([FromQuery] string code) => Results.Content($"""
<form method='post' action='/invite/accept'>
<input type='hidden' name='code' value='{code}' />
<input name='username' /><input name='password' type='password'/><button>Criar conta</button>
</form>
""", "text/html"));

app.MapPost("/invite/accept", async ([FromForm] string code, [FromForm] string username, [FromForm] string password, AppDbContext db, UserManager<ApplicationUser> users) =>
{
    var invite = await db.Invites.FirstOrDefaultAsync(i => i.Code == code && !i.Used);
    if (invite is null || invite.ExpiresAt < DateTime.UtcNow) return Results.BadRequest("Convite inválido");

    var user = new ApplicationUser { UserName = username, Email = $"{username}@local" };
    var result = await users.CreateAsync(user, password);
    if (!result.Succeeded) return Results.BadRequest(result.Errors);

    invite.Used = true;
    invite.UsedByUserId = user.Id;
    await db.SaveChangesAsync();
    return Results.Redirect("/login");
});

app.MapPost("/api/upload", async (HttpContext ctx, IFormFile file, AppDbContext db, UserManager<ApplicationUser> users, FileStorageService storage) =>
{
    var key = ctx.Request.Headers["X-API-Key"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(key)) return Results.Unauthorized();
    var user = await users.Users.FirstOrDefaultAsync(u => u.ApiKey == key && !u.IsBanned, ctx.RequestAborted);
    if (user is null) return Results.Unauthorized();

    var hash = FileStorageService.NewHash();
    var (path, sha) = await storage.SaveAsync(file, hash, ctx.RequestAborted);
    db.Files.Add(new FileEntry
    {
        OwnerUserId = user.Id,
        Hash = hash,
        OriginalFilename = file.FileName,
        Path = path,
        SizeBytes = file.Length,
        ContentType = file.ContentType,
        DownloadLimit = appOptions.DefaultDownloadLimit,
        ExpiresAt = DateTime.UtcNow.AddHours(appOptions.MaxExpiryHours),
        Sha256 = sha
    });
    await db.SaveChangesAsync(ctx.RequestAborted);
    return Results.Ok(new { hash, sha256 = sha, url = $"{appOptions.BaseUrl}/download/{hash}" });
});

app.MapFallback(async (HttpContext ctx, RateLimitService limiter) =>
{
    var ip = ctx.Request.Headers["CF-Connecting-IP"].FirstOrDefault() ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    await limiter.CheckAndIncrementAsync($"404:{ip}", 25, TimeSpan.FromMinutes(10), 1, DateTime.UtcNow, ctx.RequestAborted);
    ctx.Response.StatusCode = 404;
    await ctx.Response.WriteAsync("Not found");
});

app.UseStaticFiles();
app.Run();
