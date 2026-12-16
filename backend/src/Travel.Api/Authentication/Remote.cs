using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;
using Travel.Infrastructure.Persistence;
using Travel.Api.Mcp.Tools;
using System.Security.Cryptography.X509Certificates;
using ModelContextProtocol.AspNetCore;
namespace Travel.Api.Authentication;

public static class Remote
{
    public static void AddRemote(this IServiceCollection services, IConfiguration config, string issuer, bool dev)
    {
        services.AddHttpContextAccessor();
        services.AddOpenIddict().AddCore(o => o.UseEntityFrameworkCore().UseDbContext<TravelDbContext>())
        .AddServer(o =>
        {
            o.SetIssuer(new Uri(issuer));
            o.SetAuthorizationEndpointUris("/connect/authorize").SetTokenEndpointUris("/connect/token");
            o.AllowAuthorizationCodeFlow().RequireProofKeyForCodeExchange();
            o.RegisterResources(issuer + "/mcp"); o.RegisterScopes("places.read", "places.write");
            if (dev) o.AddEphemeralEncryptionKey().AddEphemeralSigningKey();
            else if (config["Certificates"] is string path)
            {
                X509Certificate2 Load(string key) => X509CertificateLoader.LoadPkcs12FromFile(Path.Combine(path, key + ".pfx"), config["CertificatePassword"]);
                o.AddEncryptionCertificate(Load("encryption")).AddSigningCertificate(Load("signing"));
            }
            else throw new InvalidOperationException("Certificates required");
            o.UseAspNetCore().EnableAuthorizationEndpointPassthrough().EnableTokenEndpointPassthrough();
        }).AddValidation(o => { o.UseLocalServer(); o.AddAudiences(issuer + "/mcp"); o.EnableTokenEntryValidation(); o.UseAspNetCore(); });
        services.AddMcpServer().WithHttpTransport(o => o.SessionMode = HttpServerSessionMode.Stateless).WithTools<PlaceTools>();
    }
    public static async Task RegisterAsync(IServiceProvider provider, IConfiguration config)
    {
        using var scope = provider.CreateScope();
        var apps = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = config["ClientId"] ?? "travel-client",
            ClientType = ClientTypes.Public,
            ConsentType = ConsentTypes.Explicit,
            RedirectUris = { new Uri(config["Callback"] ?? throw new Exception("Callback required")) },
            Permissions = { Permissions.Prefixes.Resource + (config["Issuer"] ?? "https://localhost:7443").TrimEnd('/') + "/mcp", Permissions.Endpoints.Authorization, Permissions.Endpoints.Token, Permissions.GrantTypes.AuthorizationCode, Permissions.ResponseTypes.Code, Permissions.Prefixes.Scope + "places.read", Permissions.Prefixes.Scope + "places.write" }
        };
        if (await apps.FindByClientIdAsync(descriptor.ClientId) is { } old) await apps.UpdateAsync(old, descriptor); else await apps.CreateAsync(descriptor);
    }
}
