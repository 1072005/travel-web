using Microsoft.EntityFrameworkCore;
using Travel.Domain.Entities;
using Travel.Application;
namespace Travel.Infrastructure.Persistence;

public class Places(TravelDbContext db, Access access) : IPlaces
{
    public Task<Place?> FindAsync(Guid id, bool deleted, CancellationToken ct) => db.Places.Include(p => p.Images).SingleOrDefaultAsync(p => p.Id == id && (p.DeletedAt != null) == deleted, ct);
    public Task<Place[]> SearchAsync(string? category, string? keyword, string? status, int page, int size, CancellationToken ct)
    {
        var query = db.Places.AsNoTracking().Where(p => p.DeletedAt == null);
        if (category != null) query = query.Where(p => p.Category == category);
        if (status != null) query = query.Where(p => p.Status == status);
        if (!string.IsNullOrWhiteSpace(keyword)) query = query.Where(p => p.Name.Contains(keyword) || p.Description!.Contains(keyword) || p.Address!.Contains(keyword));
        return query.OrderByDescending(p => p.UpdatedAt).ThenBy(p => p.Id).Skip((page - 1) * size).Take(size).Include(p => p.Images).ToArrayAsync(ct);
    }
    public async Task SaveAsync(Place place, bool create, Action after, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            if (create) db.Places.Add(place);
            await db.SaveChangesAsync(ct); after(); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException) { throw new Fault(412, "景點已變更"); }
        catch (DbUpdateException e) when (e.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 }) { throw new Fault(409, "請求已處理，請以原請求重試"); }
    }
    public Task<bool> IsHotelAsync(Guid id, CancellationToken ct) => db.Days.AnyAsync(d => d.HotelId == id, ct);
    public async Task<bool> InScheduleAsync(Guid id, CancellationToken ct) =>
        await IsHotelAsync(id, ct) || await db.Set<SlotOption>().AnyAsync(o => o.PlaceId == id, ct);
    public void AddImage(PlaceImage image) => db.PlaceImages.Add(image);
    public void Log(AuditLog log) => db.AuditLogs.Add(log);
    public Task<AuditLog[]> HistoryAsync(int page, CancellationToken ct) => db.AuditLogs.AsNoTracking().Where(a => a.CreatedAt > access.DemoDataThrough).OrderByDescending(a => a.CreatedAt).Skip((page - 1) * 20).Take(20).ToArrayAsync(ct);
    public Task<McpRequest?> ReplayAsync(Guid actor, string requestId, CancellationToken ct) => db.McpRequests.AsNoTracking().SingleOrDefaultAsync(m => m.ActorId == actor && m.RequestId == requestId, ct);
    public void Remember(McpRequest request) => db.McpRequests.Add(request);
}
