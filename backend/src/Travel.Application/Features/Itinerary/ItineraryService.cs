using System.Security.Claims;
using System.Text.Json;
using Travel.Domain.Entities;
namespace Travel.Application;

public record StopInput(Guid PlaceId, TimeOnly StartTime, TimeOnly EndTime, string Note, Guid? SlotId = null);
public record DayInput(string Title, List<StopInput> Items);
public record StopView(PlaceView Place, TimeOnly StartTime, TimeOnly EndTime, string Note, Guid SlotId);
public record DayView(DateOnly LocalDate, string Title, string Version, DateTimeOffset UpdatedAt, StopView[] Items, PlaceView? Hotel = null);
public interface IDays
{
    Task<List<ItineraryDay>> LoadAsync(DateOnly? date, CancellationToken ct);
    Task SaveAsync(ItineraryDay day, DayInput? input, Guid actor, bool create, string source, CancellationToken ct);
}
public class ItineraryService(IDays days, IAccounts accounts, PlaceService places, IPlaces requests, PlanningService plans)
{
    public async Task<DayView[]> ListAsync(ClaimsPrincipal user, CancellationToken ct, DateOnly? date = null)
    {
        await places.ReadAsync(user);
        return (await days.LoadAsync(date, ct)).Select(d => new DayView(d.LocalDate, d.Title, Convert.ToBase64String(d.RowVersion), d.UpdatedAt,
        d.Items.Where(i => i.Place.DeletedAt == null).OrderBy(i => i.SortOrder).Select(i => new StopView(places.Visible(i.Place, i.EditorId, i.EditedAt), i.StartTime, i.EndTime, i.Note, i.Id)).ToArray(), d.Hotel == null ? null : places.Visible(d.Hotel))).ToArray();
    }
    public Task SetHotelAsync(ClaimsPrincipal user, DateOnly date, string version, Guid? hotelId, CancellationToken ct) =>
        plans.SetHotelAsync(user, date, version, hotelId, ct);
    public async Task EditStopAsync(ClaimsPrincipal user, DateOnly date, string version, int? number,
        Guid? placeId, TimeOnly? start, TimeOnly? end, string? note, string? title, string? requestId, CancellationToken ct)
    {
        var actor = await accounts.RequireAsync(user);
        const string tool = "add_itinerary_item";
        string? hash = null;
        if (number == null)
        {
            if (string.IsNullOrWhiteSpace(requestId) || requestId.Length > 100) throw new Fault(400, "請提供 request_id");
            hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                JsonSerializer.SerializeToUtf8Bytes(new { date, placeId, start, end, note, title })));
            if (await requests.ReplayAsync(actor.Id, requestId, ct) is { ToolName: not "propose_slot_option" } previous)
            {
                if (previous.ToolName != tool || previous.PayloadHash != hash) throw new Fault(409, "request_id 已用於不同資料");
                return;
            }
        }
        var current = (await ListAsync(user, ct, date)).SingleOrDefault();
        if (number == null && current?.Items.FirstOrDefault(i => i.StartTime == start && i.EndTime == end) is {} same)
        {
            await plans.ChangeAsync(user, date, new("propose", same.SlotId, PlaceId: placeId, Note: note, RequestId: requestId), ct);
            return;
        }
        if (current != null && string.IsNullOrEmpty(version)) throw new Fault(428, "請先以 list_itinerary 取得版本");
        if (version != (current?.Version ?? "")) throw new Fault(412, "行程已變更，請重新查詢");
        var items = current?.Items.Select(i => new StopInput(i.Place.Id, i.StartTime, i.EndTime, i.Note, i.SlotId)).ToList() ?? [];
        if (number is int n)
        {
            if (n < 1 || n > items.Count) throw new Fault(404, "沒有該站，請重新查詢");
            var old = items[n - 1];
            items[n - 1] = new(placeId ?? old.PlaceId, start ?? old.StartTime, end ?? old.EndTime, note ?? old.Note, old.SlotId);
        }
        else
        {
            if (placeId == null || start == null || end == null) throw new Fault(400, "請指定景點、起訖時間");
            if (items.Any(i => i.PlaceId == placeId && i.StartTime == start)) throw new Fault(409, "此時間已安排相同景點，請修改原站");
            items.Add(new(placeId.Value, start.Value, end.Value, note ?? ""));
            // IPlaces and IDays share one scoped DbContext and commit together.
            requests.Remember(new(Guid.NewGuid(), actor.Id, requestId!, tool, hash!, JsonSerializer.Serialize(new { date }), DateTimeOffset.UtcNow));
        }
        var body = new DayInput(title ?? current?.Title ?? date.ToString("yyyy-MM-dd"), items.OrderBy(i => i.StartTime).ToList());
        await WriteAsync(user, date, version, body, ct);
    }

    public async Task WriteAsync(ClaimsPrincipal user, DateOnly date, string version, DayInput? body, CancellationToken ct)
    {
        var actor = await accounts.RequireAsync(user);
        var old = (await days.LoadAsync(date, ct)).SingleOrDefault();
        if (old != null && version.Length == 0) throw new Fault(428, "請提供行程版本");
        if (old != null && Convert.ToBase64String(old.RowVersion) != version || old == null && version.Length > 0) throw new Fault(412, "行程已變更，請重新載入");
        if (old == null && body == null) throw new Fault(404, "沒有該日行程");
        if (body != null)
        {
            if (string.IsNullOrWhiteSpace(body.Title) || body.Title.Length > 120 || body.Items == null || body.Items.Count > 80 || body.Items.Any(i => i == null || i.StartTime >= i.EndTime || i.Note == null || i.Note.Length > 500)) throw new Fault(400, "請檢查標題、時間與備註");
        }
        await days.SaveAsync(old ?? new() { LocalDate = date }, body, actor.Id, old == null, user.HasClaim(c => c.Type == "sub") ? "MCP" : "Web", ct);
    }
}
