using Travel.Application;
using Microsoft.AspNetCore.Mvc;
namespace Travel.Api.Controllers;

[ApiController, Route("api/v1/itinerary")]
public class ItineraryController(ItineraryService service, IConfiguration config) : ControllerBase
{
    [HttpGet] public async Task<object> ListAsync(CancellationToken ct) => new { days = await service.ListAsync(User, ct), title = config["ItineraryTitle"] ?? "共用行程", googleKey = config["GoogleMapsBrowserKey"] ?? "" };
    string Version => Request.Headers.IfMatch.ToString().Trim('"');
    [HttpPut("{date}")] public Task SaveAsync(DateOnly date, DayInput body, CancellationToken ct) => service.WriteAsync(User, date, Version, body, ct);
    [HttpDelete("{date}")] public Task DeleteAsync(DateOnly date, CancellationToken ct) => service.WriteAsync(User, date, Version, null, ct);
}
