using MasterpieceMVC.Models.ViewModels.Admin;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Admin;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

[ApiController]
[Route("admin/api/places")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminPlacesApiController(AdminPlaceService service) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(string? q, string? status, int page = 1, int size = 8, CancellationToken ct = default) =>
        Ok(await service.ListAsync(q, status, page, size, ct));

    [HttpGet("cities")]
    public async Task<IActionResult> Cities(CancellationToken ct) => Ok(await service.CitiesAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create(PlaceInput input, CancellationToken ct) =>
        Answer(await service.SaveAsync(null, User.UserId(), input, ct));

    [HttpPost("{id:int}")]
    public async Task<IActionResult> Edit(int id, PlaceInput input, CancellationToken ct) =>
        Answer(await service.SaveAsync(id, User.UserId(), input, ct));

    [HttpPost("{id:int}/status")]
    public async Task<IActionResult> Status(int id, AdminStatusInput input, CancellationToken ct) =>
        Answer(await service.StatusAsync(id, input.Status, User.UserId(), ct));

    private IActionResult Answer(AdminDecision result) => result.Message is { } message
        ? Problem(detail: message, statusCode: result.StatusCode) : StatusCode(result.StatusCode);
}

[ApiController]
[Route("admin/api/reports")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminReportsApiController(ReportService service) : AdminControllerBase
{
    public sealed record ResolveReportInput(string? Action);

    [HttpGet]
    public async Task<IActionResult> List(string? status, int page = 1, int size = 8, CancellationToken ct = default) =>
        Ok(await service.ListAsync(status, page, size, ct));

    /// <summary>Q9: an AI severity suggestion for one report. It never acts; 404 for an unknown report.</summary>
    [HttpGet("{id:int}/triage")]
    public async Task<IActionResult> Triage(int id, [FromServices] ReportTriage triage, CancellationToken ct) =>
        await triage.SuggestAsync(id, User.UserId(), ct) is { } suggestion ? Ok(suggestion) : NotFound();

    [HttpPost("{id:int}/resolve")]
    public async Task<IActionResult> Resolve(int id, ResolveReportInput input, CancellationToken ct)
    {
        var result = await service.ResolveAsync(id, input.Action, User.UserId(), ct);
        return result.Message is { } message ? Problem(detail: message, statusCode: result.StatusCode) : StatusCode(result.StatusCode);
    }
}

[ApiController]
[Route("admin/api/dashboard")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminDashboardApiController(AdminDashboardService service) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) => Ok(await service.GetAsync(ct));
}
