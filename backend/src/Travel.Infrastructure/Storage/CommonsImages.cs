using Travel.Application;
namespace Travel.Infrastructure.Storage;

public sealed class CommonsImages(HttpClient client) : ICommonsImages
{
    public async Task<byte[]> DownloadAsync(Uri uri, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (!response.IsSuccessStatusCode) throw new Fault(422, "無法下載 Commons 圖片，請確認直連或改傳 Base64");
            if (response.Content.Headers.ContentLength > McpImageService.MaxBytes) throw new Fault(413, "圖片超過 10 MB");
            await using var input = await response.Content.ReadAsStreamAsync(deadline.Token);
            using var result = new MemoryStream();
            var buffer = new byte[81920];
            int count;
            while ((count = await input.ReadAsync(buffer, deadline.Token)) > 0)
            {
                if (result.Length + count > McpImageService.MaxBytes) throw new Fault(413, "圖片超過 10 MB");
                result.Write(buffer, 0, count);
            }
            return result.ToArray();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new Fault(504, "圖片下載逾時"); }
        catch (Exception e) when (e is HttpRequestException or IOException) { throw new Fault(502, "無法讀取 Commons 圖片"); }
    }
}
