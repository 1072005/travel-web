using Microsoft.AspNetCore.Mvc;
using Travel.Application;
namespace Travel.Api.Controllers;

public record Join(Guid Id, string Token, string Password);
public record Invite(string UserName);
public record BoardTitle(string Title);
[ApiController, Route("api/v1/companions")]
public class CompanionsController(IAccounts accounts, PlaceService places, IImageStorage files) : ControllerBase
{
    [HttpGet]
    public async Task<object> GetAsync()
    {
        await places.ReadAsync(User);
        return await accounts.BoardAsync();
    }
    [HttpPut("title")]
    public async Task TitleAsync(BoardTitle body)
    {
        var actor = await accounts.RequireAsync(User);
        await accounts.RenameAsync(actor.Id, body.Title, Request.Headers.IfMatch.ToString().Trim('"'));
    }
    [HttpPost("invite")]
    public async Task<object> InviteAsync(Invite body)
    {
        await accounts.RequireAsync(User, true);
        var result = await accounts.InviteAsync(body.UserName);
        Response.Headers.CacheControl = "no-store";
        return new { result.Id, result.Token };
    }
    [HttpPost("join")] public Task JoinAsync(Join body) => accounts.JoinAsync(body.Id, body.Token, body.Password);
    [HttpPost("{id:guid}/avatar"), RequestSizeLimit(1100000)]
    public async Task PhotoAsync(Guid id, IFormFile file, CancellationToken ct)
    {
        var actor = await accounts.RequireAsync(User);
        if (!actor.IsAdmin && actor.Id != id) throw new Fault(403, "權限不足");
        await using var stream = file.OpenReadStream();
        var (key, _) = await files.WriteAsync(stream, ct);
        try { await accounts.PhotoAsync(id, key); } catch { files.Remove(key); throw; }
    }
    [HttpGet("avatar/{alias}"), ResponseCache(NoStore = true)]
    public async Task<IActionResult> AvatarAsync(string alias)
    {
        await places.ReadAsync(User);
        var board = await accounts.BoardAsync();
        var key = board.People.FirstOrDefault(m => m.Alias == alias)?.Key;
        return key == null ? NotFound() : File(files.Open(key), "image/webp");
    }
}
