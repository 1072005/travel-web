using Travel.Application;
using Travel.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
namespace Travel.Infrastructure.Persistence;

public class Days(TravelDbContext db) : IDays, IPlanningStore
{
    public Task<List<ItineraryDay>> LoadAsync(DateOnly? date, CancellationToken ct) => db.Days
        .Where(d => date == null || d.LocalDate == date).OrderBy(d => d.LocalDate)
        .Include(d => d.Hotel).ThenInclude(h => h!.Images)
        .Include(d => d.Items).ThenInclude(i => i.Place).ThenInclude(p => p.Images)
        .Include(d => d.Items).ThenInclude(i => i.Options).ThenInclude(o => o.Place).ThenInclude(p => p.Images)
        .Include(d => d.Items).ThenInclude(i => i.Members).AsSplitQuery().ToListAsync(ct);

    public async Task<Planner[]> PeopleAsync(CancellationToken ct) =>
        await db.Users.Where(u => u.IsActive && u.PasswordHash != null).OrderBy(u => u.Id)
            .Select(u => new Planner(u.Id, u.DisplayName)).ToArrayAsync(ct);

    public async Task ChangeAsync(DateOnly date, Func<ItineraryDay, Task<AuditLog?>> change, CancellationToken ct)
    {
        // Legacy MCP entry points may have loaded a snapshot before requesting the lock.
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Serialize vote/finalize decisions for one day; independent users need not share a version.
        var day = await db.Days.FromSqlInterpolated($"SELECT * FROM Days WITH (UPDLOCK, HOLDLOCK) WHERE LocalDate={date}").SingleOrDefaultAsync(ct)
            ?? throw new Fault(404, "找不到該日行程");
        await LoadAsync(date, ct);
        var audit = await change(day);
        if (audit != null)
        {
            db.AuditLogs.Add(audit);
            day.UpdatedAt = DateTimeOffset.UtcNow;
            await Commit(ct);
        }
        await tx.CommitAsync(ct);
    }

    static bool Protected(ItineraryItem item) => item.FinalId != null || item.Options.Count > 1 ||
        item.Members.Any(m => m.Vote != null || m.PendingVote != null || m.Choice != null || m.Skip);

    public async Task SaveAsync(ItineraryDay day, DayInput? input, Guid actor, bool create, string source, CancellationToken ct)
    {
        var before = create ? null : JsonSerializer.Serialize(new DayInput(day.Title, day.Items.OrderBy(i => i.SortOrder)
            .Select(i => new StopInput(i.PlaceId, i.StartTime, i.EndTime, i.Note, i.Id)).ToList()));
        var remaining = day.Items.OrderBy(i => i.SortOrder).ToList();
        if (input != null)
        {
            var ids = input.Items.Select(i => i.PlaceId).Distinct().ToArray();
            if (ids.Length > 0 && await db.Places.CountAsync(p => p.DeletedAt == null && ids.Contains(p.Id), ct) != ids.Length) throw new Fault(400, "景點已不存在");
            if (create) db.Add(day);
            day.Title = input.Title; day.UpdatedAt = DateTimeOffset.UtcNow;
            for (int n = 0; n < input.Items.Count; n++)
            {
                var i = input.Items[n];
                var slot = i.SlotId is Guid key ? remaining.SingleOrDefault(p => p.Id == key) :
                    remaining.FirstOrDefault(p => p.PlaceId == i.PlaceId && p.StartTime == i.StartTime && p.EndTime == i.EndTime);
                if (slot == null && i.SlotId != null) throw new Fault(412, "時段已更新");
                if (slot == null)
                {
                    slot = new() { Id = Guid.NewGuid(), DayId = day.Id, Creator = actor };
                    slot.Options.Add(new() { Id = slot.Id, SlotId = slot.Id, Author = actor });
                    day.Items.Add(slot);
                }
                else remaining.Remove(slot);
                slot.SortOrder = n;
                if (slot.PlaceId == i.PlaceId && slot.StartTime == i.StartTime && slot.EndTime == i.EndTime && slot.Note == i.Note) continue;
                if (Protected(slot)) throw new Fault(409, "此時段已有投票或個人安排，請從提案面板修改");
                slot.PlaceId = i.PlaceId; slot.StartTime = i.StartTime; slot.EndTime = i.EndTime; slot.Note = i.Note;
                slot.EditorId = actor; slot.EditedAt = day.UpdatedAt; slot.Revision = Guid.NewGuid();
                var original = slot.Options.Single(o => o.Id == slot.Id);
                original.PlaceId = i.PlaceId; original.Note = i.Note; original.Version = Guid.NewGuid();
            }
        }
        if (remaining.Any(Protected)) throw new Fault(409, "無法刪除有提案、投票或個人安排的時段");
        if (input == null) db.Remove(day);
        else db.RemoveRange(remaining);
        db.AuditLogs.Add(new(Guid.NewGuid(), actor, source, input == null ? "remove-day" : "save-day", "Day", day.Id, before, JsonSerializer.Serialize(input), DateTimeOffset.UtcNow));
        await Commit(ct);
    }

    async Task Commit(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new Fault(412, "行程已變更"); }
        catch (DbUpdateException e) when (e.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 or 547 })
        { throw new Fault(409, "資料有衝突，請重新查詢"); }
    }
}
