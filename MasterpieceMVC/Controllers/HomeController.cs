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

    /// <summary>The homepage, opened at "How it works".</summary>
    [HttpGet]
    public IActionResult How() => At("how", "How Gather works | Gather");

    /// <summary>The homepage, opened at the features.</summary>
    [HttpGet]
    public IActionResult Features() => At("features", "Features | Gather");

    /// <summary>The "New to town" page is part of the discovery on the homepage now. Old links still arrive there.</summary>
    [HttpGet]
    public IActionResult Town() => Redirect("/#discover");

    private ViewResult At(string section, string title)
    {
        ViewData["Title"] = title;
        ViewData["InitialSection"] = section;
        return View("Index");
    }
}
