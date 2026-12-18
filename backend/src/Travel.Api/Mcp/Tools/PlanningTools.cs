using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol.Server;
using OpenIddict.Abstractions;
using Travel.Application;
namespace Travel.Api.Mcp.Tools;

public record PlanningResult(int Code, object? Data, string? Error = null);
[McpServerToolType]
public class PlanningTools(PlanningService service, IHttpContextAccessor context, IConfiguration config, RouteEstimates estimates)
{
    static TimeOnly Clock(string value) => TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture,
        DateTimeStyles.None, out var time) ? time : throw new Fault(400, "時間須為 HH:mm");

    async Task<PlanningResult> Run(string date, CancellationToken ct, Func<SlotCommand>? command = null, Func<Plan, object>? select = null)
    {
        var user = context.HttpContext!.User;
        if (!user.HasScope("places.read")) return new(403, null, "places.read");
        try
        {
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                throw new Fault(400, "日期須為 YYYY-MM-DD");
            var cmd = command?.Invoke();
            if (cmd != null)
            {
                var scope = cmd.Action switch { "vote" => "itinerary.vote", "finalize" or "reopen" => "itinerary.manage", _ => "itinerary.write" };
                if (!user.HasScope(scope)) return new(403, null, "請重新授權 " + scope);
                await service.ChangeAsync(user, day, cmd, ct);
            }
            var plan = await service.ReadAsync(user, day, ct);
            if (select != null)
            {
                var result = select(plan);
                return new(200, result is Task<object> task ? await task : result);
            }
            return new(200, plan.Slots.Where(s => cmd == null || s.Id == cmd.SlotId).Select(s => new {
                slotId = s.Id, s.Start, s.End, s.Revision, s.MyVote, s.PendingVote, s.VoteVersion, s.MyChoice, s.ChoiceVersion, s.Skip,
                s.Preview, s.FinalId, s.Tied, options = s.Options.Select(o => new { candidateId = o.Id, o.Version,
                    o.Place.Id, o.Place.Data.Name, o.Author, o.Contributors, o.Mine, o.Note, o.Votes, o.Original })
            }).ToArray());
        }
        catch (Fault e) { return new(e.Code, null, e.Message); }
    }

    [McpServerTool(Name = "list_slot_options", ReadOnly = true, UseStructuredContent = true), Description("列出指定日期 YYYY-MM-DD 各時段提案、排名、票數和本人選擇。寫入前先讀取最新 ID 及版本。")]
    public Task<PlanningResult> Options(string date, CancellationToken ct) => Run(date, ct);

    [McpServerTool(Name = "list_route_members", ReadOnly = true, UseStructuredContent = true), Description("列出指定日期可以比較的旅伴路線代號、名稱及本人代號。")]
    public Task<PlanningResult> Members(string date, CancellationToken ct) => Run(date, ct, select: p => new { p.Me, routes = p.Routes.Select(r => new { r.Key, r.Label }) });

    [McpServerTool(Name = "get_day_route", ReadOnly = true, UseStructuredContent = true), Description("查看票選 preview、定案 final、本人 me 或旅伴代號的有序路線與導航。")]
    public Task<PlanningResult> Route(string date, CancellationToken ct, string route = "preview", [Description("使用者同意將座標交給 OSRM 估算車程才設 true")] bool driving = false) =>
        Run(date, ct, select: p => Describe(p, route, null, driving, ct));

    [McpServerTool(Name = "compare_day_routes", ReadOnly = true, UseStructuredContent = true), Description("比較兩條路線。傳入 list_route_members 的 key、me、preview 或 final。")]
    public Task<PlanningResult> Compare(string date, string first, string second, CancellationToken ct, [Description("使用者同意將座標交給 OSRM 估算車程才設 true")] bool driving = false) =>
        Run(date, ct, select: p => Both(p, first, second, driving, ct));

    async Task<object> Both(Plan p, string first, string second, bool driving, CancellationToken ct) =>
        new { first = await Describe(p, first, second, driving, ct), second = await Describe(p, second, first, driving, ct),
            differences = p.Slots.Where(s => Find(p, first).Stops.FirstOrDefault(i => i.SlotId == s.Id)?.CandidateId !=
                Find(p, second).Stops.FirstOrDefault(i => i.SlotId == s.Id)?.CandidateId).Select(s => s.Start) };

    static PlanRoute Find(Plan plan, string key) => plan.Routes.SingleOrDefault(r => r.Key == (key == "me" ? plan.Me : key)) ?? throw new Fault(404, "找不到路線");

    async Task<object> Describe(Plan plan, string key, string? compare, bool driving, CancellationToken ct)
    {
        var route = Find(plan, key);
        var stops = route.Stops.Select((item, n) => {
            var slot = plan.Slots.Single(s => s.Id == item.SlotId);
            var place = slot.Options.Single(o => o.Id == item.CandidateId).Place.Data;
            return new { number = n + 1, slot.Start, slot.End, place.Name, place.Latitude, place.Longitude, item.Source };
        }).ToArray();
        var points = stops.Select(s => Uri.EscapeDataString(s.Latitude == null || s.Longitude == null ? s.Name :
            FormattableString.Invariant($"{s.Latitude},{s.Longitude}"))).ToArray();
        var navigate = points.Length == 0 ? null : "https://www.google.com/maps/dir/?api=1&destination=" + points[^1] +
            (points.Length > 1 ? "&origin=" + points[0] : "") + (points.Length > 2 ? "&waypoints=" + string.Join("%7C", points[1..^1]) : "");
        var link = config["Issuer"]?.TrimEnd('/') + $"/?day={plan.Date:yyyy-MM-dd}&route={route.Key}" +
            (compare == null ? "" : "&compare=" + Find(plan, compare).Key);
        return new { route.Label, stops, navigate, link, estimate = await estimates.Calculate(plan, route, driving, ct) };
    }

    [McpServerTool(Name = "propose_slot_option", UseStructuredContent = true), Description("提議同時段的替代景點，相同景點合併。每次新提案用唯一 request_id，重試沿用。第一個提案預設加入自己的路線，不會投票。")]
    public Task<PlanningResult> ProposeSlotOption(string date, Guid slot_id, Guid place_id, string request_id, CancellationToken ct, string note = "") =>
        Run(date, ct, () => new("propose", slot_id, PlaceId: place_id, Note: note, RequestId: request_id));

    [McpServerTool(Name = "update_slot_option", UseStructuredContent = true), Description("修改自己的提案備註。expected_version 取候選 version。")]
    public Task<PlanningResult> UpdateSlotOption(string date, Guid slot_id, Guid candidate_id, Guid expected_version, string note, CancellationToken ct) =>
        Run(date, ct, () => new("edit", slot_id, candidate_id, expected_version, Note: note));

    [McpServerTool(Name = "withdraw_slot_option", UseStructuredContent = true), Description("撤回本人未被他人使用的提案，須明確要求。expected_version 取候選 version。")]
    public Task<PlanningResult> WithdrawSlotOption(string date, Guid slot_id, Guid candidate_id, Guid expected_version, CancellationToken ct) =>
        Run(date, ct, () => new("withdraw", slot_id, candidate_id, expected_version));

    [McpServerTool(Name = "update_itinerary_slot", UseStructuredContent = true), Description("調整整個時段，expected_version 取 revision。有票須使用者確認重新投票後才能傳 confirm=true。")]
    public Task<PlanningResult> UpdateItinerarySlot(string date, Guid slot_id, Guid expected_version, string start_time, string end_time, CancellationToken ct, bool confirm = false) =>
        Run(date, ct, () => new("time", slot_id, Version: expected_version, Start: Clock(start_time), End: Clock(end_time), Confirm: confirm));

    [McpServerTool(Name = "set_my_slot_choice", UseStructuredContent = true), Description("只設定本人路線，expected_version 取 choiceVersion。不傳 candidate_id 沿用共同安排，skip=true 跳過。")]
    public Task<PlanningResult> SetMySlotChoice(string date, Guid slot_id, Guid expected_version, CancellationToken ct, Guid? candidate_id = null, bool skip = false) =>
        Run(date, ct, () => new("choice", slot_id, candidate_id, expected_version, Skip: skip));

    [McpServerTool(Name = "set_slot_vote", UseStructuredContent = true), Description("只在本人明確要求後投票、改票或撤票。expected_version 取 voteVersion，撤票傳 null。")]
    public Task<PlanningResult> SetSlotVote(string date, Guid slot_id, Guid expected_version, Guid? candidate_id, CancellationToken ct) =>
        Run(date, ct, () => new("vote", slot_id, candidate_id, expected_version));

    [McpServerTool(Name = "finalize_slot", UseStructuredContent = true), Description("管理員確認後定案。expected_version 取 revision。")]
    public Task<PlanningResult> FinalizeSlot(string date, Guid slot_id, Guid candidate_id, Guid expected_version, CancellationToken ct) =>
        Run(date, ct, () => new("finalize", slot_id, candidate_id, expected_version));

    [McpServerTool(Name = "reopen_slot", UseStructuredContent = true), Description("管理員確認後重開投票。expected_version 取 revision。")]
    public Task<PlanningResult> ReopenSlot(string date, Guid slot_id, Guid expected_version, CancellationToken ct) =>
        Run(date, ct, () => new("reopen", slot_id, Version: expected_version));
}
