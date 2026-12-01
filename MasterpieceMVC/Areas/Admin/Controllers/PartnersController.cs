using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Partner applications and workspaces.</summary>
public class PartnersController : AdminControllerBase
{
    [HttpGet("/pages/admin/partners/partners.html")]
    public IActionResult Index() => View();
}
