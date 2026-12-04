using ClinicReservationSystem.Data;
using ClinicReservationSystem.Models;
using ClinicReservationSystem.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.HttpOverrides;
using System.Net;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Refuse to start an accidentally public Development deployment or an unconfigured production instance.
if (!builder.Environment.IsDevelopment())
{
    var baseUrl = builder.Configuration["PublicBaseUrl"];
    var allowedHosts = builder.Configuration["AllowedHosts"];
    if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var publicUri) || publicUri.Scheme != "https")
        throw new InvalidOperationException("公開環境ではPublicBaseUrlにhttps://で始まる公開URLを設定してください。");
    if (string.IsNullOrWhiteSpace(allowedHosts) || allowedHosts.Contains('*'))
        throw new InvalidOperationException("公開環境ではAllowedHostsを公開先のホスト名に限定してください。");
    if (string.IsNullOrWhiteSpace(builder.Configuration["DataProtection:KeysDirectory"]))
        throw new InvalidOperationException("公開環境では永続化されたDataProtection:KeysDirectoryが必要です。");
}

var keyDirectory = builder.Configuration["DataProtection:KeysDirectory"];
if (!string.IsNullOrWhiteSpace(keyDirectory))
{
    Directory.CreateDirectory(keyDirectory);
    builder.Services.AddDataProtection().SetApplicationName("ClinicReservationSystem")
        .PersistKeysToFileSystem(new DirectoryInfo(keyDirectory));
    // Use encrypted and persistent volume or an external key store in production.
}

var trustedProxy = builder.Configuration["ReverseProxy:KnownProxy"];
if (!string.IsNullOrWhiteSpace(trustedProxy))
{
    if (!IPAddress.TryParse(trustedProxy, out var proxyIp))
        throw new InvalidOperationException("ReverseProxy:KnownProxy は信頼できるプロキシのIPアドレスで指定してください。");
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownProxies.Add(proxyIp);
    });
}

builder.Services.AddControllersWithViews();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Denied";
        options.Cookie.Name = ".ClinicReservation.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromHours(4);
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = async context =>
        {
            var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var stamp = context.Principal?.FindFirstValue("session_stamp");
            var role = context.Principal?.FindFirstValue(ClaimTypes.Role);
            if (!int.TryParse(id, out var userId) || string.IsNullOrWhiteSpace(stamp))
            { context.RejectPrincipal(); await context.HttpContext.SignOutAsync(); return; }
            var db = context.HttpContext.RequestServices.GetRequiredService<ClinicDbContext>();
            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.AppUserId == userId);
            if (user is null || user.IsDisabled || user.IsDeleted || user.SecurityStamp != stamp || user.Role != role ||
                (!context.HttpContext.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment() && user.Username == "staff"))
            { context.RejectPrincipal(); await context.HttpContext.SignOutAsync(); }
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, ct) =>
    {
        var response = context.HttpContext.Response;
        response.StatusCode = StatusCodes.Status429TooManyRequests;
        response.ContentType = "text/html; charset=utf-8";
        await response.WriteAsync("""
            <!doctype html><html lang="ja"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>操作回数の制限</title></head>
            <body style="font-family:sans-serif;max-width:600px;margin:4rem auto;padding:1rem">
            <h1>操作回数の制限</h1><p>短時間に操作が集中しました。時間をおいてから再度お試しください。</p>
            <p><a href="/Account/Login">ログイン画面へ戻る</a></p></body></html>
            """, ct);
    };
    // The load balancer must be configured as a trusted proxy before using forwarded client IP.
    options.AddPolicy("login", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {PermitLimit = builder.Environment.IsDevelopment() ? 100 : 10, Window = TimeSpan.FromMinutes(5), QueueLimit = 0}));
    options.AddPolicy("registration", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {PermitLimit = builder.Environment.IsDevelopment() ? 500 : 5, Window = TimeSpan.FromHours(1), QueueLimit = 0}));
    options.AddPolicy("recovery", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {PermitLimit = builder.Environment.IsDevelopment() ? 50 : 3, Window = TimeSpan.FromMinutes(15), QueueLimit = 0}));
});

var connection = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connection))
    throw new InvalidOperationException("ConnectionStrings:DefaultConnection が未設定です。User Secrets または環境変数を確認してください。");
builder.Services.AddDbContext<ClinicDbContext>(options => options.UseNpgsql(connection));
builder.Services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
builder.Services.AddScoped<IRecoveryEmailService, RecoveryEmailService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<ReservationService>();
builder.Services.AddScoped<ChangeRequestService>();
builder.Services.AddScoped<WaitTimeService>();

var app = builder.Build();
if (!string.IsNullOrWhiteSpace(trustedProxy)) app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    // The reverse proxy must terminate HTTPS and forward the original scheme correctly.
    app.UseHttpsRedirection();
}
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Cache-Control"] = "no-store";
    await next();
});
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("default", "{controller=Account}/{action=Login}/{id?}");

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ClinicDbContext>();
    // Do not change the user's database on app startup. Existing v4 database can be reused.
    // Run migrations manually only after a database backup and reviewing the migration.
    if (app.Environment.IsDevelopment())
    {
        var pending = await db.Database.GetPendingMigrationsAsync();
        if (pending.Any())
            throw new InvalidOperationException(
                "未適用のMigrationがあります: " + string.Join(", ", pending) +
                "。データベースをバックアップしてから、内容を確認して適用してください。");
    }
    await DbInitializer.InitializeAsync(db, app.Configuration,
        scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>(), app.Environment,
        app.Logger);
}
await app.RunAsync();
