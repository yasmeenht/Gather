using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>The signed-in member’s profile.</summary>
[Authorize]
public class ProfileController : Controller
{
    [HttpGet("/pages/profile/profile.html")]
    public IActionResult Index() => View();
}
