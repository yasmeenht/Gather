using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>The locked plan of a room.</summary>
[Authorize]
public class FinalPlanController : Controller
{
    [HttpGet("/pages/final/final.html")]
    public IActionResult Index() => View();
}
