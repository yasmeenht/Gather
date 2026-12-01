using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Admin home.</summary>
public class DashboardController : AdminControllerBase
{
    [HttpGet("/pages/admin/dashboard/dashboard.html")]
    public IActionResult Index() => View();

    [HttpGet("/pages/admin/index.html")]
    public IActionResult Start() => RedirectToAction(nameof(Index));
}
