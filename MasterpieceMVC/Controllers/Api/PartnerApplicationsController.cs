using MasterpieceMVC.Models;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers.Api;

[ApiController]
[Authorize]
[Route("api/partner-applications")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class PartnerApplicationsController(PartnerApplicationService applications) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<IActionResult> Mine(CancellationToken token) =>
        Ok(new { application = await applications.MineAsync(User.UserId(), token), cities = await applications.CitiesAsync(token) });

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> Submit([FromForm] PartnerApplicationForm form, CancellationToken token) =>
        Answer(await applications.SubmitAsync(User.UserId(), form, Request.Form.Files, token));

    [HttpPost("{id:int}/proofs/{kind}")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<IActionResult> Upload(int id, string kind, IFormFile file, CancellationToken token) =>
        Answer(await applications.UploadAsync(id, User.UserId(), kind, file, token));

    [HttpGet("proofs/{id:int}")]
    public async Task<IActionResult> Download(int id, CancellationToken token)
    {
        var proof = await applications.DownloadAsync(id, User.UserId(), User.IsInRole(AppRoles.Admin), token);
        if (proof is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(proof.Path, proof.ContentType, proof.Name);
    }

    private IActionResult Answer(RoomResult result) => result.Outcome switch
    {
        RoomOutcome.Ok => NoContent(),
        RoomOutcome.NotFound => NotFound(),
        RoomOutcome.Conflict => Problem(statusCode: 409, detail: result.Message),
        _ => Problem(statusCode: 400, detail: result.Message)
    };
}
