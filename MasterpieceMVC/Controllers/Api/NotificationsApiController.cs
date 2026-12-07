using MasterpieceMVC.Models.ViewModels.Requests;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Requests;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers.Api;

[ApiController]
[Authorize]
[Route("api/notifications")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NotificationsApiController(NotificationService notifications) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken token) =>
        Ok(await notifications.ListAsync(User.UserId(), token));

    [HttpGet("count")]
    public async Task<IActionResult> Count(CancellationToken token) =>
        Ok(new { count = await notifications.CountAsync(User.UserId(), token) });

    [HttpPost("read")]
    public async Task<IActionResult> Read(ReadNotificationsInput input, CancellationToken token) =>
        await notifications.ReadAsync(User.UserId(), input.Id, token) ? NoContent() : NotFound();
}
