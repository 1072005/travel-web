using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Travel.Application;
namespace Travel.Infrastructure.Identity;

public class Accounts(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> sign, Travel.Infrastructure.Persistence.TravelDbContext db, Access access) : IAccounts
{
    public async Task<Board> BoardAsync()
    {
        var board = await db.Set<BoardSettings>().AsNoTracking().FirstOrDefaultAsync();
        var members = await users.Users.AsNoTracking().Where(u => u.IsActive && u.PasswordHash != null).OrderByDescending(u => u.IsAdmin).ThenBy(u => u.UserName).Select(u => new { u.Id, u.AvatarKey, u.IsAdmin, u.DisplayName }).ToArrayAsync();
        var edits = await db.AuditLogs.Where(a => a.CreatedAt > access.DemoDataThrough)
            .GroupBy(a => a.ActorId).Select(g => new { Id = g.Key, Last = g.Max(a => a.CreatedAt) })
            .OrderByDescending(e => e.Last).ToArrayAsync();
        static string Alias(Guid id) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(id.ToByteArray()))[..12];
        var contributors = edits.Select(e => e.Id).ToHashSet();
        var active = members.Select(m => m.Id).ToHashSet();
        return new(board?.Title, board == null ? "" : Convert.ToBase64String(board.Version), members.Where(m => !m.IsAdmin || contributors.Contains(m.Id) || m.AvatarKey != null || m.DisplayName != null).Select(m => new Member(Alias(m.Id), m.AvatarKey != null, m.AvatarKey, m.DisplayName)).ToArray(),
            edits.Where(e => active.Contains(e.Id)).Select(e => Alias(e.Id)).ToArray(), edits.FirstOrDefault()?.Last);
    }
    public async Task<Actor> DisplayNameAsync(ClaimsPrincipal principal, string? name)
    {
        var actor = await RequireAsync(principal);
        var value = name?.Trim();
        if (value is { Length: > 24 } || value?.Any(char.IsControl) == true)
            throw new Fault(400, "顯示名稱最多 24 字，不可包含控制字元");
        var user = await users.FindByIdAsync(actor.Id.ToString()) ?? throw new Fault(404, "找不到帳號");
        user.DisplayName = string.IsNullOrEmpty(value) ? null : value;
        if (!(await users.UpdateAsync(user)).Succeeded) throw new Fault(409, "無法儲存，請重新整理後再試");
        return View(user);
    }
    public async Task RenameAsync(Guid actor, string title, string version)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Length > 100) throw new Fault(400, "標題請輸入 1 到 100 字");
        var board = await db.Set<BoardSettings>().FirstOrDefaultAsync();
        if ((board == null ? "" : Convert.ToBase64String(board.Version)) != version) throw new Fault(412, "標題已由其他人變更");
        var before = board?.Title;
        if (board == null) { board = new() { Id = new Guid("e26315e7-a206-4b3b-84c4-79944a71738c") }; db.Add(board); }
        board.Title = title.Trim();
        db.AuditLogs.Add(new(Guid.NewGuid(), actor, "Web", "rename", "Board", board.Id, System.Text.Json.JsonSerializer.Serialize(before), System.Text.Json.JsonSerializer.Serialize(title), DateTimeOffset.UtcNow));
        try { await db.SaveChangesAsync(); } catch (DbUpdateException) { throw new Fault(412, "標題已更改，請重新整理"); }
    }
    public async Task PhotoAsync(Guid id, string key)
    {
        var user = await users.FindByIdAsync(id.ToString()) ?? throw new Fault(404, "找不到帳號");
        user.AvatarKey = key; Check(await users.UpdateAsync(user));
    }
    public async Task<(Guid Id, string Token)> InviteAsync(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 60) throw new Fault(400, "請輸入 1 到 60 字的帳號");
        var u = new ApplicationUser { UserName = name.Trim() };
        Check(await users.CreateAsync(u));
        return (u.Id, await users.GeneratePasswordResetTokenAsync(u));
    }
    public async Task JoinAsync(Guid id, string token, string password)
    {
        var u = await users.FindByIdAsync(id.ToString());
        if (u is not { IsActive: true, IsAdmin: false, PasswordHash: null }) throw new Fault(400, "邀請無效或已使用");
        u.MustChangePassword = false;
        var result = await users.ResetPasswordAsync(u, token, password);
        if (!result.Succeeded) throw new Fault(400, "邀請已失效或密碼不符合規則");
    }
    static Actor View(ApplicationUser u) => new(u.Id, u.UserName!, u.IsAdmin, u.IsActive, u.MustChangePassword, u.DisplayName);
    static void Check(IdentityResult result)
    {
        if (!result.Succeeded) throw new Fault(result.Errors.Any(x => x.Code == "DuplicateUserName") ? 409 : 400, "請確認帳號未重複，密碼至少 10 碼且含大小寫、數字與符號。");
    }
    public async Task InitializeAsync(string password)
    {
        if (!await users.Users.AnyAsync()) Check(await users.CreateAsync(new() { UserName = "admin", IsAdmin = true, MustChangePassword = false }, password));
    }
    public async Task<Actor> RequireAsync(ClaimsPrincipal principal, bool admin = false, bool changing = false)
    {
        var id = principal.FindFirstValue("sub") ?? users.GetUserId(principal);
        if (id == null || await users.FindByIdAsync(id) is not { IsActive: true } u) throw new Fault(401, "請重新登入");
        if ((admin && !u.IsAdmin) || (!changing && u.MustChangePassword)) throw new Fault(403, "權限不足或需要修改密碼");
        return View(u);
    }
    public async Task<Actor> LoginAsync(string name, string password)
    {
        if (await users.FindByNameAsync(name) is not { IsActive: true } u || !(await sign.PasswordSignInAsync(u, password, false, true)).Succeeded) throw new Fault(401, "登入失敗，請檢查帳號密碼或稍後重試");
        return View(u);
    }
    public Task LogoutAsync() => sign.SignOutAsync();
    public async Task ChangeAsync(ClaimsPrincipal user, string oldPassword, string password)
    {
        var u = await users.GetUserAsync(user) ?? throw new Fault(401, "請登入");
        if (oldPassword == password) throw new Fault(400, "請設定不同的密碼");
        u.MustChangePassword = false;
        Check(await users.ChangePasswordAsync(u, oldPassword, password));
        await sign.RefreshSignInAsync(u);
    }
    public Task<Actor[]> ListAsync() => users.Users.OrderBy(u => u.UserName).Select(u => new Actor(u.Id, u.UserName!, u.IsAdmin, u.IsActive, u.MustChangePassword, u.DisplayName)).ToArrayAsync();
    public async Task<Actor> CreateAsync(string name, string password)
    {
        var u = new ApplicationUser { UserName = name }; Check(await users.CreateAsync(u, password)); return View(u);
    }
    public async Task UpdateAsync(Guid id, bool? active, string? password)
    {
        var u = await users.FindByIdAsync(id.ToString()) ?? throw new Fault(404, "找不到帳號");
        if (u.IsAdmin) throw new Fault(403, "管理員請使用修改密碼功能");
        if (password != null) { u.MustChangePassword = true; Check(await users.ResetPasswordAsync(u, await users.GeneratePasswordResetTokenAsync(u), password)); }
        else { u.IsActive = active ?? throw new Fault(400, "請指定狀態"); Check(await users.UpdateSecurityStampAsync(u)); }
    }
}
