using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Travel.Domain.Entities;
namespace Travel.Application;

public record Planner(Guid Id, string? Name)
{
    public string Alias => Convert.ToHexString(SHA256.HashData(Id.ToByteArray()))[..12];
    public string Label => Name ?? "旅伴 " + Alias[..4];
}
public interface IPlanningStore
{
    Task<Planner[]> PeopleAsync(CancellationToken ct);
    Task ChangeAsync(DateOnly date, Func<ItineraryDay, Task<AuditLog?>> change, CancellationToken ct);
}
public record OptionView(Guid Id, Guid Version, PlaceView Place, string Note, string Author, string? AuthorAlias, bool Mine, int Votes, bool Original, string[] Contributors);
public record SlotView(Guid Id, Guid Revision, TimeOnly Start, TimeOnly End, OptionView[] Options, Guid Preview, Guid? FinalId,
    bool Tied, bool CanEdit, Guid? MyVote, Guid VoteVersion, Guid? MyChoice, Guid ChoiceVersion, bool Skip, Guid? PendingVote);
public record PathStop(Guid SlotId, Guid CandidateId, string Source);
public record PlanRoute(string Key, string Label, PathStop[] Stops);
public record Plan(DateOnly Date, string Version, string? Me, SlotView[] Slots, PlanRoute[] Routes, PlaceView? Hotel = null)
{
    public RoutePoint[] Waypoints(PlanRoute route)
    {
        var points = route.Stops.Select(i => {
            var slot = Slots.Single(s => s.Id == i.SlotId);
            return new RoutePoint(slot.Options.Single(o => o.Id == i.CandidateId).Place, slot.Start, slot.End, i.Source);
        }).ToList();
        if (Hotel != null)
        {
            if (points.Count == 0) return [new(Hotel, null, null, "旅館")];
            if (points[0].Place.Id != Hotel.Id) points.Insert(0, new(Hotel, null, null, "旅館出發"));
            if (points[^1].Place.Id != Hotel.Id) points.Add(new(Hotel, null, null, "返回旅館"));
        }
        return points.ToArray();
    }
}
public record RoutePoint(PlaceView Place, TimeOnly? Start, TimeOnly? End, string Source);
public record SlotCommand(string Action, Guid SlotId, Guid? CandidateId = null, Guid? Version = null, Guid? PlaceId = null,
    string? Note = null, string? RequestId = null, bool Skip = false, TimeOnly? Start = null, TimeOnly? End = null, bool Confirm = false);

public class PlanningService(IPlanningStore store, IDays days, IPlaces places, PlaceService views, IAccounts accounts)
{
    public async Task<Plan> ReadAsync(ClaimsPrincipal user, DateOnly date, CancellationToken ct)
    {
        await views.ReadAsync(user);
        var actor = user.Identity?.IsAuthenticated == true ? await accounts.RequireAsync(user) : null;
        var day = (await days.LoadAsync(date, ct)).SingleOrDefault() ?? throw new Fault(404, "沒有該日期");
        var people = (await store.PeopleAsync(ct)).ToDictionary(p => p.Id);
        var items = day.Items.Where(i => i.Place.DeletedAt == null).OrderBy(i => i.SortOrder).ToArray();
        var slots = items.Select(i =>
        {
            var mine = i.Members.SingleOrDefault(m => m.Actor == actor?.Id);
            var votes = i.Members.Where(m => m.Vote != null && people.ContainsKey(m.Actor)).ToLookup(m => m.Vote);
            var options = i.Options.Where(o => o.Place.DeletedAt == null).OrderBy(o => o.Created).ThenBy(o => o.Id)
                .Select(o => new OptionView(o.Id, o.Version, views.Visible(o.Place), o.Note,
                    actor == null ? "" : o.Author is Guid id ? people.GetValueOrDefault(id)?.Label ?? "已停用旅伴" : "共同安排",
                    actor != null && o.Author is Guid author ? people.GetValueOrDefault(author)?.Alias : null,
                    actor != null && o.Author == actor.Id, votes[o.Id].Count(), o.Id == i.Id,
                    actor == null ? [] : o.Contributors.Where(people.ContainsKey).Select(id => people[id].Label).ToArray()))
                .OrderByDescending(o => o.Votes).ToArray();
            var tied = options.Length > 1 && options[0].Votes == options[1].Votes;
            var winner = tied && options.Any(o => o.Original && o.Votes == options[0].Votes) ? i.Id : options[0].Id;
            return new SlotView(i.Id, i.Revision, i.StartTime, i.EndTime, options, i.FinalId ?? winner, i.FinalId,
                tied && options[0].Votes > 0, actor != null && (actor.IsAdmin || actor.Id == i.Creator),
                mine?.Vote, mine?.VoteVersion ?? Guid.Empty, mine?.Choice, mine?.ChoiceVersion ?? Guid.Empty, mine?.Skip ?? false, mine?.PendingVote);
        }).ToArray();
        var routes = new List<PlanRoute> {
            new("preview", "票選路線", slots.Select(s => new PathStop(s.Id, s.Preview, s.FinalId != null ? "定案" :
                s.Options.Length == 1 ? "共同" : s.Tied || s.Options[0].Votes == 0 ? "待決" : "領先")).ToArray()),
            new("final", "已定案", slots.Select(s => new PathStop(s.Id, s.FinalId ?? s.Id, s.FinalId != null ? "定案" : "沿用")).ToArray())
        };
        if (actor != null)
        {
            foreach (var p in people.Values.OrderByDescending(p => p.Id == actor.Id))
            {
                var path = new List<PathStop>();
                foreach (var item in items)
                {
                    var pick = item.Members.SingleOrDefault(m => m.Actor == p.Id);
                    if (pick?.Skip == true) continue;
                    path.Add(new(item.Id, pick?.Choice ?? item.Id, pick?.Choice != null ? "首選" : "沿用"));
                }
                routes.Add(new(p.Alias, p.Id == actor.Id ? "我的路線" : p.Label + "的路線", path.ToArray()));
            }
        }
        return new(date, Convert.ToBase64String(day.RowVersion), actor == null ? null : people.GetValueOrDefault(actor.Id)?.Alias, slots, routes.ToArray(), day.Hotel == null ? null : views.Visible(day.Hotel));
    }

