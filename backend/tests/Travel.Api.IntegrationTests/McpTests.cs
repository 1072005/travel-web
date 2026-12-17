using Xunit;
using System.Net.Http.Json;
using System.Text.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using System.Text.RegularExpressions;
using Travel.Api.Authentication;
using ModelContextProtocol.Client;
public partial class ApiTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task McpAsync(bool confidential)
    {
        using var admin = await Login();
        var (c, account) = await Member(admin);
        using var session = c;
        Assert.Equal(401, (int)(await c.GetAsync("/mcp")).StatusCode);
        var callback = confidential ? "https://agent.meta.ai/api/hatch/oauth/callback" : "http://localhost:9888/callback";
        var clientId = confidential ? "test-muse" : "test-client";
        var secret = confidential ? WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32)) : null;
        await Remote.RegisterAsync(factory.Services, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { { "Callback", callback }, { "ClientId", clientId } }).Build(), secret);
        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(48));
        var challenge = WebEncoders.Base64UrlEncode(SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(verifier)));
        var fields = new Dictionary<string, string> { { "client_id", clientId }, { "redirect_uri", callback }, { "resource", "https://localhost:7443/mcp" }, { "response_type", "code" }, { "scope", "places.read places.write" }, { "code_challenge", challenge }, { "code_challenge_method", "S256" } };
        const string state = "muse+test/state=1&next=%23";
        fields["state"] = state;
        var metadata = await c.GetFromJsonAsync<JsonElement>("/.well-known/oauth-protected-resource/mcp");
        var discovery = await c.GetFromJsonAsync<JsonElement>("/.well-known/oauth-authorization-server");
        var issuer = discovery.GetProperty("issuer").GetString();
        Assert.Equal(issuer, metadata.GetProperty("authorization_servers")[0].GetString());
        var consentPage = await c.GetAsync(QueryHelpers.AddQueryString("/connect/authorize", fields!));
        var html = await consentPage.EnsureSuccessStatusCode().Content.ReadAsStringAsync();
        Assert.Equal($"default-src 'none'; frame-ancestors 'none'; form-action 'self' {callback}",
            consentPage.Headers.GetValues("Content-Security-Policy").Single());
        var invalid = new Dictionary<string, string>(fields) { ["redirect_uri"] = "https://wrong.example/callback" };
        var rejected = await c.GetAsync(QueryHelpers.AddQueryString("/connect/authorize", invalid!));
        Assert.Equal(400, (int)rejected.StatusCode);
        Assert.Contains("允許", html);
        fields["decision"] = "yes";
        var consent = await c.PostAsync("/connect/authorize", new FormUrlEncodedContent(fields));
        Assert.Equal(confidential ? 200 : 302, (int)consent.StatusCode);
        Uri destination;
        if (confidential)
        {
            var page = await consent.Content.ReadAsStringAsync();
            Assert.Contains("http-equiv=refresh", page);
            Assert.Null(consent.Headers.Location);
            Assert.True(consent.Headers.CacheControl?.NoStore);
            destination = new Uri(System.Net.WebUtility.HtmlDecode(Regex.Match(page, "href='([^']+)'").Groups[1].Value));
            Assert.Equal(callback, destination.GetLeftPart(UriPartial.Path));
        }
        else destination = consent.Headers.Location!;
        var query = QueryHelpers.ParseQuery(destination.Query);
        Assert.Equal(issuer, query["iss"].ToString());
        Assert.Equal(state, query["state"].ToString());
        var code = query["code"].ToString();
        using var client = Client();
        var exchange = new Dictionary<string, string> { { "client_id", clientId }, { "code", code }, { "redirect_uri", callback }, { "grant_type", "authorization_code" }, { "code_verifier", verifier } };
        if (secret != null)
        {
            var missing = await client.PostAsync("/connect/token", new FormUrlEncodedContent(exchange));
            Assert.False(missing.IsSuccessStatusCode);
            exchange["client_secret"] = secret;
        }
        var token = await client.PostAsync("/connect/token", new FormUrlEncodedContent(exchange));
        token.EnsureSuccessStatusCode();
        var access = (await token.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("access_token").GetString();
        client.DefaultRequestHeaders.Authorization = new("Bearer", access);
        await using var mcp = await McpClient.CreateAsync(new HttpClientTransport(new() { Endpoint = new Uri("https://localhost/mcp"), TransportMode = HttpTransportMode.StreamableHttp }, client));
        Assert.Equal(4, (await mcp.ListToolsAsync()).Count);
        var key = Guid.NewGuid().ToString();
        async Task<JsonElement> Call(string name, Dictionary<string, object?> args)
        {
            var result = await mcp.CallToolAsync(name, args);
            Assert.NotNull(result.StructuredContent);
            return result.StructuredContent.Value;
        }
        var args = new Dictionary<string, object?> { { "request_id", key }, { "name", "大阪" }, { "category", "景點" } };
        var first = await Call("create_place", args);
        var p = first.GetProperty("places")[0];
        var id = p.GetProperty("id").GetString();
        Assert.Equal(id, (await Call("create_place", args)).GetProperty("places")[0].GetProperty("id").GetString());
        args["name"] = "不同";
        Assert.Equal(409, (await Call("create_place", args)).GetProperty("code").GetInt32());
        var edit = new Dictionary<string, object?> { { "place_id", id }, { "expected_version", p.GetProperty("version").GetString() }, { "changes", new { name = "大阪公園" } } };
        Assert.Equal(200, (await Call("update_place", edit)).GetProperty("code").GetInt32());
        Assert.Equal(412, (await Call("update_place", edit)).GetProperty("code").GetInt32());
        Assert.Equal("大阪公園", (await Body(await c.GetAsync("places/" + id))).Data.Name);
        Assert.Equal(200, (await Call("list_places", new())).GetProperty("code").GetInt32());
        var logs = await admin.GetFromJsonAsync<JsonElement>("admin/audit-logs");
        Assert.Contains(logs.EnumerateArray(), l => l.GetProperty("source").GetString() == "MCP" && l.GetProperty("actorId").GetGuid() == account && l.GetProperty("entityId").GetString() == id);
        var web = await Body(await c.GetAsync("places/" + id)); Match(c, web);
        await Body(await c.PatchAsJsonAsync("places/" + id, new { name = "更新後" }));
        var viewed = await Call("get_place", new() { { "place_id", id } });
        Assert.Equal("更新後", viewed.GetProperty("places")[0].GetProperty("data").GetProperty("name").GetString());
        (await admin.PatchAsJsonAsync("admin/users/" + account, new { isActive = false })).EnsureSuccessStatusCode();
        Assert.Equal(401, (int)(await client.PostAsJsonAsync("/mcp", new { })).StatusCode);
    }
}
