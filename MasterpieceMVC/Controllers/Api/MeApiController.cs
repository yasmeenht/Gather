using MasterpieceMVC.Models.ViewModels.Account;
using MasterpieceMVC.Services.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers.Api;

[Authorize]
[ApiController]
[Route("api/me")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class MeApiController(ProfileService profile) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        await profile.GetAsync(User.UserId(), ct) is { } data ? Ok(data) : NotFound();

    [HttpGet("tagged-posts")]
    public async Task<IActionResult> Tagged(CancellationToken ct) => Ok(await profile.TaggedAsync(User.UserId(), ct));

    public sealed record PostLikeInput(bool Liked);

    [HttpPost("posts/{id:int}/like")]
    public async Task<IActionResult> Like(int id, PostLikeInput input, CancellationToken ct) =>
        await profile.SetPostLikeAsync(User.UserId(), id, input.Liked, ct) is { } result ? Ok(result) : NotFound();

    [HttpGet("cities")]
    public async Task<IActionResult> Cities(CancellationToken ct) => Ok(await profile.CitiesAsync(ct));

    [HttpGet("places")]
    public async Task<IActionResult> Places(string? q, CancellationToken ct) => Ok(await profile.FindPlacesAsync(q, ct));

    [HttpPut]
    public async Task<IActionResult> Update(ProfileInput input, CancellationToken ct) =>
        Answer(await profile.UpdateAsync(User.UserId(), input, ct));

    [HttpPost("avatar")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadAvatar([FromForm] IFormFile? file, CancellationToken ct)
    {
        if (Request.Form.Files.Count != 1) return Problem(statusCode: 400, detail: "Choose one photo.");
        var (result, url) = await profile.UploadAvatarAsync(User.UserId(), file, ct);
        return url is not null ? Ok(new { avatar = url }) : Answer(result);
    }

    [HttpDelete("avatar")]
    public async Task<IActionResult> DeleteAvatar(CancellationToken ct) =>
        Answer(await profile.DeleteAvatarAsync(User.UserId(), ct));

    [HttpPost("saved-places/{placeId:int}")]
    public async Task<IActionResult> SavePlace(int placeId, CancellationToken ct) =>
        Answer(await profile.SavePlaceAsync(User.UserId(), placeId, ct));

    [HttpDelete("saved-places/{placeId:int}")]
    public async Task<IActionResult> RemovePlace(int placeId, CancellationToken ct)
    {
        await profile.RemovePlaceAsync(User.UserId(), placeId, ct);
        return NoContent();
    }

    [HttpPost("posts")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> AddPost([FromForm] ProfilePhotoInput input, CancellationToken ct)
    {
        if (Request.Form.Files.Count != 1) return Problem(statusCode: 400, detail: "Choose one photo.");
        return Answer(await profile.AddPostAsync(User.UserId(), input, ct));
    }

    [HttpDelete("posts/{id:int}")]
    public async Task<IActionResult> DeletePost(int id, CancellationToken ct) =>
        Answer(await profile.DeletePostAsync(User.UserId(), id, ct));

    [HttpPut("posts/{id:int}")]
    public async Task<IActionResult> UpdateCaption(int id, ProfileCaptionInput input, CancellationToken ct) =>
        Answer(await profile.UpdateCaptionAsync(User.UserId(), id, input.Caption, ct));

    private IActionResult Answer(ProfileResult result) => result.Message is { } message
        ? Problem(detail: message, statusCode: result.Status) : StatusCode(result.Status);
}
