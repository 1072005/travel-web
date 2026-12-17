using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
public partial class ApiTests
{
    [Fact]
    public async Task OneTimeInvitationAsync()
    {
        using var admin = await Login(); using var guest = Client(); await Csrf(guest);
        var name = "invite" + Guid.NewGuid().ToString("N");
        Assert.Equal(401, (int)(await guest.PostAsJsonAsync("companions/invite", new { userName = name })).StatusCode);
        var invite = await (await admin.PostAsJsonAsync("companions/invite", new { userName = name })).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>();
        var creds = new { id = invite.GetProperty("id").GetGuid(), token = invite.GetProperty("token").GetString(), password };
        (await guest.PostAsJsonAsync("companions/join", creds)).EnsureSuccessStatusCode();
        Assert.Equal(400, (int)(await guest.PostAsJsonAsync("companions/join", creds)).StatusCode);
        using var member = await Login(name);
        Assert.Equal(403, (int)(await member.PostAsJsonAsync("companions/invite", new { userName = name })).StatusCode);
    }
}
