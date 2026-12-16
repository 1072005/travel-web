using Travel.Application;
using SkiaSharp;
namespace Travel.Infrastructure.Storage;

public class LocalImageStorage(string root) : IImageStorage
{
    public async Task<(string Key, long Size)> WriteAsync(Stream input, CancellationToken ct)
    {
        using var stream = new SKManagedStream(input);
        using var decoder = SKCodec.Create(stream);
        if (decoder == null || decoder.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Webp)) throw new Fault(415, "僅支援 JPEG、PNG、WebP");
        if ((long)decoder.Info.Width * decoder.Info.Height > 20000000) throw new Fault(413, "圖片超過兩千萬像素");
        using var bitmap = new SKBitmap(decoder.Info.Width, decoder.Info.Height);
        if (decoder.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success) throw new Fault(415, "圖片解碼失敗");
        using var data = bitmap.Encode(SKEncodedImageFormat.Webp, 88) ?? throw new Fault(415, "圖片轉檔失敗");
        if (data.Size > 10485760) throw new Fault(413, "轉檔後超過限制");
        Directory.CreateDirectory(root);
        var key = Guid.NewGuid().ToString("N") + ".webp";
        try { await File.WriteAllBytesAsync(Path.Combine(root, key), data.ToArray(), ct); return (key, data.Size); }
        catch { Remove(key); throw; }
    }
    public Stream Open(string key) => File.OpenRead(Path.Combine(root, key));
    public void Remove(string key) => File.Delete(Path.Combine(root, key));
}
