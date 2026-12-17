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
        var alias = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(creds.id.ToByteArray()))[..12];
        async Task<string[]> Editors() => (await guest.GetFromJsonAsync<JsonElement>("companions"))
            .GetProperty("editors").Deserialize<string[]>()!;
        Assert.DoesNotContain(alias, await Editors());
        const string display = "旅人小安";
        Assert.Equal(401, (int)(await guest.PutAsJsonAsync("auth/display-name", new { displayName = display })).StatusCode);
        Assert.Equal(400, (int)(await member.PutAsJsonAsync("auth/display-name", new { displayName = new string('x', 25) })).StatusCode);
        (await member.PutAsJsonAsync("auth/display-name", new { displayName = " " + display + " " })).EnsureSuccessStatusCode();
        var self = await member.GetFromJsonAsync<JsonElement>("auth/me");
        Assert.Equal(name, self.GetProperty("userName").GetString());
        Assert.Equal(display, self.GetProperty("displayName").GetString());
        var people = (await guest.GetFromJsonAsync<JsonElement>("companions")).GetProperty("people");
        Assert.Equal(display, people.EnumerateArray().Single(p => p.GetProperty("alias").GetString() == alias).GetProperty("displayName").GetString());
        Assert.DoesNotContain(name, people.GetRawText());
        Assert.DoesNotContain(alias, await Editors());
        var a = await Create(admin);
        var b = await Create(admin);
        var date = new DateOnly(2400, 1, 1).AddDays(Random.Shared.Next(90000));
        var url = $"itinerary/{date:yyyy-MM-dd}";
        async Task<Travel.Application.DayView> Read() => (await guest.GetFromJsonAsync<JsonElement>("itinerary"))
            .GetProperty("days").Deserialize<Travel.Application.DayView[]>(JsonSerializerOptions.Web)!.Single(d => d.LocalDate == date);
        var data = new Travel.Application.DayInput("Test", [new(a.Id, new(9, 0), new(10, 0), ""), new(b.Id, new(11, 0), new(12, 0), "")]);
        (await admin.PutAsJsonAsync(url, data)).EnsureSuccessStatusCode();
        var original = await Read();
        member.DefaultRequestHeaders.IfMatch.ParseAdd("\"" + original.Version + "\"");
        data.Items[0] = data.Items[0] with { Note = "Changed" };
        (await member.PutAsJsonAsync(url, data)).EnsureSuccessStatusCode();
        var edited = await Read();
        Assert.Equal(alias, edited.Items[0].Place.Editor);
        Assert.Equal(original.Items[1].Place.Editor, edited.Items[1].Place.Editor);
        Assert.Contains(alias, await Editors());
        Assert.Equal(403, (int)(await member.PostAsJsonAsync("companions/invite", new { userName = name })).StatusCode);
    }
}
