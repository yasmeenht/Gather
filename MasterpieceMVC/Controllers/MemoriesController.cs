using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Memories;
using MasterpieceMVC.Services.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Finished Gathers and their shared galleries.</summary>
[Authorize]
public class MemoriesController(SiteSettingsService settings, AlbumService albums) : Controller
{
    [HttpGet("/pages/archive/archive.html")]
    public IActionResult Archive() => View();

    [HttpGet("/pages/gallery/gallery.html")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Gallery(string? archive, string? id, string? room, CancellationToken ct)
    {
        var selector = archive ?? id;
        var byRoom = room is not null || selector?.StartsWith("a-", StringComparison.Ordinal) == true;
        var target = room ?? (byRoom ? selector?[2..] : selector);
        if (target is not null && (!int.TryParse(target, out var key) || !await albums.CanViewAsync(User.UserId(), key, byRoom, ct)))
            return NotFound();

        var site = await settings.GetAsync(ct);
        ViewData["GalleriesOn"] = site.Galleries;
        ViewData["PhotoReportingOn"] = site.Galleries && site.PhotoReporting;
        return View();
    }
}
