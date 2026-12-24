using MasterpieceMVC.Models.ViewModels.Admin;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Admin;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Site rules and partner prices.</summary>
public class SettingsController(SiteSettingsService settings, SubscriptionService subscriptions) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken token)
    {
        var saved = await settings.GetAsync(token);
        return View(new SettingsPage(saved, SettingsForm.From(saved, await subscriptions.PricesAsync(token))));
    }

    [HttpPost]
    public async Task<IActionResult> Index(SettingsForm form, CancellationToken token)
    {
        var saved = await settings.GetAsync(token);
        var problem = ModelState.Values.SelectMany(value => value.Errors).FirstOrDefault()?.ErrorMessage ?? form.Problem();
        problem ??= await SaveAsync(form, saved, token);

        TempData["Toast"] = problem ?? "Settings saved";
        return problem is null ? RedirectToAction(nameof(Index)) : View(new SettingsPage(saved, form));
    }

    /// <summary>Returns what went wrong, or null.</summary>
    private async Task<string?> SaveAsync(SettingsForm form, SiteSettingsData saved, CancellationToken token)
    {
        var result = await settings.SaveAsync(form.Apply(saved), User.UserId(), token);
        if (result.StatusCode != 204) return result.Message ?? "Could not save the settings. Please try again.";

        var old = await subscriptions.PricesAsync(token);
        if (old.PartnerMonthly == form.PartnerMonthly && old.PartnerYearly == form.PartnerYearly) return null;
        var prices = await subscriptions.SavePricesAsync(new(form.PartnerMonthly!.Value, form.PartnerYearly!.Value), User.UserId(), token);
        return prices.Outcome == RoomOutcome.Ok ? null : prices.Message ?? "Could not save the settings. Please try again.";
    }
}
