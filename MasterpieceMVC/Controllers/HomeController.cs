using MasterpieceMVC.Models;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Public pages anyone can open.</summary>
public class HomeController(IWebHostEnvironment env) : Controller
{
    [HttpGet]
    public IActionResult Index() => View();

    /// <summary>
    /// The "Dashboard" link and button: admins to the admin dashboard, signed-in people to their dashboard,
    /// everyone else to the homepage. Only redirects; it never signs anyone in or out.
    /// </summary>
    [HttpGet("/start")]
    public IActionResult Start()
    {
        if (User.Identity?.IsAuthenticated != true) return RedirectToAction(nameof(Index));
        if (User.IsInRole(AppRoles.Admin)) return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
        // The dashboard sends a business account on to its workspace.
        return RedirectToAction("Index", "Dashboard");
    }

    /// <summary>The original homepage, kept for comparison in Development only.</summary>
    [HttpGet]
    public IActionResult Classic() => env.IsDevelopment() ? View() : NotFound();

    [HttpGet]
    public IActionResult How() => View();

    [HttpGet]
    public IActionResult Features() => View();

    /// <summary>The "New to town" page is part of the discovery on the homepage now. Old links still arrive there.</summary>
    [HttpGet]
    public IActionResult Town() => Redirect("/#discover");
}
