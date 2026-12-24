using MasterpieceMVC.Models.ViewModels.Admin;
using MasterpieceMVC.Services.Admin;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Site statistics, and how the AI did in the last 7 days.</summary>
public class StatisticsController(AdminDashboardService dashboard, AiHealthService aiHealth) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken token) =>
        View(new StatisticsPage(await dashboard.GetAsync(token), await aiHealth.SummaryAsync(DateTime.UtcNow, token)));
}
