namespace Travel.Domain.Entities;

public class Place
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string? Description { get; set; }
    public string? Address { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? MapUrl { get; set; }
    public string? WebsiteUrl { get; set; }
    public decimal? EstimatedCost { get; set; }
    public string? Currency { get; set; }
    public int? DurationMinutes { get; set; }
    public string? OpeningHoursNote { get; set; }
    public string Status { get; set; } = "Proposed";
    public Guid CreatedBy { get; set; }
    public Guid UpdatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public List<PlaceImage> Images { get; set; } = [];
    public void NormalizeImages(Guid? cover = null)
    {
        var sorted = Images.OrderBy(i => i.SortOrder).ToList();
        cover ??= sorted.FirstOrDefault(i => i.IsCover)?.Id ?? sorted.FirstOrDefault()?.Id;
        for (int i = 0; i < sorted.Count; i++) { sorted[i].SortOrder = i; sorted[i].IsCover = sorted[i].Id == cover; }
    }
}
