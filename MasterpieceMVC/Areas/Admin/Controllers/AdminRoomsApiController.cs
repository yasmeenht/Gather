using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Admin;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

[ApiController]
[Route("admin/api/rooms")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminRoomsApiController(AdminRoomService service) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(string? q, string? status, DateOnly? from, int page = 1, int size = 8,
        CancellationToken cancellationToken = default) =>
        Ok(await service.ListAsync(q, status, from, page, size, cancellationToken));


    [HttpPost("{id:int}/moderation")]
    public async Task<IActionResult> Moderate(int id, [FromBody] AdminStatusInput input, CancellationToken cancellationToken)
    {
        var result = await service.ModerateAsync(id, input, User.UserId(), cancellationToken);
        return result.Message is { } message
            ? Problem(detail: message, statusCode: result.StatusCode)
            : StatusCode(result.StatusCode);
    }
}
