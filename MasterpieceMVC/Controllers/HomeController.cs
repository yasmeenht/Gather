using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Public pages anyone can open.</summary>
public class HomeController : Controller
{
    [HttpGet("/", Order = 0)]
    [HttpGet("/index.html", Order = 1)]
    [HttpGet("/pages/home/home.html", Order = 2)]
    public IActionResult Index() => View();

    /// <summary>The original homepage. To bring it back, return View("Classic") from Index.</summary>
    [HttpGet("/pages/home/classic.html")]
    public IActionResult Classic() => View();

    [HttpGet("/pages/how/how.html")]
    public IActionResult How() => View();

    [HttpGet("/pages/features/features.html")]
    public IActionResult Features() => View();

    [HttpGet("/pages/town/town.html")]
    public IActionResult Town() => View();
}
