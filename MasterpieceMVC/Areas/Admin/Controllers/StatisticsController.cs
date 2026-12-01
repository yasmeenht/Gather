using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Site statistics.</summary>
public class StatisticsController : AdminControllerBase
{
    [HttpGet("/pages/admin/statistics/statistics.html")]
    public IActionResult Index() => View();
}
