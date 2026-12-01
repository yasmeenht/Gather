using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>The partner landing page, application and workspace.</summary>
public class PartnersController : Controller
{
    [HttpGet("/pages/partners/partners.html")]
    public IActionResult Index() => View();

    [HttpGet("/pages/partners/subscription.html")]
    public IActionResult Subscription() => View();

    [HttpGet("/pages/partners/login.html")]
    public IActionResult Login() => View();
}
