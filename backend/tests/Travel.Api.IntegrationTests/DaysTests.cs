using Xunit;
using System.Net.Http.Json;
using System.Text.Json;
using Travel.Application;
public partial class ApiTests
{
    [Fact]
    public async Task DaysAsync()
    {
        using var c = await Login(); var a = await Create(c); var b = await Create(c);
        var date = new DateOnly(2100, 1, 1).AddDays(Random.Shared.Next(90000));
        string url = "itinerary/" + date.ToString("yyyy-MM-dd");
        StopInput Stop(PlaceView place) => new(place.Id, new(9, 0), new(10, 0), "步行");
        async Task<DayView> Read()
        {
            var doc = await c.GetFromJsonAsync<JsonElement>("itinerary");
            return doc.GetProperty("days").Deserialize<DayView[]>(JsonSerializerOptions.Web)!.Single(d => d.LocalDate == date);
        }
        var data = new DayInput("第一天", [Stop(a), Stop(b)]);
        (await c.PutAsJsonAsync(url, data)).EnsureSuccessStatusCode();
        var day = await Read();
        Assert.Equal(a.Id, day.Items[0].Place.Id);
        data.Items.Reverse(); c.DefaultRequestHeaders.IfMatch.ParseAdd("\"" + day.Version + "\"");
        (await c.PutAsJsonAsync(url, data)).EnsureSuccessStatusCode();
        Assert.Equal(412, (int)(await c.DeleteAsync(url)).StatusCode);
        day = await Read(); Assert.Equal(b.Id, day.Items[0].Place.Id);
        c.DefaultRequestHeaders.IfMatch.Clear(); c.DefaultRequestHeaders.IfMatch.ParseAdd("\"" + day.Version + "\"");
        (await c.DeleteAsync(url)).EnsureSuccessStatusCode();
    }
}
