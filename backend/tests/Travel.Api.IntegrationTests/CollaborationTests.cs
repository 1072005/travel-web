using System.Net.Http.Json;
using Travel.Application;
using Xunit;
public partial class ApiTests
{
    async Task<(HttpClient Client, Guid Id)> Member(HttpClient admin)
    {
        var userName = "member" + Guid.NewGuid().ToString("N");
        var response = await admin.PostAsJsonAsync("admin/users", new { userName, password });
        var id = (await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<Actor>())!.Id;
        var c = await Login(userName);
        Assert.Equal(403, (int)(await c.PostAsJsonAsync("places", new { })).StatusCode);
        (await c.PostAsJsonAsync("auth/change-password", new { oldPassword = password, password = password + "!" })).EnsureSuccessStatusCode();
        await Csrf(c); return (c, id);
    }
    [Fact]
    public async Task ConcurrentWritersAsync()
    {
        using var admin = await Login();
        using var a = (await Member(admin)).Client;
        using var b = (await Member(admin)).Client;
        var p = await Create(a);
        var path = "places/" + p.Id;
        Match(a, p); Match(b, p);
        var results = await Task.WhenAll(a.PatchAsJsonAsync(path, new { name = "A" }), b.PatchAsJsonAsync(path, new { name = "B" }));
        Assert.Single(results, r => r.IsSuccessStatusCode);
        Assert.Single(results, r => (int)r.StatusCode == 412);
        Match(b, await Body(await a.GetAsync(path)));
        Assert.Equal("共同編輯", (await Body(await b.PatchAsJsonAsync(path, new { name = "共同編輯" }))).Data.Name);
    }
}
