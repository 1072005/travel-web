namespace Travel.Application;

public interface IImageStorage
{
    Task<(string Key, long Size)> WriteAsync(Stream input, CancellationToken ct);
    Stream Open(string key);
    void Remove(string key);
}
