using MasterpieceMVC.Services.Admin;
using MasterpieceMVC.Services.Accounts;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

[ApiController]
[Route("admin/api/users")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminUsersApiController(AdminUserService service) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(string? q, string? status, int page = 1, int size = 8,
        CancellationToken cancellationToken = default) =>
        Ok(await service.ListAsync(q, status, page, size, cancellationToken));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Detail(int id, CancellationToken cancellationToken) =>
        await service.FindAsync(id, cancellationToken) is { } detail ? Ok(detail) : NotFound();

    [HttpPost("{id:int}/status")]
    public async Task<IActionResult> Moderate(int id, [FromBody] AdminStatusInput input, CancellationToken cancellationToken)
    {
        var result = await service.ChangeStatusAsync(id, User.UserId(), input, cancellationToken);
        return result.Message is { } message
            ? Problem(detail: message, statusCode: result.StatusCode)
            : StatusCode(result.StatusCode);
    }
}
