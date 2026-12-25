using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Public partners and places: the content of the details dialog and the list of local guides.</summary>
public class ProvidersController(ProviderDetailsService details, PlanPageService plans, ReservationPageService reservations, ViewCounter views) : Controller
{
    /// <summary>room is only used when the visitor has joined that room; otherwise the dialog shows public facts. One guide can have several tours in one top 3, so tour says which.</summary>
    [HttpGet]
    public async Task<IActionResult> Details(string id, int? room, int? tour, CancellationToken token)
    {
        var (plan, options, requests) = await PlanAsync(room, token);
        var option = options.FirstOrDefault(item => item.ProviderId == id && (tour is null || item.Tour?.Id == tour));
        var model = await details.GetAsync(id, plan, option, requests, token);
        if (model is null) return NotFound();
        if (id.StartsWith("partner-") && int.TryParse(id["partner-".Length..], out var partner))
            await views.CountAsync(partner, User.Identity?.IsAuthenticated == true ? User.UserId() : null, HttpContext.Visitor(), option is not null, token);
        return PartialView("_Details", model);
    }

    /// <summary>The guide list again, after a filter was changed.</summary>
    [HttpGet]
    public async Task<IActionResult> Guides(int? room, string? place, string? chosenPlace, string? language, CancellationToken token)
    {
        var (_, _, requests) = await PlanAsync(room, token);
        return PartialView("_GuideList", await details.GuidesAsync(room, place, chosenPlace, language, requests, token));
    }

    /// <summary>The visitor's own room with its options and requests. Everything is empty for anyone else.</summary>
    private async Task<(RoomDto? Room, IReadOnlyList<RecommendationItemDto> Options, RoomReservations? Requests)> PlanAsync(int? roomId, CancellationToken token)
    {
        if (roomId is null || User.Identity?.IsAuthenticated != true) return (null, [], null);
        var room = await plans.RoomAsync(roomId.Value, User.UserId(), User.FullName(), token);
        if (room is null) return (null, [], null);
        var (options, _) = await plans.OptionsAsync(room, User.UserId(), token);
        return (room, options, await reservations.ForRoomAsync(room, options, User.UserId(), token));
    }
}
