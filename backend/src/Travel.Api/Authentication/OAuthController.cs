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
        if (req.GetResources().Any(r => r != resource) || !req.GetScopes().Any(s => s is "places.read" or "places.write")) return BadRequest();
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
            return Content($"<!doctype html><meta charset=utf-8><meta name=viewport content='width=device-width'><title>漫遊授權</title><h1>授權 MCP 應用程式</h1><p>{WebUtility.HtmlEncode(actor.UserName)}，是否允許 {WebUtility.HtmlEncode(req.ClientId)} 使用以下權限？</p><p>{(req.HasScope("places.read") ? "讀取景點" : "")} {(req.HasScope("places.write") ? "新增、修改景點" : "")}</p><form method=post action=/connect/authorize>{fields}<input type=hidden name={token.FormFieldName} value='{token.RequestToken}'><button name=decision value=yes>允許</button> <button name=decision value=no>拒絕</button></form>", "text/html; charset=utf-8");
        }
        if (Request.Form["decision"] != "yes") return Forbid(Scheme);
        var identity = new ClaimsIdentity(Scheme);
        identity.SetClaim(Claims.Subject, actor.Id.ToString());
        identity.SetScopes(req.GetScopes()); identity.SetResources(resource);
        return SignIn(new ClaimsPrincipal(identity), Scheme);
    }
    [IgnoreAntiforgeryToken, HttpPost("/connect/token")]
    public async Task<IActionResult> TokenAsync()
    {
        var principal = (await HttpContext.AuthenticateAsync(Scheme)).Principal!;
        await accounts.RequireAsync(principal);
        return SignIn(principal, Scheme);
    }
}
