using MasterpieceMVC.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>The member dashboard.</summary>
[Authorize]
public class DashboardController : Controller
{
    [HttpGet("/pages/dashboard/dashboard.html")]
    // Admins don't take part in rooms (D5): their home is the admin dashboard.
    public IActionResult Index() => User.IsInRole(AppRoles.Admin)
        ? Redirect("/pages/admin/dashboard/dashboard.html")
        : View();
}
