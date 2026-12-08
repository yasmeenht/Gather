using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Admin;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

[ApiController]
[Route("admin/api/settings")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminSettingsApiController(SiteSettingsService settings) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) => Ok(await settings.GetAsync(ct));

    [HttpPut]
    public async Task<IActionResult> Put(SiteSettingsData input, CancellationToken ct)
    {
        var result = await settings.SaveAsync(input, User.UserId(), ct);
        return result.Message is { } message ? Problem(detail: message, statusCode: result.StatusCode) : StatusCode(result.StatusCode);
    }
}
