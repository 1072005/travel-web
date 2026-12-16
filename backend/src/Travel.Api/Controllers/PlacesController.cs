using Microsoft.AspNetCore.Mvc;
using Travel.Application;
using System.Text.Json.Nodes;
namespace Travel.Api.Controllers;

[ApiController, Route("api/v1/places")]
public class PlacesController(PlaceService service) : ControllerBase
{
    string Version => Request.Headers.IfMatch.ToString().Trim('"');
    [HttpGet] public Task<PlaceView[]> ListAsync(CancellationToken ct, string? keyword = null, string? category = null, string? status = null, int page = 1, int size = 20) => service.ListAsync(User, category, keyword, status, page, size, ct);
    async Task<IActionResult> ResultAsync(Task<PlaceView> task, int code = 200)
    {
        var value = await task; Response.Headers.ETag = $"\"{value.Version}\""; return StatusCode(code, value);
    }
    [HttpGet("{id:guid}")] public Task<IActionResult> GetAsync(Guid id, CancellationToken ct) => ResultAsync(service.GetAsync(User, id, ct));
    [HttpPost] public Task<IActionResult> CreateAsync(JsonObject body, CancellationToken ct) => ResultAsync(service.WriteAsync(User, null, null, body, "create", ct), 201);
    [HttpPatch("{id:guid}")] public Task<IActionResult> UpdateAsync(Guid id, JsonObject body, CancellationToken ct) => ResultAsync(service.WriteAsync(User, id, Version, body, "update", ct));
    [HttpDelete("{id:guid}")] public Task<IActionResult> DeleteAsync(Guid id, CancellationToken ct) => ResultAsync(service.WriteAsync(User, id, Version, null, "delete", ct));
    [HttpGet("/api/v1/admin/audit-logs")] public Task<Travel.Domain.Entities.AuditLog[]> HistoryAsync(CancellationToken ct, int page = 1) => service.HistoryAsync(User, page, ct);
    [HttpPost("/api/v1/admin/places/{id:guid}/restore")] public Task<IActionResult> RestoreAsync(Guid id, CancellationToken ct) => ResultAsync(service.WriteAsync(User, id, Version, null, "restore", ct));
}
