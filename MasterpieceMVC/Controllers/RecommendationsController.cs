using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>The shortlist for a room.</summary>
[Authorize]
public class RecommendationsController : Controller
{
    [HttpGet("/pages/recommendations/recommendations.html")]
    public IActionResult Index() => View();
}
