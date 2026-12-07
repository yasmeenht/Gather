using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Partner applications and workspaces.</summary>
public class PartnersController(PartnerApplicationService applications) : AdminControllerBase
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

    private IActionResult Answer(RoomResult result) => result.Outcome switch
    {
        RoomOutcome.Ok => NoContent(),
        RoomOutcome.NotFound => NotFound(),
        _ => Problem(statusCode: 400, detail: result.Message)
    };

    public sealed record RejectApplication(string? Reason);
}
