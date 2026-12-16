using Xunit;
using System.Net.Http.Json;
using SkiaSharp;
public partial class ApiTests
{
    [Fact]
    public async Task ImagesAsync()
    {
        using var c = await Login();
        var p = await Create(c); var other = await Create(c); Match(c, p);
        var url = "places/" + p.Id + "/images";
        async Task<HttpResponseMessage> Send(byte[] bytes)
        {
            using var body = new MultipartFormDataContent();
            body.Add(new ByteArrayContent(bytes), "file", "file.png"); return await c.PostAsync(url, body);
        }
        Assert.Equal(415, (int)(await Send([1, 2, 3])).StatusCode);
        Assert.Equal(413, (int)(await Send(new byte[10485761])).StatusCode);
        using var bitmap = new SKBitmap(30, 30);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 90);
        var value = await Body(await Send(data.ToArray()));
        Assert.NotEqual(p.Version, value.Version);
        var image = value.Images.Single(); Assert.True(image.IsCover);
        Match(c, value);
        var path = url + "/" + image.Id;
        Assert.Equal("image/webp", (await c.GetAsync(path)).Content.Headers.ContentType!.MediaType);
        Match(c, other); Assert.Equal(404, (int)(await c.DeleteAsync("places/" + other.Id + "/images/" + image.Id)).StatusCode);
        Match(c, value); var edit = await Body(await c.PatchAsJsonAsync(path, new { altText = "大阪" })); Match(c, edit);
        Assert.Empty((await Body(await c.DeleteAsync(path))).Images);
    }
}
