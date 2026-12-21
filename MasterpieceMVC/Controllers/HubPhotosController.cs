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
        var type = Path.GetExtension(file) switch
        {
            ".jpg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => null
        };
        if (type == null || !Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out var key) ||
            file != key.ToString("N") + Path.GetExtension(file))
            return NotFound();

        var url = HubService.PhotoPrefix + file;
        var references = await db.GalleryPhotos.AsNoTracking().Where(p => p.Url == url)
            .Select(p => new
            {
                PartnerId = p.PartnerId ?? (int?)p.EventPackage!.PartnerId ?? (int?)p.PartnerEvent!.PartnerId,
                Visible = p.EventPackage == null || !p.EventPackage.IsHidden
            }).Take(2).ToListAsync(ct);

        // A removed upload has no owner. Never use a client-provided partner id.
        if (references.Count > 1) return NotFound();
        int partnerId;
        bool visible;
        if (references.Count == 1)
        {
            var photo = references[0];
            if (photo.PartnerId is not int owner) return NotFound();
            partnerId = owner;
            visible = photo.Visible;
        }
        else
        {
            var menu = await db.MenuItems.AsNoTracking().Where(m => m.PhotoUrl == url)
                .Select(m => new { m.PartnerId, m.Listing.Moderation }).Take(2).ToListAsync(ct);
            if (menu.Count != 1) return NotFound();
            partnerId = menu[0].PartnerId;
            visible = menu[0].Moderation == "visible";
        }

        var partner = db.Partners.Where(p => p.Id == partnerId);
        bool allowed = visible && await PartnerVisibility.PublicDirectory(partner, PartnerVisibility.AmmanToday()).AnyAsync(ct);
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
