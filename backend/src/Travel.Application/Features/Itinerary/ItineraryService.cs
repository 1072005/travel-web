using System.Security.Claims;
using System.Text.Json;
using Travel.Domain.Entities;
namespace Travel.Application;

public record StopInput(Guid PlaceId, TimeOnly StartTime, TimeOnly EndTime, string Note);
public record DayInput(string Title, List<StopInput> Items);
public record StopView(PlaceView Place, TimeOnly StartTime, TimeOnly EndTime, string Note);
public record DayView(DateOnly LocalDate, string Title, string Version, DateTimeOffset UpdatedAt, StopView[] Items);
public interface IDays
{
    Task<List<ItineraryDay>> LoadAsync(DateOnly? date, CancellationToken ct);
    Task SaveAsync(ItineraryDay day, DayInput? input, Guid actor, bool create, CancellationToken ct);
}
public class ItineraryService(IDays days, IAccounts accounts, PlaceService places)
{
    public async Task<DayView[]> ListAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        await places.ReadAsync(user);
        return (await days.LoadAsync(null, ct)).Select(d => new DayView(d.LocalDate, d.Title, Convert.ToBase64String(d.RowVersion), d.UpdatedAt,
        d.Items.Where(i => i.Place.DeletedAt == null).OrderBy(i => i.SortOrder).Select(i => new StopView(places.Visible(i.Place, i.EditorId, i.EditedAt), i.StartTime, i.EndTime, i.Note)).ToArray())).ToArray();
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
        await days.SaveAsync(old ?? new() { LocalDate = date }, body, actor.Id, old == null, ct);
    }
}
