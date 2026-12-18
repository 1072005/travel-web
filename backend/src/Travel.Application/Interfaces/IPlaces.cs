using Travel.Domain.Entities;
namespace Travel.Application;

public interface IPlaces
{
    Task<Place?> FindAsync(Guid id, bool deleted, CancellationToken ct);
    Task<Place[]> SearchAsync(string? category, string? keyword, string? status, int page, int size, CancellationToken ct);
    Task SaveAsync(Place place, bool create, Action after, CancellationToken ct);
    Task<bool> IsHotelAsync(Guid id, CancellationToken ct);
    Task<bool> InScheduleAsync(Guid id, CancellationToken ct);
    void AddImage(PlaceImage image);
    void Log(AuditLog log);
    Task<AuditLog[]> HistoryAsync(int page, CancellationToken ct);
    Task<McpRequest?> ReplayAsync(Guid actor, string requestId, CancellationToken ct);
    void Remember(McpRequest request);
}
