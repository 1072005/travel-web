using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using System.Security.Claims;
using System.Net;
using Travel.Application;
using static OpenIddict.Abstractions.OpenIddictConstants;
namespace Travel.Api.Authentication;

[ApiExplorerSettings(IgnoreApi = true)]
public class OAuthController(IAccounts accounts) : Controller
{
    const string Scheme = OpenIddictServerAspNetCoreDefaults.AuthenticationScheme;
    [HttpGet("/connect/authorize"), HttpPost("/connect/authorize")]
    public async Task<IActionResult> AuthorizeAsync([FromServices] IAntiforgery csrf, [FromServices] IConfiguration config)
    {
        var req = HttpContext.GetOpenIddictServerRequest()!;
        if (!User.Identity!.IsAuthenticated) return Redirect("/login?returnTo=" + Uri.EscapeDataString(Request.Path + Request.QueryString));
        var actor = await accounts.RequireAsync(User);
        var resource = (config["Issuer"] ?? "https://localhost:7443").TrimEnd('/') + "/mcp";
        if (req.GetResources().Any(r => r != resource) || !req.GetScopes().Any(s => s is "places.read" or "places.write" or "itinerary.write" or "itinerary.vote" or "itinerary.manage")) return BadRequest();
        if (HttpMethods.IsGet(Request.Method))
        {
            var token = csrf.GetAndStoreTokens(HttpContext);
            // Browsers also apply form-action to the redirect after consent.
            // OpenIddict has already checked this URI against the client's registered callbacks.
            if (!Uri.TryCreate(req.RedirectUri, UriKind.Absolute, out var callback) ||
                (callback.Scheme != Uri.UriSchemeHttps && !(callback.IsLoopback && callback.Scheme == Uri.UriSchemeHttp)) ||
                callback.UserInfo.Length != 0) return BadRequest();
            var target = callback.GetLeftPart(UriPartial.Path).Replace(";", "%3B").Replace(",", "%2C");
            Response.Headers.ContentSecurityPolicy = $"default-src 'none'; frame-ancestors 'none'; form-action 'self' {target}";
            Response.Headers.CacheControl = "no-store";
            var fields = string.Concat(Request.Query.SelectMany(q => q.Value.Select(v => $"<input type=hidden name='{WebUtility.HtmlEncode(q.Key)}' value='{WebUtility.HtmlEncode(v)}'>")));
            return Content($"<!doctype html><meta charset=utf-8><meta name=viewport content='width=device-width'><title>漫遊授權</title><h1>授權 MCP 應用程式</h1><p>{WebUtility.HtmlEncode(actor.UserName)}，是否允許 {WebUtility.HtmlEncode(req.ClientId)} 使用以下權限？</p><p>{(req.HasScope("places.read") ? "讀取景點及每日行程" : "")} {(req.HasScope("places.write") ? "新增、修改景點與相簿封面、上傳圖片" : "")} {(req.HasScope("itinerary.write") ? "編輯行程、提案及個人路線" : "")} {(req.HasScope("itinerary.vote") ? "代表我投票及改票" : "")} {(req.HasScope("itinerary.manage") ? "管理員定案及重開投票" : "")}</p><form method=post action=/connect/authorize>{fields}<input type=hidden name={token.FormFieldName} value='{token.RequestToken}'><button name=decision value=yes>允許</button> <button name=decision value=no>拒絕</button></form>", "text/html; charset=utf-8");
        }
        if (Request.Form["decision"] != "yes") return await FinishAsync(Forbid(Scheme), req.RedirectUri);
        var identity = new ClaimsIdentity(Scheme);
        identity.SetClaim(Claims.Subject, actor.Id.ToString());
        identity.SetScopes(req.GetScopes()); identity.SetResources(resource);
        return await FinishAsync(SignIn(new ClaimsPrincipal(identity), Scheme), req.RedirectUri);
    }

    // Muse continues through several sign-in domains. End the form submission
    // here so the original form-action policy does not block those navigations.
    private async Task<IActionResult> FinishAsync(IActionResult result, string? redirectUri)
    {
        const string muse = "https://agent.meta.ai/api/hatch/oauth/callback";
        if (redirectUri != muse) return result;
        await result.ExecuteResultAsync(ControllerContext);
        if (Response.HasStarted || Response.StatusCode != 302) return new EmptyResult();
        var location = Response.Headers.Location.ToString();
        if (!location.StartsWith(muse + "?", StringComparison.Ordinal)) return new EmptyResult();
        Response.Headers.Remove("Location");
        Response.ContentLength = null;
        Response.StatusCode = StatusCodes.Status200OK;
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
        var link = WebUtility.HtmlEncode(location);
        return Content($"<!doctype html><meta charset=utf-8><meta name=viewport content='width=device-width'><meta http-equiv=refresh content='0;url={link}'><title>返回 Muse</title><p>正在返回 Muse…</p><a href='{link}'>返回 Muse</a>", "text/html; charset=utf-8");
    }
    [IgnoreAntiforgeryToken, HttpPost("/connect/token")]
    public async Task<IActionResult> TokenAsync()
    {
        var principal = (await HttpContext.AuthenticateAsync(Scheme)).Principal!;
        await accounts.RequireAsync(principal);
        return SignIn(principal, Scheme);
    }
}
