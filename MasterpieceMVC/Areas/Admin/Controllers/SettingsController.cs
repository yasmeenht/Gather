using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Site settings.</summary>
public class SettingsController(SubscriptionService subscriptions) : AdminControllerBase
{
    [HttpGet("/pages/admin/settings/settings.html")]
    public async Task<IActionResult> Index(CancellationToken token) => View(await subscriptions.PricesAsync(token));

    [HttpPost("/admin/api/settings/prices")]
    public async Task<IActionResult> SavePrices([FromBody] PartnerPricesViewModel? prices, CancellationToken token)
    {
        if (!ModelState.IsValid || prices is null)
            return Problem(statusCode: 400, detail: "Enter a valid monthly and yearly partner price.");

        var result = await subscriptions.SavePricesAsync(prices, User.UserId(), token);
        return result.Outcome switch
        {
            RoomOutcome.Ok => NoContent(),
            RoomOutcome.NotFound => NotFound(),
            _ => Problem(statusCode: 400, detail: result.Message)
        };
    }
}