using System.Text.Json;
using Travel.Application;

namespace Travel.Api;

public record Leg(int From, int To, int GapMinutes, double? Km = null, int? Minutes = null)
{
    public bool? TooShort => Minutes.HasValue ? Minutes > GapMinutes : null;
}
public record Estimate(string Source, Leg[] Legs, double? Km = null, int? Minutes = null);
public class RouteEstimates(HttpClient client)
{
    public async Task<Estimate> Calculate(Plan plan, PlanRoute route, bool driving, CancellationToken ct)
    {
        var stops = route.Stops.Select(i => {
            var s = plan.Slots.Single(s => s.Id == i.SlotId);
            return (s.Start, s.End, Place: s.Options.Single(o => o.Id == i.CandidateId).Place.Data);
        }).ToArray();
        var legs = stops.Skip(1).Select((s, i) => new Leg(i + 1, i + 2,
            (int)(s.Start.ToTimeSpan() - stops[i].End.ToTimeSpan()).TotalMinutes)).ToArray();
        if (!driving || legs.Length == 0) return new("未計算", legs);
        if (stops.Any(s => s.Place.Latitude == null || s.Place.Longitude == null)) return new("缺少座標", legs);
        var points = string.Join(";", stops.Select(s => FormattableString.Invariant($"{s.Place.Longitude},{s.Place.Latitude}")));
        try
        {
            using var doc = await client.GetFromJsonAsync<JsonDocument>("route/v1/driving/" + points + "?overview=false", ct);
            if (doc == null || !doc.RootElement.TryGetProperty("routes", out var routes) || routes.GetArrayLength() == 0)
                return new("未取得道路資料", legs);
            var r = routes[0];
            if (r.GetProperty("legs").GetArrayLength() != legs.Length) return new("路段不完整", legs);
            static double Km(JsonElement e) => Math.Round(e.GetProperty("distance").GetDouble() / 1000, 1);
            static int Minutes(JsonElement e) => (int)Math.Ceiling(e.GetProperty("duration").GetDouble() / 60);
            return new("OSRM", r.GetProperty("legs").EnumerateArray().Select((e,i) =>
                legs[i] with { Km = Km(e), Minutes = Minutes(e) }).ToArray(), Km(r), Minutes(r));
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return new("道路查詢失敗", legs);
        }
    }
}
