using MasterpieceMVC.Services.Admin;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Admin home.</summary>
public class DashboardController(AdminDashboardService dashboard) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken token) => View(await dashboard.GetAsync(token));
}
