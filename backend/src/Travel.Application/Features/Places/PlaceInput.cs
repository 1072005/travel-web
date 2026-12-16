using Travel.Domain.Entities;
using FluentValidation;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace Travel.Application;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record PlaceInput(string Name = "", string Category = "", string? Description = null, string? Address = null, double? Latitude = null, double? Longitude = null, string? MapUrl = null, string? WebsiteUrl = null, decimal? EstimatedCost = null, string? Currency = null, int? DurationMinutes = null, string? OpeningHoursNote = null, string Status = "Proposed")
{
    public static PlaceInput From(Place p) => new(p.Name, p.Category, p.Description, p.Address, p.Latitude, p.Longitude, p.MapUrl, p.WebsiteUrl, p.EstimatedCost, p.Currency, p.DurationMinutes, p.OpeningHoursNote, p.Status);
    public void Apply(Place p)
    {
        p.Name = Name;
        p.Category = Category;
        p.Description = Description;
        p.Address = Address;
        p.Latitude = Latitude;
        p.Longitude = Longitude;
        p.MapUrl = MapUrl;
        p.WebsiteUrl = WebsiteUrl;
        p.EstimatedCost = EstimatedCost;
        p.Currency = Currency;
        p.DurationMinutes = DurationMinutes;
        p.OpeningHoursNote = OpeningHoursNote;
        p.Status = Status;
    }
}
public class PlaceValidator : AbstractValidator<PlaceInput>
{
    static readonly HashSet<string> Codes = CultureInfo.GetCultures(CultureTypes.SpecificCultures).Select(c => { try { return new RegionInfo(c.Name).ISOCurrencySymbol; } catch { return ""; } }).Where(c => c.Length == 3).ToHashSet();
    static bool Link(string? s) => s == null || s.Length <= 2048 && Uri.TryCreate(s, UriKind.Absolute, out var url) && url.Scheme is "https" or "http" && url.UserInfo == "";
    public PlaceValidator()
    {
        RuleFor(p => p.Name).NotEmpty().MaximumLength(200);
        RuleFor(p => p.Category).Must(c => c is "景點" or "餐廳" or "購物" or "住宿" or "交通" or "運動" or "其他");
        RuleFor(p => p.Status).Must(c => c is "Proposed" or "Confirmed" or "Visited" or "Skipped");
        RuleFor(p => p.Address).MaximumLength(500);
        RuleFor(p => p.Description).MaximumLength(4000);
        RuleFor(p => p.OpeningHoursNote).MaximumLength(1000);
        RuleFor(p => p.MapUrl).Must(Link); RuleFor(p => p.WebsiteUrl).Must(Link);
        RuleFor(p => p.Latitude).InclusiveBetween(-90, 90); RuleFor(p => p.Longitude).InclusiveBetween(-180, 180);
        RuleFor(p => p.EstimatedCost).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
        RuleFor(p => p.Currency).Must((p, c) => c == null ? p.EstimatedCost == null : Codes.Contains(c));
        RuleFor(p => p.DurationMinutes).GreaterThan(0);
    }
}
public record ImageView(Guid Id, string AltText, bool IsCover, int SortOrder);
public record PlaceView(Guid Id, PlaceInput Data, string Version, DateTimeOffset UpdatedAt, ImageView[] Images, string? Editor = null)
{
    public static PlaceView From(Place p) => new(p.Id, PlaceInput.From(p), Convert.ToBase64String(p.RowVersion), p.UpdatedAt, p.Images.OrderBy(i => i.SortOrder).Select(i => new ImageView(i.Id, i.AltText, i.IsCover, i.SortOrder)).ToArray());
}
