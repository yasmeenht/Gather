using System.Security.Claims;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Partners;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

/// <summary>Keep existing image URLs, but authorize each request against the current publication state.</summary>
public sealed class HubPhotosController(GatherDbContext db, IWebHostEnvironment environment) : Controller
{
    [AllowAnonymous]
    [HttpGet("/uploads/hub/{file}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Photo(string file, CancellationToken ct)
    {
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        var type = LegacyHubPhotos.ContentType(file);
        if (type is null || await LegacyHubPhotos.OwnerAsync(db, file, ct) is not { } owner) return NotFound();
        var partner = db.Partners.Where(p => p.Id == owner.PartnerId);
        bool allowed = owner.Visible && await PartnerVisibility.PublicDirectory(partner, PartnerVisibility.AmmanToday()).AnyAsync(ct);
        if (!allowed && User.Identity?.IsAuthenticated == true &&
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var viewer))
        {
            allowed = await partner.AnyAsync(p => p.OwnerId == viewer, ct) ||
                (User.IsInRole(AppRoles.Admin) && await AccountRoles.IsActiveAdministratorAsync(db, viewer, ct));
        }
        if (!allowed) return NotFound();

        var path = Path.Combine(HubService.PhotoDirectory(environment), file);
        // Read legacy files through the same checks until the host moves them out of wwwroot.
        if (!System.IO.File.Exists(path))
            path = Path.Combine(environment.WebRootPath, "uploads", "hub", file);
        if (!System.IO.File.Exists(path) || (System.IO.File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            return NotFound();
        return PhysicalFile(path, type);
    }
}
