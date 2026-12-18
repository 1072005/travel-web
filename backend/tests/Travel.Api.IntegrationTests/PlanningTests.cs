using Xunit;
using Travel.Application;
using System.Net.Http.Json;
public partial class ApiTests
{
    [Fact]
    public async Task GroupPlanning()
    {
        using var a = await Login();
        var (b, _) = await Member(a);
        using var friend = b;
        var p = await Create(a); var other = await Create(b);
        var date = new DateOnly(3100, 1, 1).AddDays(Random.Shared.Next(80000)).ToString("yyyy-MM-dd");
        var uri = "planning/" + date;
        var body = new DayInput("Day", [new(p.Id, new(9,0), new(10,0), "original")]);
        (await a.PutAsJsonAsync("itinerary/" + date, body)).EnsureSuccessStatusCode();
        async Task<Plan> Send(HttpClient c, SlotCommand cmd)
        {
            var r = await c.PostAsJsonAsync(uri, cmd);
            Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
            return (await r.Content.ReadFromJsonAsync<Plan>())!;
        }
        var initial = (await a.GetFromJsonAsync<Plan>(uri))!;
        var id = initial.Slots[0].Id;
        var cmd = new SlotCommand("propose", id, PlaceId: other.Id, RequestId: Guid.NewGuid().ToString());
        var withOption = await Send(b, cmd);
        Assert.Equal(2, (await Send(b, cmd)).Slots[0].Options.Length);
        var candidate = withOption.Slots[0].Options.Single(o => !o.Original).Id;
        Assert.Equal(candidate, withOption.Slots[0].MyChoice);
        Assert.Null(withOption.Slots[0].MyVote);
        await Task.WhenAll(Send(a, new("vote", id, candidate, Guid.Empty)), Send(b, new("vote", id, id, Guid.Empty)));
        var tied = (await a.GetFromJsonAsync<Plan>(uri))!;
        Assert.True(tied.Slots[0].Tied);
        Assert.Equal(id, tied.Slots[0].Preview);
        Assert.Equal(403, (int)(await b.PostAsJsonAsync(uri, new SlotCommand("finalize", id, id, tied.Slots[0].Revision))).StatusCode);
        var friendPlan = (await b.GetFromJsonAsync<Plan>(uri))!;
        var winner = await Send(b, new("vote", id, candidate, friendPlan.Slots[0].VoteVersion));
        Assert.Equal(2, winner.Slots[0].Options[0].Votes);
        Assert.Equal(candidate, winner.Slots[0].Preview);
        var locked = await Send(a, new("finalize", id, candidate, winner.Slots[0].Revision));
        Assert.Equal(409, (int)(await b.PostAsJsonAsync(uri, new SlotCommand("vote", id, null, winner.Slots[0].VoteVersion))).StatusCode);
        Assert.Equal(candidate, locked.Slots[0].FinalId);
        await Send(a, new("reopen", id, Version: locked.Slots[0].Revision));
        var unvoted = await Send(b, new("vote", id, null, winner.Slots[0].VoteVersion));
        Assert.Null(unvoted.Slots[0].MyVote);
        Assert.Equal(candidate, unvoted.Slots[0].MyChoice);
        Assert.Equal(id, unvoted.Routes.Single(r => r.Key == initial.Me).Stops[0].CandidateId);
        Assert.Equal(candidate, unvoted.Routes.Single(r => r.Key == unvoted.Me).Stops[0].CandidateId);
        var move = new SlotCommand("time", id, Version: unvoted.Slots[0].Revision, Start: new(11,0), End: new(12,0));
        Assert.Equal(409, (int)(await a.PostAsJsonAsync(uri, move)).StatusCode);
        var moved = await Send(a, move with { Confirm = true });
        Assert.Equal(candidate, moved.Slots[0].PendingVote);
        Assert.All(moved.Slots[0].Options, o => Assert.Equal(0, o.Votes));
        var confirmed = await Send(a, new("vote", id, candidate, moved.Slots[0].VoteVersion));
        Assert.Null(confirmed.Slots[0].PendingVote);
        var shared = await Send(a, cmd with { RequestId = Guid.NewGuid().ToString() });
        Assert.Single(shared.Slots[0].Options.Single(o => o.Id == candidate).Contributors);
        var guest = (await Client().GetFromJsonAsync<Plan>(uri))!;
        Assert.Equal(2, guest.Routes.Length);
        Assert.Null(guest.Slots[0].MyVote);
        Assert.All(guest.Slots[0].Options, o => Assert.Empty(o.Author));
    }
}
