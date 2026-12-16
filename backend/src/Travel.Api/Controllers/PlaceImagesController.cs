using Microsoft.AspNetCore.Mvc;
using Travel.Application;
namespace Travel.Api.Controllers;

[ApiController, Route("api/v1/places/{id:guid}/images")]
public class PlaceImagesController(PlaceImageService service) : ControllerBase
{
    string Version => Request.Headers.IfMatch.ToString().Trim('"');
    [HttpGet("{image:guid}"), ResponseCache(NoStore = true)] public async Task<IActionResult> GetAsync(Guid id, Guid image, CancellationToken ct) => File(await service.OpenAsync(User, id, image, ct), "image/webp");
    [HttpPost, RequestSizeLimit(11534336)]
    public async Task<IActionResult> UploadAsync(Guid id, IFormFile file, [FromForm] string? altText, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        var value = await service.UploadAsync(User, id, Version, stream, file.Length, altText, ct);
        Response.Headers.ETag = $"\"{value.Version}\""; return StatusCode(201, value);
    }
    [HttpPatch("{image:guid}")] public Task<PlaceView> UpdateAsync(Guid id, Guid image, ImageChange body, CancellationToken ct) => service.ChangeAsync(User, id, image, Version, body, ct);
    [HttpDelete("{image:guid}")] public Task<PlaceView> DeleteAsync(Guid id, Guid image, CancellationToken ct) => service.ChangeAsync(User, id, image, Version, null, ct);
}
