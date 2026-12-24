using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.ViewModels.Recommendations;
using MasterpieceMVC.Models.ViewModels.Requests;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>An event room has no top 3: the manager sends a brief and compares offers of event managers.</summary>
[Authorize]
[TypeFilter<ParticipantFilter>]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class EventOffersController(PlanPageService plans, EventOfferService offers) : RoomPageController
{
    [HttpGet]
    public async Task<IActionResult> Index(int? id, CancellationToken token)
    {
        if (id is null) return Redirect(PageLinks.Rooms);
        var room = await plans.JoinedRoomAsync(id.Value, User.UserId(), User.FullName(), token);
        if (room is null) return NotFound();
        if (room.Type != "other") return RedirectToAction("Index", "Recommendations", new { id });

        var result = await offers.GetAsync(id.Value, User.UserId(), token);
        if (result is null) return NotFound();
        return View(new EventOffersViewModel
        {
            RoomId = room.Id,
            RoomName = room.Name,
            PlanIsLocked = room.Stage is "final" or "done",
            Event = result,
            OpenOffer = TempData["OpenOffer"] as int?,
            Message = TempData["OfferMessage"] as string,
            MustReview = TempData["OfferChanged"] is true
        });
    }

    [HttpPost]
    public async Task<IActionResult> SendBrief(int id, CancellationToken token) =>
        BackToOffers(id, null, await offers.SendBriefAsync(id, User.UserId(), token));

    /// <summary>version is the one the manager has read; a newer offer must be reviewed first.</summary>
    [HttpPost]
    public async Task<IActionResult> Accept(int id, int requestId, int version, CancellationToken token)
    {
        var result = await offers.AcceptAsync(id, requestId, User.UserId(), token, version);
        if (result.Outcome == RoomOutcome.Ok) return Redirect(PageLinks.FinalPlan(id.ToString()));
        if (result.Outcome != RoomOutcome.Conflict) return BackToOffers(id, requestId, result);

        TempData["OpenOffer"] = requestId;
        TempData["OfferChanged"] = true;
        TempData["OfferMessage"] = (result.Message ?? "The offer changed.") + " This is the latest version. Check it before accepting.";
        return RedirectToAction(nameof(Index), new { id });
    }

    /// <summary>Asks the organizer to add or to remove one extra.</summary>
    [HttpPost]
    public async Task<IActionResult> Change(int id, int requestId, EventOfferChangeInput change, CancellationToken token)
    {
        if (!ModelState.IsValid) return BadRequest();
        var result = await offers.RequestChangeAsync(id, requestId, User.UserId(), change, token);
        return BackToOffers(id, requestId, result, "Change requested. The organizer can send a new version.");
    }

    private IActionResult BackToOffers(int id, int? requestId, RoomResult result, string? success = null)
    {
        if (result.Outcome == RoomOutcome.NotFound) return NotFound();
        if (requestId is not null) TempData["OpenOffer"] = requestId;
        TempData["OfferMessage"] = result.Outcome == RoomOutcome.Ok ? success : result.Message;
        return RedirectToAction(nameof(Index), new { id });
    }
}
