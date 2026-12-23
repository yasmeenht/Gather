using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Admin;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Partner applications and workspaces.</summary>
public class PartnersController(PartnerApplicationService applications, AdminPartnerModeration moderation) : AdminControllerBase
{
    [HttpGet("/pages/admin/partners/partners.html")]
    public IActionResult Index() => View();

    [HttpGet("/admin/api/partner-applications")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Applications(CancellationToken token) =>
        Ok(await applications.ListAsync(token));

    [HttpGet("/admin/api/partner-applications/{id:int}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Application(int id, CancellationToken token) =>
        await applications.DetailsAsync(id, token) is { } result ? Ok(result) : NotFound();

    [HttpPost("/admin/api/partner-applications/{id:int}/approve")]
    public async Task<IActionResult> Approve(int id, CancellationToken token) =>
        Answer(await applications.DecideAsync(id, User.UserId(), true, null, token));

    [HttpPost("/admin/api/partner-applications/{id:int}/reject")]
    public async Task<IActionResult> Reject(int id, [FromBody] RejectApplication? request, CancellationToken token) =>
        Answer(await applications.DecideAsync(id, User.UserId(), false, request?.Reason, token));

    [HttpGet("/admin/api/partners")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Directory(string? q, CancellationToken token, int page = 1, int size = 25) =>
        await moderation.ListAsync(User.UserId(), q, page, size, token) is { } result ? Ok(result) : Forbid();

    [HttpGet("/admin/api/partners/{id:int}/listings")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Listings(int id, CancellationToken token, int page = 1, int size = 25) =>
        await moderation.ListingsAsync(User.UserId(), id, page, size, token) is { } result ? Ok(result) : Forbid();

    [HttpPost("/admin/api/partners/{id:int}/status")]
    public async Task<IActionResult> SetStatus(int id, [FromBody] AdminStatusInput? input, CancellationToken token) =>
        input is null ? BadRequest() : ModerationAnswer(await moderation.SetStatusAsync(User.UserId(), id, input, token));

    [HttpPost("/admin/api/partners/{partnerId:int}/listings/{listingId:int}/hide")]
    public async Task<IActionResult> HideListing(int partnerId, int listingId, [FromBody] RejectApplication? input, CancellationToken token) =>
        ModerationAnswer(await moderation.HideListingAsync(User.UserId(), partnerId, listingId, input?.Reason, token));

    [HttpPost("/admin/api/partners/{partnerId:int}/listings/{listingId:int}/restore")]
    public async Task<IActionResult> RestoreListing(int partnerId, int listingId, [FromBody] RejectApplication? input, CancellationToken token) =>
        ModerationAnswer(await moderation.RestoreListingAsync(User.UserId(), partnerId, listingId, input?.Reason, token));

    private IActionResult ModerationAnswer(AdminDecision result) => result.StatusCode switch
    {
        204 => NoContent(),
        403 => Forbid(),
        404 => NotFound(),
        _ => Problem(statusCode: result.StatusCode, detail: result.Message)
    };

    private IActionResult Answer(RoomResult result) => result.Outcome switch
    {
        RoomOutcome.Ok => NoContent(),
        RoomOutcome.NotFound => NotFound(),
        _ => Problem(statusCode: 400, detail: result.Message)
    };

    public sealed record RejectApplication(string? Reason);
}
