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

    [HttpGet("albums/{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct) =>
        (await albums.ListAsync(User.UserId(), id, ct)).SingleOrDefault() is { } album ? Ok(album) : NotFound();

    [HttpPost("albums/{id:int}/photos")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Upload(int id, [FromForm] AlbumUpload input, CancellationToken ct)
    {
        if (Request.Form.Files.Count > 1) return Problem(statusCode: 400, detail: "Choose one photo.");
        return Answer(await albums.UploadAsync(User.UserId(), id, input, ct));
    }

    [HttpPost("albums/{id:int}/photos")]
    [Consumes("application/json")]
    public async Task<IActionResult> Share(int id, SharePhotoInput input, CancellationToken ct) =>
        Answer(await albums.ShareAsync(User.UserId(), id, input, ct));

    [HttpPut("photos/{id:int}")]
    public async Task<IActionResult> Edit(int id, AlbumPhotoInput input, CancellationToken ct) =>
        Answer(await albums.EditPhotoAsync(User.UserId(), id, input, ct));

    [HttpDelete("photos/{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        Answer(await albums.DeletePhotoAsync(User.UserId(), id, ct));

    [HttpPut("photos/{id:int}/tags")]
    public async Task<IActionResult> Tags(int id, PhotoTagsInput input, CancellationToken ct) =>
        Answer(await albums.TagsAsync(User.UserId(), id, input, ct));

    [HttpPost("photos/{id:int}/like")]
    public async Task<IActionResult> Like(int id, CancellationToken ct) => Answer(await albums.LikeAsync(User.UserId(), id, ct));

    [HttpPut("albums/{id:int}/order")]
    public async Task<IActionResult> Order(int id, PhotoOrderInput input, CancellationToken ct) =>
        Answer(await albums.OrderAsync(User.UserId(), id, input, ct));

    [HttpPut("albums/{id:int}/style")]
    public async Task<IActionResult> Style(int id, AlbumStyleInput input, CancellationToken ct) =>
        Answer(await albums.StyleAsync(User.UserId(), id, input, ct));

    [HttpPost("photos/{id:int}/report")]
    public async Task<IActionResult> Report(int id, PhotoReportInput input, CancellationToken ct) =>
        Answer(await albums.ReportAsync(User.UserId(), id, input, ct));

    private IActionResult Answer(GalleryResult result) => result.Message is { } message
        ? Problem(statusCode: result.Status, detail: message)
        : result.Data is { } data ? StatusCode(result.Status, data) : StatusCode(result.Status);
}
