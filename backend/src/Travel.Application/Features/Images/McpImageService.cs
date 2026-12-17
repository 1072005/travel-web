using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
namespace Travel.Application;

public interface ICommonsImages
{
    Task<byte[]> DownloadAsync(Uri uri, CancellationToken ct);
}

public class McpImageService(IAccounts accounts, IPlaces store, PlaceImageService images, ICommonsImages commons)
{
    public const int MaxBytes = 10 * 1024 * 1024;
    const string Tool = "upload_place_image";

    static byte[] Decode(string text)
    {
        if (text.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            var comma = text.IndexOf(',');
            if (comma < 0 || text[..comma].ToLowerInvariant() is not
                ("data:image/png;base64" or "data:image/jpeg;base64" or "data:image/webp;base64"))
                throw new Fault(415, "僅支援 JPEG、PNG、WebP 圖片");
            text = text[(comma + 1)..];
        }
        if (text.Length > (MaxBytes + 2) / 3 * 4) throw new Fault(413, "圖片超過 10 MB");
        try { return Convert.FromBase64String(text); }
        catch (FormatException) { throw new Fault(400, "圖片 Base64 格式不正確"); }
    }

    static Uri CommonsUri(string link)
    {
        if (link.Length > 2048 || !Uri.TryCreate(link, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || uri.Host != "upload.wikimedia.org" ||
            !uri.IsDefaultPort || uri.UserInfo != "" || uri.Query != "" || uri.Fragment != "" ||
            !uri.AbsolutePath.StartsWith("/wikipedia/commons/", StringComparison.Ordinal) ||
            Path.GetExtension(uri.AbsolutePath).ToLowerInvariant() is not (".jpg" or ".jpeg" or ".png" or ".webp"))
            throw new Fault(400, "請使用 https://upload.wikimedia.org/wikipedia/commons/ 下的圖片直連");
        return uri;
    }

    public async Task<PlaceView> UploadAsync(ClaimsPrincipal user, Guid id, string version, string requestId,
        string? base64, string? url, string alt, bool cover, CancellationToken ct)
    {
        var actor = await accounts.RequireAsync(user);
        if (string.IsNullOrWhiteSpace(requestId) || requestId.Length > 100) throw new Fault(400, "請提供 request_id");
        if (string.IsNullOrWhiteSpace(base64) == string.IsNullOrWhiteSpace(url)) throw new Fault(400, "請提供圖片內容或 Commons 網址，兩者擇一");
        if (alt == null || alt.Length > 250) throw new Fault(400, "圖片說明限 250 字");
        var uri = string.IsNullOrWhiteSpace(url) ? null : CommonsUri(url);
        var bytes = uri == null ? Decode(base64!) : null;
        var source = uri?.AbsoluteUri ?? Convert.ToHexString(SHA256.HashData(bytes!));
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { id, source, alt, cover })));
        var replay = await store.ReplayAsync(actor.Id, requestId, ct);
        if (replay != null && (replay.ToolName != Tool || replay.PayloadHash != hash))
            throw new Fault(409, "request_id 已用於不同資料");
        var place = await store.FindAsync(id, false, ct) ?? throw new Fault(404, "找不到景點");
        if (replay != null) return PlaceView.From(place);
        if (string.IsNullOrEmpty(version)) throw new Fault(428, "請先查詢景點版本");
        if (Convert.ToBase64String(place.RowVersion) != version) throw new Fault(412, "景點已變更，請重新查詢");
        if (place.Images.Count >= 10) throw new Fault(409, "每個景點最多 10 張");
        bytes ??= await commons.DownloadAsync(uri!, ct);
        using var stream = new MemoryStream(bytes, writable: false);
        // The scoped place repository commits the receipt with the image and audit log.
        store.Remember(new(Guid.NewGuid(), actor.Id, requestId, Tool, hash, JsonSerializer.Serialize(new { id }), DateTimeOffset.UtcNow));
        return await images.UploadAsync(user, id, version, stream, bytes.Length, alt, ct, cover);
    }
}
