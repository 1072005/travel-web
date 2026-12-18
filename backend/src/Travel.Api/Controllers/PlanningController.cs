using Microsoft.AspNetCore.Mvc;
using Travel.Application;
namespace Travel.Api.Controllers;

[ApiController, Route("api/v1/planning/{date}")]
public class PlanningController(PlanningService service) : ControllerBase
{
    [HttpGet, ResponseCache(NoStore = true)]
    public Task<Plan> Read(DateOnly date, CancellationToken ct) => service.ReadAsync(User, date, ct);

    [HttpPost("estimate")]
    public async Task<Estimate> EstimateRoute(DateOnly date, string key, [FromServices] RouteEstimates estimates, CancellationToken ct)
    {
        var plan = await service.ReadAsync(User, date, ct);
        var route = plan.Routes.SingleOrDefault(r => r.Key == key) ?? throw new Fault(404, "找不到路線");
        return await estimates.Calculate(plan, route, true, ct);
    }

    [HttpPost]
    public async Task<Plan> Save(DateOnly date, SlotCommand body, CancellationToken ct)
    {
        await service.ChangeAsync(User, date, body, ct);
        return await service.ReadAsync(User, date, ct);
    }
}
