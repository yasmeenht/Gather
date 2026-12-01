using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>The member dashboard.</summary>
public class DashboardController : Controller
{
    [HttpGet("/pages/dashboard/dashboard.html")]
    public IActionResult Index() => View();
}
