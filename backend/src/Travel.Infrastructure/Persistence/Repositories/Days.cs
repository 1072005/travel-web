using Travel.Application;
using Travel.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
namespace Travel.Infrastructure.Persistence;

public class Days(TravelDbContext db) : IDays
{
    public Task<List<ItineraryDay>> LoadAsync(DateOnly? date, CancellationToken ct) => db.Days.Where(d => date == null || d.LocalDate == date).OrderBy(d => d.LocalDate).Include(d => d.Items).ThenInclude(i => i.Place).ThenInclude(p => p.Images).AsSplitQuery().ToListAsync(ct);
    public async Task SaveAsync(ItineraryDay day, DayInput? input, Guid actor, bool create, string source, CancellationToken ct)
    {
        var before = create ? null : JsonSerializer.Serialize(new DayInput(day.Title, day.Items.OrderBy(i => i.SortOrder).Select(i => new StopInput(i.PlaceId, i.StartTime, i.EndTime, i.Note)).ToList()));
        if (input == null) db.Remove(day);
        else
        {
            var ids = input.Items.Select(i => i.PlaceId).Distinct().ToArray();
            if (ids.Length > 0 && await db.Places.CountAsync(p => p.DeletedAt == null && ids.Contains(p.Id), ct) != ids.Length) throw new Fault(400, "景點已不存在");
            if (create) db.Add(day);
            day.Title = input.Title; day.UpdatedAt = DateTimeOffset.UtcNow;
            var previous = day.Items.OrderBy(i => i.SortOrder).ToList();
            db.RemoveRange(previous);
            day.Items = input.Items.Select((i, n) =>
            {
                // Preserve authorship when another stop changes or shifts this one.
                var same = previous.FindIndex(p => p.PlaceId == i.PlaceId && p.StartTime == i.StartTime && p.EndTime == i.EndTime && p.Note == i.Note);
                var prior = same < 0 ? null : previous[same];
                if (same >= 0) previous.RemoveAt(same);
                return new ItineraryItem {
                    PlaceId = i.PlaceId, StartTime = i.StartTime, EndTime = i.EndTime, SortOrder = n, Note = i.Note,
                    EditorId = prior == null ? actor : prior.EditorId, EditedAt = prior == null ? day.UpdatedAt : prior.EditedAt
                };
            }).ToList();
        }
        db.AuditLogs.Add(new(Guid.NewGuid(), actor, source, input == null ? "remove-day" : "save-day", "Day", day.Id, before, JsonSerializer.Serialize(input), DateTimeOffset.UtcNow));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new Fault(412, "行程已變更"); }
        catch (DbUpdateException e) when (e.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 }) { throw new Fault(409, "此日期已建立"); }
    }
}
