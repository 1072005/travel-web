using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Antiforgery;
using Travel.Application;
namespace Travel.Api.Controllers;

public record ProfileName(string? DisplayName);
public record Login(string UserName, string Password);
public record Change(string OldPassword, string Password);
public record Reset(string Password);
public record Toggle(bool? IsActive);
[ApiController, Route("api/v1/auth")]
public class AuthController(IAccounts accounts) : ControllerBase
{
    [HttpGet("csrf")] public object Csrf([FromServices] IAntiforgery csrf) => new { token = csrf.GetAndStoreTokens(HttpContext).RequestToken };
    [HttpPut("display-name")] public Task<Actor> DisplayNameAsync(ProfileName body) => accounts.DisplayNameAsync(User, body.DisplayName);
    [HttpGet("me")] public async Task<Actor?> MeAsync() => User.Identity!.IsAuthenticated ? await accounts.RequireAsync(User, changing: true) : null;
    [HttpPost("login")] public Task<Actor> LoginAsync(Login body) => accounts.LoginAsync(body.UserName, body.Password);
    [HttpPost("logout")] public Task LogoutAsync() => accounts.LogoutAsync();
    [HttpPost("change-password")] public Task ChangeAsync(Change body) => accounts.ChangeAsync(User, body.OldPassword, body.Password);
}
[ApiController, Route("api/v1/admin/users")]
public class AdminUsersController(IAccounts accounts) : ControllerBase
{
    [HttpGet] public async Task<Actor[]> ListAsync() { await accounts.RequireAsync(User, true); return await accounts.ListAsync(); }
    [HttpPost] public async Task<IActionResult> CreateAsync(Login body) { await accounts.RequireAsync(User, true); return StatusCode(201, await accounts.CreateAsync(body.UserName, body.Password)); }
    [HttpPatch("{id:guid}")] public async Task UpdateAsync(Guid id, Toggle body) { await accounts.RequireAsync(User, true); await accounts.UpdateAsync(id, body.IsActive, null); }
    [HttpPost("{id:guid}/reset-password")] public async Task ResetAsync(Guid id, Reset body) { await accounts.RequireAsync(User, true); await accounts.UpdateAsync(id, null, body.Password); }
}
