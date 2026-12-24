using MasterpieceMVC.Services.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Admin home.</summary>
public class DashboardController(AdminDashboardService dashboard) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken token) => View(await dashboard.GetAsync(token));

    /// <summary>Old ".html" addresses in emails and bookmarks lead to the new pages for good (301).</summary>
    [HttpGet("/pages/admin/index.html")]
    [HttpGet("/pages/admin/{folder:regex(^(dashboard|users|rooms|places|reports|partners|statistics|settings)$)}/{file}.html")]
    public IActionResult OldAddress(string? folder) => RedirectPermanent(
        QueryHelpers.AddQueryString(folder is null or "dashboard" ? "/Admin" : "/Admin/" + char.ToUpperInvariant(folder[0]) + folder[1..], Request.Query));
}
