using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Public pricing: free for groups, a subscription for partners.</summary>
public class PricingController : Controller
{
    [HttpGet("/pages/subscription/subscription.html")]
    public IActionResult Index() => View();
}
