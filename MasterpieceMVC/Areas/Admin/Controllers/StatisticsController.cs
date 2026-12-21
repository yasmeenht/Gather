using MasterpieceMVC.Services.Admin;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Site statistics.</summary>
public class StatisticsController(AiHealthService aiHealth) : AdminControllerBase
{
    [HttpGet("/pages/admin/statistics/statistics.html")]
    public IActionResult Index() => View();

    /// <summary>X15: AI ranking health for the last 7 days. Admins only (AdminControllerBase).</summary>
    [HttpGet("/admin/api/ai-health")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> AiHealth(CancellationToken token) => Ok(await aiHealth.SummaryAsync(DateTime.UtcNow, token));
}
