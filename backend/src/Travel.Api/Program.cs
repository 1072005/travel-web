using Microsoft.AspNetCore.DataProtection;
using Travel.Api.Authentication;
using Microsoft.AspNetCore.Authentication;
using OpenIddict.Validation.AspNetCore;
using OpenIddict.Abstractions;
using Microsoft.EntityFrameworkCore;
using Travel.Infrastructure.Persistence;
using Travel.Infrastructure.Identity;
using Travel.Application;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;
var config = builder.Configuration;
services.AddDbContext<TravelDbContext>(o => { o.UseSqlServer(config.GetConnectionString("Travel")); o.UseOpenIddict(); });
services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(o => { o.Password.RequiredLength = 10; o.Lockout.MaxFailedAccessAttempts = 5; }).AddEntityFrameworkStores<TravelDbContext>().AddDefaultTokenProviders();
services.ConfigureApplicationCookie(o =>
{
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
    o.Events.OnValidatePrincipal = async c =>
    {
        var manager = c.HttpContext.RequestServices.GetRequiredService<SignInManager<ApplicationUser>>();
        if (await manager.ValidateSecurityStampAsync(c.Principal) is not { IsActive: true }) c.RejectPrincipal();
    };
});
services.AddScoped<IAccounts, Accounts>();
services.AddAntiforgery(o => { o.HeaderName = "X-CSRF"; o.Cookie.SecurePolicy = CookieSecurePolicy.Always; });
services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
services.AddProblemDetails(); services.AddOpenApi();
services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(c => HttpMethods.IsGet(c.Request.Method) ? RateLimitPartition.GetNoLimiter("read") : RateLimitPartition.GetFixedWindowLimiter((c.Connection.RemoteIpAddress?.ToString() ?? "local") + c.Request.Path.StartsWithSegments("/api/v1/auth/login"), _ => new FixedWindowRateLimiterOptions { PermitLimit = c.Request.Path.StartsWithSegments("/api/v1/auth/login") ? 25 : 180, Window = TimeSpan.FromMinutes(1) }));
});
services.AddScoped<IDays, Days>();
services.AddScoped<IPlanningStore, Days>();
services.AddScoped<PlanningService>();
services.AddHttpClient<Travel.Api.RouteEstimates>(client => {
    client.BaseAddress = new Uri("https://router.project-osrm.org/");
    client.Timeout = TimeSpan.FromSeconds(6);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("TravelPlanner/1.0");
}).RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
services.AddScoped<ItineraryService>();
services.AddScoped<IPlaces, Places>(); services.AddScoped<PlaceService>(); services.AddScoped<PlaceValidator>();
services.AddSingleton(new Access(config.GetValue<bool>("Private"), config.GetValue<DateTimeOffset>("DemoDataThrough")));
var root = config["Images"] ?? Path.Combine(builder.Environment.ContentRootPath, "uploads");
services.AddSingleton<IImageStorage>(new Travel.Infrastructure.Storage.LocalImageStorage(root));
services.AddScoped<PlaceImageService>();
services.AddScoped<McpImageService>();
services.AddHttpClient<ICommonsImages, Travel.Infrastructure.Storage.CommonsImages>(client =>
    client.DefaultRequestHeaders.UserAgent.ParseAdd("TravelWeb/1.0 (https://github.com/1072005/travel-web)"))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
var issuer = (config["Issuer"] ?? "https://localhost:7443").TrimEnd('/');
services.AddRemote(config, issuer, builder.Environment.IsDevelopment());
if (config.GetValue<bool>("Proxy"))
{
    services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo("/keys"));
    services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
        o.KnownIPNetworks.Clear(); o.KnownProxies.Clear(); o.ForwardLimit = 1;
    });
}
var app = builder.Build();
if (config.GetValue<bool>("Proxy")) app.UseForwardedHeaders();
if (args.Contains("--migrate"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<TravelDbContext>().Database.MigrateAsync();
    return;
}
if (args.Contains("--clean-images"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<TravelDbContext>();
    if (Directory.Exists(root)) foreach (var file in Directory.EnumerateFiles(root, "*.webp"))
    {
        if (File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddDays(-1) && !await db.Users.AnyAsync(u => u.AvatarKey == Path.GetFileName(file)) && !await db.PlaceImages.AnyAsync(i => i.StorageKey == Path.GetFileName(file))) File.Delete(file);
    }
    return;
}
if (config["BootstrapPassword"] is string password && password.Length > 0)
{
    using var scope = app.Services.CreateScope();
    var accounts = scope.ServiceProvider.GetRequiredService<IAccounts>();
    await accounts.InitializeAsync(password);
}
if (args.Contains("--register-client"))
{
    string? secret = null;
    if (args.Contains("--secret-stdin"))
    {
        if (!Console.IsInputRedirected || Console.ReadLine() is not { Length: >= 32 } input || string.IsNullOrWhiteSpace(input))
            throw new InvalidOperationException("Pipe a random client secret (at least 32 characters) via stdin.");
        secret = input;
    }
    await Remote.RegisterAsync(app.Services, config, secret); return;
}
app.UseExceptionHandler(); app.Use(async (ctx, next) => { try { await next(); } catch (Fault f) { await Results.Problem(statusCode: f.Code, detail: f.Message).ExecuteAsync(ctx); } }); app.UseStatusCodePages();
app.UseRateLimiter(); app.UseAuthentication(); app.UseAuthorization();
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/mcp"))
    {
        var auth = await ctx.AuthenticateAsync(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
        if (!auth.Succeeded || auth.Principal == null)
        {
            ctx.Response.Headers.WWWAuthenticate = $"Bearer resource_metadata=\"{issuer}/.well-known/oauth-protected-resource/mcp\"";
            ctx.Response.StatusCode = 401; return;
        }
        ctx.User = auth.Principal;
        await ctx.RequestServices.GetRequiredService<IAccounts>().RequireAsync(ctx.User);
    }
    await next();
});
if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.MapControllers();
app.MapGet("/health", async (TravelDbContext db) => await db.Database.CanConnectAsync() ? Results.Ok() : Results.StatusCode(503));
app.MapMcp("/mcp");
foreach (var path in new[] { "/.well-known/oauth-protected-resource", "/.well-known/oauth-protected-resource/mcp" })
    app.MapGet(path, () => new { resource = issuer + "/mcp", authorization_servers = new[] { new Uri(issuer).AbsoluteUri }, scopes_supported = new[] { "places.read", "places.write", "itinerary.write", "itinerary.vote", "itinerary.manage" } });
app.Run();
public partial class Program { }
