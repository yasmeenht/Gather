using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Reported content.</summary>
public class ReportsController : AdminControllerBase
{
    [HttpGet("/pages/admin/reports/reports.html")]
    public IActionResult Index() => View();
}
