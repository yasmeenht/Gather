using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>What each member wants, and the group’s combined answers.</summary>
[Authorize]
public class PreferencesController : Controller
{
    [HttpGet("/pages/preferences/preferences.html")]
    public IActionResult Index() => View();

    [HttpGet("/pages/combine/combine.html")]
    public IActionResult Combine() => View();
}
