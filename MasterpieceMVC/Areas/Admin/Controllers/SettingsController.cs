using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Site settings.</summary>
public class SettingsController : AdminControllerBase
{
    [HttpGet("/pages/admin/settings/settings.html")]
    public IActionResult Index() => View();
}
