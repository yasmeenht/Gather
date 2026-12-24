using MasterpieceMVC.Models.ViewModels.Memories;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Memories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers.Api;

[Authorize]
[ApiController]
[Route("api")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class MemoriesApiController(AlbumService albums) : ControllerBase
{
    [HttpGet("albums")]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await albums.ListAsync(User.UserId(), null, ct));

    [HttpPost("albums/{id:int}/photos")]
    [Consumes("application/json")]
    public async Task<IActionResult> Share(int id, SharePhotoInput input, CancellationToken ct) =>
        Answer(await albums.ShareAsync(User.UserId(), id, input, ct));

    private IActionResult Answer(GalleryResult result) => result.Message is { } message
        ? Problem(statusCode: result.Status, detail: message)
        : StatusCode(result.Status);
}
