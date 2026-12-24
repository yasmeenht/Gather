using MasterpieceMVC.Models;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>The member dashboard.</summary>
[Authorize]
public class DashboardController(DashboardService dashboard, ProfileService profiles) : Controller
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(CancellationToken token)
    {
        // Admins don't take part in rooms (D5): their home is the admin dashboard.
        if (User.IsInRole(AppRoles.Admin)) return RedirectToAction("Index", "Dashboard", new { area = "Admin" });

        // The name comes from the database, so a changed name shows without signing in again.
        var profile = await profiles.NavbarAsync(User.UserId(), token);
        return View(await dashboard.GetAsync(User.UserId(), profile?.Name ?? User.FullName(), token));
    }
}
