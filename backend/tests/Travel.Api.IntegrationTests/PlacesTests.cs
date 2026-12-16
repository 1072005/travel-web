using Travel.Application;
using Xunit;
using System.Net.Http.Json;
public partial class ApiTests
{
    static async Task<PlaceView> Body(HttpResponseMessage response) => (await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<PlaceView>())!;
    static void Match(HttpClient c, PlaceView p) { c.DefaultRequestHeaders.IfMatch.Clear(); c.DefaultRequestHeaders.IfMatch.ParseAdd("\"" + p.Version + "\""); }
    static async Task<PlaceView> Create(HttpClient c) => await Body(await c.PostAsJsonAsync("places", new { name = "大阪城", category = "景點" }));
    [Fact]
    public async Task VersionAsync()
    {
        using var c = await Login(); using var guest = Client(); await Csrf(guest);
        Assert.Equal(401, (int)(await guest.PostAsJsonAsync("places", new { })).StatusCode);
        var p = await Create(c); var url = "places/" + p.Id;
        Assert.Equal(428, (int)(await c.DeleteAsync(url)).StatusCode);
        Match(c, p);
        var updated = await Body(await c.PatchAsJsonAsync(url, new { name = "天守閣" }));
        Assert.Equal(412, (int)(await c.DeleteAsync(url)).StatusCode);
        Match(c, updated); var deleted = await Body(await c.DeleteAsync(url));
        Assert.Equal(404, (int)(await guest.GetAsync(url)).StatusCode);
        Match(c, deleted); await Body(await c.PostAsync("admin/" + url + "/restore", null));
        Assert.Equal("天守閣", (await Body(await guest.GetAsync(url))).Data.Name);
    }
}
