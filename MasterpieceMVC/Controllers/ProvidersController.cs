using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Public partners and places: the content of the details dialog and the list of local guides.</summary>
public class ProvidersController(ProviderDetailsService details, PlanPageService plans) : Controller
{
    /// <summary>room is only used when the visitor has joined that room; otherwise the dialog shows public facts.</summary>
    [HttpGet]
    public async Task<IActionResult> Details(string id, int? room, CancellationToken token)
    {
        RoomDto? plan = null;
        RecommendationItemDto? option = null;
        if (room is not null && User.Identity?.IsAuthenticated == true)
        {
            plan = await plans.RoomAsync(room.Value, User.UserId(), User.FullName(), token);
            if (plan is not null)
                option = (await plans.OptionsAsync(plan, User.UserId(), token)).Items.FirstOrDefault(item => item.ProviderId == id);
        }

        var model = await details.GetAsync(id, plan, option, token);
        return model is null ? NotFound() : PartialView("_Details", model);
    }

    /// <summary>The guide list again, after a filter was changed.</summary>
    [HttpGet]
    public async Task<IActionResult> Guides(int? room, string? place, string? chosenPlace, string? language, CancellationToken token) =>
        PartialView("_GuideList", await details.GuidesAsync(room, place, chosenPlace, language, token));
}
