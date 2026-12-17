using Travel.Domain.Entities;
using System.Security.Claims;
namespace Travel.Application;

public record ImageChange(string? AltText, bool? IsCover, int? SortOrder);
public class PlaceImageService(IAccounts accounts, PlaceService places, IImageStorage files, IPlaces store)
{
    static PlaceImage Lookup(Place p, Guid id) => p.Images.SingleOrDefault(i => i.Id == id) ?? throw new Fault(404, "找不到圖片");
    public async Task<Stream> OpenAsync(ClaimsPrincipal user, Guid id, Guid image, CancellationToken ct)
    {
        await places.ReadAsync(user);
        return files.Open(Lookup(await places.FindAsync(id, false, ct), image).StorageKey);
    }
    public async Task<PlaceView> UploadAsync(ClaimsPrincipal user, Guid id, string version, Stream input, long size, string? alt, CancellationToken ct, bool makeCover = false)
    {
        await accounts.RequireAsync(user);
        if (size > 10485760) throw new Fault(413, "檔案超過 10 MB");
        if (alt?.Length > 250) throw new Fault(400, "圖片說明過長");
        var (key, length) = await files.WriteAsync(input, ct);
        try
        {
            return await places.WriteAsync(user, id, version, null, "upload", ct, image: (p, actor) =>
            {
                if (p.Images.Count >= 10) throw new Fault(409, "每個景點最多 10 張");
                var imageId = Guid.NewGuid();
                var photo = new PlaceImage { Id = imageId, PlaceId = id, StorageKey = key, SizeBytes = length, UploadedBy = actor, AltText = alt ?? "", SortOrder = p.Images.Count };
                p.Images.Add(photo);
                store.AddImage(photo);
                p.NormalizeImages(makeCover ? imageId : null);
            });
        }
        catch { files.Remove(key); throw; }
    }
    public async Task<PlaceView> ChangeAsync(ClaimsPrincipal user, Guid id, Guid image, string version, ImageChange? change, CancellationToken ct)
    {
        string? removed = null;
        var value = await places.WriteAsync(user, id, version, null, change == null ? "remove-image" : "edit-image", ct, image: (p, _) =>
        {
            var item = Lookup(p, image);
            if (change == null) { removed = item.StorageKey; p.Images.Remove(item); }
            else
            {
                if (change.AltText?.Length > 250) throw new Fault(400, "圖片說明過長");
                item.AltText = change.AltText ?? item.AltText;
                if (change.SortOrder is int index)
                {
                    if (index < 0 || index >= p.Images.Count) throw new Fault(400, "順序超出範圍");
                    var list = p.Images.OrderBy(i => i.SortOrder).ToList(); list.Remove(item); list.Insert(index, item);
                    for (int i = 0; i < list.Count; i++) list[i].SortOrder = i;
                }
            }
            p.NormalizeImages(change?.IsCover == true ? image : null);
        });
        if (removed != null) try { files.Remove(removed); } catch (IOException) {/* orphan sweep retries */}
        return value;
    }
}
