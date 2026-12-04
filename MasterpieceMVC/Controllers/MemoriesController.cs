using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Finished Gathers and their shared galleries.</summary>
[Authorize]
public class MemoriesController : Controller
{
    [HttpGet("/pages/archive/archive.html")]
    public IActionResult Archive() => View();

    [HttpGet("/pages/gallery/gallery.html")]
    public IActionResult Gallery() => View();
}