    public async Task SetHotelAsync(ClaimsPrincipal user, DateOnly date, string version, Guid? hotelId, CancellationToken ct)
    {
        var actor = await accounts.RequireAsync(user);
        if (string.IsNullOrEmpty(version)) throw new Fault(428, "請先取得當日版本");
        await store.ChangeAsync(date, async day =>
        {
            if (Convert.ToBase64String(day.RowVersion) != version) throw new Fault(412, "行程已更新，請重新載入再選旅館");
            if (hotelId is Guid id)
            {
                var place = await places.FindAsync(id, false, ct) ?? throw new Fault(404, "找不到旅館");
                if (place.Latitude == null || place.Longitude == null) throw new Fault(400, "請先補上旅館座標");
            }
            var before = day.HotelId;
            if (before == hotelId) return null;
            day.HotelId = hotelId;
            return new AuditLog(Guid.NewGuid(), actor.Id, user.HasClaim(c => c.Type == "sub") ? "MCP" : "Web",
                "set-hotel", "Day", day.Id, JsonSerializer.Serialize(new { HotelId = before }),
                JsonSerializer.Serialize(new { HotelId = hotelId }), DateTimeOffset.UtcNow);
        }, ct);
    }

    public async Task ChangeAsync(ClaimsPrincipal user, DateOnly date, SlotCommand cmd, CancellationToken ct)
    {
        var actor = await accounts.RequireAsync(user, cmd.Action is "finalize" or "reopen");
        if (cmd.Note?.Length > 500) throw new Fault(400, "備註限 500 字");
        await store.ChangeAsync(date, async day =>
        {
            var s = day.Items.SingleOrDefault(i => i.Id == cmd.SlotId && i.Place.DeletedAt == null)
                ?? throw new Fault(404, "找不到時段");
            SlotOption Option() => s.Options.SingleOrDefault(o => o.Id == cmd.CandidateId && o.Place.DeletedAt == null)
                ?? throw new Fault(404, "此時段沒有該提案");
            void Check(Guid version)
            {
                if (cmd.Version != version) throw new Fault(412, "資料已更新，請重新查詢");
            }
            var member = s.Members.SingleOrDefault(m => m.Actor == actor.Id);
            SlotMember Mine()
            {
                if (member == null)
                {
                    member = new() { Actor = actor.Id, SlotId = s.Id };
                    s.Members.Add(member);
                }
                return member;
            }
            var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { date, cmd })));
            if (cmd.Action == "propose")
            {
                if (string.IsNullOrWhiteSpace(cmd.RequestId) || cmd.RequestId.Length > 100) throw new Fault(400, "請提供 request_id");
                if (await places.ReplayAsync(actor.Id, cmd.RequestId, ct) is {} replay)
                {
                    if (replay.ToolName != "propose_slot_option" || replay.PayloadHash != hash) throw new Fault(409, "request_id 已使用");
                    return null;
                }
            }
            if (s.FinalId != null && cmd.Action is not ("reopen" or "choice")) throw new Fault(409, "時段已定案，請先重開");
            var before = JsonSerializer.Serialize(new { s.StartTime, s.EndTime, s.FinalId, Options = s.Options.Select(o => new { o.Id, o.Note }) });
            switch (cmd.Action)
            {
                case "propose":
                    if (cmd.PlaceId is not Guid place || await places.FindAsync(place, false, ct) == null) throw new Fault(404, "找不到景點");
                    var proposal = s.Options.SingleOrDefault(o => o.PlaceId == place);
                    if (proposal == null)
                    {
                        if (s.Options.Count >= 40) throw new Fault(409, "每個時段最多 40 個提案");
                        proposal = new() { SlotId = s.Id, PlaceId = place, Author = actor.Id, Note = cmd.Note?.Trim() ?? "" };
                        s.Options.Add(proposal);
                    }
                    if (proposal.Author != actor.Id && !proposal.Contributors.Contains(actor.Id)) proposal.Contributors.Add(actor.Id);
                    var proposer = Mine();
                    if (!proposer.Proposed && proposer.Choice == null && !proposer.Skip)
                    {
                        proposer.Choice = proposal.Id;
                        proposer.ChoiceVersion = Guid.NewGuid();
                    }
                    proposer.Proposed = true;
                    places.Remember(new(Guid.NewGuid(), actor.Id, cmd.RequestId!, "propose_slot_option", hash, JsonSerializer.Serialize(proposal.Id), DateTimeOffset.UtcNow));
                    break;
                case "vote":
                    var voter = Mine();
                    Check(voter.VoteVersion);
                    voter.Vote = cmd.CandidateId == null ? null : Option().Id;
                    voter.PendingVote = null;
                    voter.VoteVersion = Guid.NewGuid();
                    break;
                case "choice":
                    var picker = Mine();
                    Check(picker.ChoiceVersion);
                    picker.Choice = cmd.Skip || cmd.CandidateId == null ? null : Option().Id;
                    picker.Skip = cmd.Skip;
                    picker.ChoiceVersion = Guid.NewGuid();
                    break;
                case "finalize":
                    Check(s.Revision);
                    s.FinalId = Option().Id;
                    break;
                case "reopen":
                    Check(s.Revision);
                    s.FinalId = null;
                    break;
                case "edit":
                case "withdraw":
                    var o = Option();
                    Check(o.Version);
                    if (o.Author != actor.Id && !actor.IsAdmin) throw new Fault(403, "只能編輯自己的提案");
                    if (cmd.Action == "edit")
                    {
                        o.Note = cmd.Note?.Trim() ?? throw new Fault(400, "請填寫備註");
                        o.Version = Guid.NewGuid();
                        if (o.Id == s.Id) s.Note = o.Note;
                    }
                    else
                    {
                        if (o.Id == s.Id || o.Contributors.Any(id => id != actor.Id) || s.Members.Any(m => m.Actor != actor.Id && (m.Choice == o.Id || m.Vote == o.Id || m.PendingVote == o.Id)))
                            throw new Fault(409, "共同安排或其他人已選用的提案不能撤回");
                        if (member?.Vote == o.Id) { member.Vote = null; member.VoteVersion = Guid.NewGuid(); }
                        if (member?.Choice == o.Id) { member.Choice = null; member.ChoiceVersion = Guid.NewGuid(); }
                        if (member?.PendingVote == o.Id) member.PendingVote = null;
                        s.Options.Remove(o);
                    }
                    break;
                case "time":
                    Check(s.Revision);
                    if (!actor.IsAdmin && s.Creator != actor.Id) throw new Fault(403, "只有時段建立者或管理員可改時間");
                    if (cmd.Start is not TimeOnly start || cmd.End is not TimeOnly end || start >= end) throw new Fault(400, "請檢查時間");
                    if (day.Items.Any(i => i.Id != s.Id && i.StartTime == start && i.EndTime == end)) throw new Fault(409, "已有相同時段");
                    foreach (var m in s.Members.Where(m => m.Vote != null))
                    {
                        if (!cmd.Confirm) throw new Fault(409, "移動時間須確認重新投票");
                        m.PendingVote = m.Vote; m.Vote = null; m.VoteVersion = Guid.NewGuid();
                    }
                    s.StartTime = start; s.EndTime = end;
                    int n = 0;
                    foreach (var item in day.Items.OrderBy(i => i.StartTime).ThenBy(i => i.SortOrder)) item.SortOrder = n++;
                    break;
                default: throw new Fault(400, "不支援此操作");
            }
            s.Revision = Guid.NewGuid();
            var personal = cmd.Action is "vote" or "choice";
            return new AuditLog(Guid.NewGuid(), actor.Id, user.HasClaim(c => c.Type == "sub") ? "MCP" : "Web",
                cmd.Action, "Slot", s.Id, personal ? null : before, personal ? null : JsonSerializer.Serialize(cmd), DateTimeOffset.UtcNow);
        }, ct);
    }
}
