using MasterpieceMVC.Helpers;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Events;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>An event has no top 3 and no votes: its customer asks organisers and plans with each of them in a private studio.</summary>
[Authorize]
[TypeFilter<ParticipantFilter>]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class EventOffersController(PlanPageService plans, EventBriefService briefs, StudioService studio, StudioViewService view) : RoomPageController
{
    [HttpGet]
    public async Task<IActionResult> Index(int? id, CancellationToken token)
    {
        if (id is null) return Redirect(PageLinks.Rooms);
        var room = await plans.JoinedRoomAsync(id.Value, User.UserId(), User.FullName(), token);
        if (room is null) return NotFound();
        if (room.Type != "other") return RedirectToAction("Index", "Recommendations", new { id });
        // Prices and talks belong to the customer. A guest sees the event itself.
        // The number is read first: a change in between then loads the page once more, instead of being missed.
        ViewData["Stamp"] = await view.EventStampAsync(id.Value, User.UserId(), token);
        return await briefs.OverviewAsync(id.Value, User.UserId(), token) is { } model ? View(model) : RedirectToAction("Details", "Rooms", new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Stamp(int id, CancellationToken token) =>
        await view.EventStampAsync(id, User.UserId(), token) is { } stamp ? Json(stamp) : NotFound();

    /// <summary>Sends the request to the ticked organisers.</summary>
    [HttpPost]
    public async Task<IActionResult> Ask(int id, int[]? partners, CancellationToken token)
    {
        var (result, sent) = await briefs.SendAsync(id, User.UserId(), partners ?? [], token);
        return Finish(result, RedirectToAction(nameof(Index), new { id }), $"Sent to {sent} organiser{(sent == 1 ? "" : "s")}.");
    }

    [HttpPost]
    public async Task<IActionResult> Open(int id, int requestId, CancellationToken token) =>
        Finish(await studio.OpenAsync(requestId, User.UserId(), token), RedirectToAction("Index", "Studio", new { id = requestId }), RedirectToAction(nameof(Index), new { id }));

    /// <summary>Takes back a request, or closes a studio.</summary>
    [HttpPost]
    public async Task<IActionResult> Close(int id, int requestId, CancellationToken token) =>
        Finish(await studio.EndAsync(requestId, User.UserId(), null, token), RedirectToAction(nameof(Index), new { id }), "Closed. The organiser has been told.");

    private IActionResult Finish(RoomResult result, IActionResult back, string done)
    {
        if (result.Outcome == RoomOutcome.Ok) TempData["Toast"] = done;
        return Finish(result, back, back);
    }

    private IActionResult Finish(RoomResult result, IActionResult done, IActionResult back)
    {
        if (result.Outcome == RoomOutcome.NotFound) return NotFound();
        if (result.Outcome == RoomOutcome.Forbidden) return Forbid();
        if (result.Outcome == RoomOutcome.Ok) return done;
        TempData["Toast"] = result.Message;
        return back;
    }
}
