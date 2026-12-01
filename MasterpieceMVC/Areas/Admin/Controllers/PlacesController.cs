using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>The curated places catalogue.</summary>
public class PlacesController : AdminControllerBase
{
    [HttpGet("/pages/admin/places/places.html")]
    public IActionResult Index() => View();
}
