using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Gallery view used when reviewing a photo report.</summary>
public class GalleryController : AdminControllerBase
{
    [HttpGet("/pages/admin/gallery-demo/gallery-demo.html")]
    public IActionResult Index() => View();
}
