using MasterpieceMVC.Models.ViewModels.Admin;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Admin;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Reported photos, rooms and listings.</summary>
public class ReportsController(ReportService reports, AdminDashboardService dashboard) : AdminControllerBase
{
    private const int PageSize = 8;

    [HttpGet]
    public async Task<IActionResult> Index(string? status, CancellationToken token, int page = 1) =>
        View(new ReportsPage(status, (await dashboard.WaitingAsync(token)).Reports, await reports.ListAsync(status, page, PageSize, token)));

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken token) =>
        await reports.FindAsync(id, token) is { } report ? PartialView("_Details", report) : NotFound();

    /// <summary>An AI suggestion how urgent a report is. It never acts. No suggestion: an empty answer (204).</summary>
    [HttpGet]
    public async Task<IActionResult> Triage(int id, [FromServices] ReportTriage triage, CancellationToken token) =>
        await triage.SuggestAsync(id, User.UserId(), token) is not { } suggestion ? NotFound()
            : suggestion.Severity is null ? NoContent() : PartialView("_Triage", suggestion);

    /// <summary>decision: "dismiss" keeps the content, "remove" takes it away.</summary>
    [HttpGet]
    public IActionResult Resolve(int id, string decision) => PartialView("_Confirm", new ConfirmDialog("Resolve report",
        decision == "dismiss" ? "Dismiss this report and keep the content?" : "Remove the reported content?"));

    [HttpPost, ActionName("Resolve")]
    public async Task<IActionResult> SaveResolve(int id, string decision, CancellationToken token) =>
        Finish(await reports.ResolveAsync(id, decision, User.UserId(), token), "Report resolved");
}
