using MasterpieceMVC.Services.Partners;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Public pricing: free for groups, a subscription for partners.</summary>
public class PricingController(SubscriptionService subscriptions) : Controller
{
    [HttpGet("/pages/subscription/subscription.html")]
    public async Task<IActionResult> Index(CancellationToken token) => View(await subscriptions.PricesAsync(token));
}