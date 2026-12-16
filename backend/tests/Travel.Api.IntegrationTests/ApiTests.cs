using Microsoft.AspNetCore.Mvc.Testing;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
public partial class ApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    readonly WebApplicationFactory<Program> factory;
    readonly string password = Environment.GetEnvironmentVariable("BootstrapPassword") ?? throw new Exception("Set BootstrapPassword for disposable SQL Server");
    public ApiTests(WebApplicationFactory<Program> factory) { this.factory = factory; }
    HttpClient Client() => factory.CreateClient(new() { BaseAddress = new("https://localhost/api/v1/"), AllowAutoRedirect = false });
    static async Task Csrf(HttpClient c)
    {
        c.DefaultRequestHeaders.Remove("X-CSRF");
        c.DefaultRequestHeaders.Add("X-CSRF", (await c.GetFromJsonAsync<JsonElement>("auth/csrf")).GetProperty("token").GetString());
    }
    async Task<HttpClient> Login(string userName = "admin")
    {
        var c = Client(); await Csrf(c);
        (await c.PostAsJsonAsync("auth/login", new { userName, password })).EnsureSuccessStatusCode(); await Csrf(c); return c;
    }
    [Fact]
    public async Task AccessAsync()
    {
        using var admin = await Login();
        string userName = "test" + Guid.NewGuid().ToString("N");
        var response = await admin.PostAsJsonAsync("admin/users", new { userName, password });
        var id = (await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var client = await Login(userName);
        Assert.Equal(403, (int)(await client.GetAsync("admin/users")).StatusCode);
        (await client.PostAsJsonAsync("auth/change-password", new { oldPassword = password, password = password + "!" })).EnsureSuccessStatusCode();
        await Csrf(client);
        (await admin.PatchAsJsonAsync("admin/users/" + id, new { isActive = false })).EnsureSuccessStatusCode();
        Assert.Equal(204, (int)(await client.GetAsync("auth/me")).StatusCode);
        Assert.Equal(400, (int)(await Client().PostAsJsonAsync("auth/logout", new { })).StatusCode);
    }
}
