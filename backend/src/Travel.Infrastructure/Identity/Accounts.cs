using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Travel.Application;
namespace Travel.Infrastructure.Identity;

public class Accounts(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> sign) : IAccounts
{
    static Actor View(ApplicationUser u) => new(u.Id, u.UserName!, u.IsAdmin, u.IsActive, u.MustChangePassword);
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
    public Task<Actor[]> ListAsync() => users.Users.OrderBy(u => u.UserName).Select(u => new Actor(u.Id, u.UserName!, u.IsAdmin, u.IsActive, u.MustChangePassword)).ToArrayAsync();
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
