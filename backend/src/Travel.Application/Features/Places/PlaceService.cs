using Travel.Domain.Entities;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
namespace Travel.Application;

public record Access(bool Private, DateTimeOffset DemoDataThrough = default);
public class PlaceService(IPlaces store, IAccounts accounts, PlaceValidator validator, Access access)
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = false };
    public async Task ReadAsync(ClaimsPrincipal user) { if (access.Private || user.HasClaim(c => c.Type == "sub")) await accounts.RequireAsync(user); }
    internal PlaceView Visible(Place p, Guid? stopActor = null, DateTimeOffset? stopTime = null)
    {
        var value = PlaceView.From(p);
        // Public itinerary portraits use non-login aliases only.
        var useStop = stopActor.HasValue && stopTime > p.UpdatedAt;
        if ((useStop ? stopTime : p.UpdatedAt) <= access.DemoDataThrough) return value;
        var actor = useStop ? stopActor!.Value : p.UpdatedBy;
        var alias = Convert.ToHexString(SHA256.HashData(actor.ToByteArray()))[..12];
        return value with { Editor = alias };
    }
    public async Task<PlaceView[]> ListAsync(ClaimsPrincipal user, string? category, string? keyword, string? status, int page, int size, CancellationToken ct)
    {
        await ReadAsync(user); if (page is < 1 or > 1000000 || size is < 1 or > 100) throw new Fault(400, "分頁錯誤");
        return (await store.SearchAsync(category, keyword, status, page, size, ct)).Select(p => Visible(p)).ToArray();
    }
    public async Task<PlaceView> GetAsync(ClaimsPrincipal user, Guid id, CancellationToken ct)
    {
        await ReadAsync(user); return Visible(await FindAsync(id, false, ct));
    }
    internal async Task<Place> FindAsync(Guid id, bool deleted, CancellationToken ct) => await store.FindAsync(id, deleted, ct) ?? throw new Fault(404, "找不到景點");
    public record AuditView(Guid Id, Guid ActorId, string Source, string Action, string EntityType, Guid EntityId, string? BeforeJson, string? AfterJson, DateTimeOffset CreatedAt);
    public async Task<AuditView[]> HistoryAsync(ClaimsPrincipal user, int page, CancellationToken ct)
    {
        await accounts.RequireAsync(user, true);
        return (await store.HistoryAsync(Math.Clamp(page, 1, 1000000), ct)).Select(l => new AuditView(l.Id, l.ActorId, l.Source, l.Action, l.EntityType, l.EntityId, l.BeforeJson, l.AfterJson, l.CreatedAt)).ToArray();
    }
    public async Task<PlaceView> WriteAsync(ClaimsPrincipal user, Guid? id, string? version, JsonObject? changes, string action, CancellationToken ct, string? requestId = null, Action<Place, Guid>? image = null)
    {
        var actor = await accounts.RequireAsync(user, action == "restore");
        bool create = id == null;
        string source = user.HasClaim(c => c.Type == "sub") ? "MCP" : "Web";
        string hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(changes)));
        if (requestId != null)
        {
            if (string.IsNullOrWhiteSpace(requestId) || requestId.Length > 100) throw new Fault(400, "request_id 格式錯誤");
            if (await store.ReplayAsync(actor.Id, requestId, ct) is { } old)
                return old.ToolName == "create_place" && old.PayloadHash == hash ? JsonSerializer.Deserialize<PlaceView>(old.ResultJson)! : throw new Fault(409, "request_id 已用於不同資料");
        }
        var p = create ? new Place { CreatedBy = actor.Id } : await FindAsync(id!.Value, action == "restore", ct);
        if (!create)
        {
            if (string.IsNullOrEmpty(version)) throw new Fault(428, "缺少版本");
            if (version != Convert.ToBase64String(p.RowVersion)) throw new Fault(412, "景點已由其他人修改");
        }
        if (action == "delete" && await store.InScheduleAsync(p.Id, ct)) throw new Fault(409, "景點正在行程或提案中，請先移除安排");
        var before = create ? null : JsonSerializer.Serialize(PlaceView.From(p));
        if (changes != null)
        {
            var values = JsonSerializer.SerializeToNode(PlaceInput.From(p), Json)!.AsObject();
            foreach (var field in changes)
            {
                if (!values.ContainsKey(field.Key)) throw new Fault(400, "不允許的欄位 " + field.Key);
                values[field.Key] = field.Value?.DeepClone();
            }
            PlaceInput input;
            try { input = values.Deserialize<PlaceInput>(Json)!; } catch (JsonException) { throw new Fault(400, "欄位格式錯誤"); }
            var result = validator.Validate(input);
            if (!result.IsValid) throw new Fault(400, "請檢查欄位 " + result.Errors[0].PropertyName);
            if (!create && (input.Latitude == null || input.Longitude == null) && await store.IsHotelAsync(p.Id, ct))
                throw new Fault(409, "此地點已設為每日旅館，請保留座標或先取消旅館設定");
            input.Apply(p);
        }
        image?.Invoke(p, actor.Id);
        p.UpdatedBy = actor.Id; p.UpdatedAt = DateTimeOffset.UtcNow;
        p.DeletedAt = action == "delete" ? p.UpdatedAt : null;
        await store.SaveAsync(p, create, () =>
        {
            var after = JsonSerializer.Serialize(PlaceView.From(p));
            store.Log(new(Guid.NewGuid(), actor.Id, source, action, "Place", p.Id, before, after, p.UpdatedAt));
            if (requestId != null) store.Remember(new(Guid.NewGuid(), actor.Id, requestId, "create_place", hash, after, p.UpdatedAt));
        }, ct);
        return PlaceView.From(p);
    }
}
