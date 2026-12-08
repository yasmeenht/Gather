using MasterpieceMVC.Services.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Finished Gathers and their shared galleries.</summary>
[Authorize]
public class MemoriesController(SiteSettingsService settings) : Controller
{
    [HttpGet("/pages/archive/archive.html")]
    public IActionResult Archive() => View();

    [HttpGet("/pages/gallery/gallery.html")]
    public async Task<IActionResult> Gallery(CancellationToken ct)
    {
        var site = await settings.GetAsync(ct);
        ViewData["GalleriesOn"] = site.Galleries;
        ViewData["PhotoReportingOn"] = site.Galleries && site.PhotoReporting;
        return View();
    }
}
