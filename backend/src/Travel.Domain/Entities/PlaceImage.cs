namespace Travel.Domain.Entities;

public class PlaceImage
{
    public Guid Id { get; set; }
    public Guid PlaceId { get; set; }
    public required string StorageKey { get; set; }
    public string MimeType { get; set; } = "image/webp";
    public long SizeBytes { get; set; }
    public int SortOrder { get; set; }
    public string AltText { get; set; } = "";
    public bool IsCover { get; set; }
    public Guid UploadedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
