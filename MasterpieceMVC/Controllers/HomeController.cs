using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

/// <summary>Public pages anyone can open.</summary>
public class HomeController : Controller
{

    private readonly GatherDbContext _db;
    private readonly IWebHostEnvironment _env;

    public HomeController(GatherDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    [HttpGet("/", Order = 0)]
    [HttpGet("/index.html", Order = 1)]
    [HttpGet("/pages/home/home.html", Order = 2)]
    public IActionResult Index() => View();

    /// <summary>
    /// The "Dashboard" link and button: admins to the admin dashboard, signed-in people to their dashboard,
    /// everyone else to the homepage. Only redirects; it never signs anyone in or out.
    /// </summary>
    [HttpGet("/start")]
    public IActionResult Start()
    {
        if (User.Identity?.IsAuthenticated != true) return LocalRedirect("/pages/home/home.html");
        if (User.IsInRole(AppRoles.Admin)) return LocalRedirect("/pages/admin/dashboard/dashboard.html");
        return LocalRedirect("/pages/dashboard/dashboard.html");
    }

    /// <summary>The original homepage, kept for comparison in Development only.</summary>
    [HttpGet("/pages/home/classic.html")]
    public IActionResult Classic() => _env.IsDevelopment() ? View() : NotFound();

    [HttpGet("/pages/how/how.html")]
    public IActionResult How() => View();

    [HttpGet("/pages/features/features.html")]
    public IActionResult Features() => View();

    [HttpGet("/pages/town/town.html")]
    public IActionResult Town() => View();


    [HttpGet("/dev/health")]
    public async Task<IActionResult> Health()
    {
        if (!_env.IsDevelopment()){
            return NotFound();
        }

        var noOfCities = await _db.Cities.CountAsync();
        var noOfTags = await _db.Tags.CountAsync();

        return Content($"Cities: {noOfCities}, Tags: {noOfTags}");


    }

}
