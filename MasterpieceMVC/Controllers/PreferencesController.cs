using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

/// <summary>What each member wants, and the group’s combined answers. Joined members only (404 otherwise).</summary>
[Authorize]
[TypeFilter<ParticipantFilter>]
public class PreferencesController(RoomQueryService rooms, MasterpieceMVC.Data.GatherDbContext db,
    PlanPageService plans, RecommendationsPageService page, RecommendationService recommendations) : RoomPageController
{
    [HttpGet("/pages/preferences/preferences.html")]
    public Task<IActionResult> Index(int? room) => MemberPage(room);

    /// <summary>The combine animation. It only reads the saved shortlist; it never starts matching.</summary>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Combine(int? id, CancellationToken token)
    {
        if (id is null) return Redirect(PageLinks.Rooms);
        var room = await plans.JoinedRoomAsync(id.Value, User.UserId(), User.FullName(), token);
        if (room is null) return NotFound();
        if (room.Type == "other") return RedirectToAction("Index", "EventOffers", new { id });
        if (room.AdminStatus == "Suspended") return View("Suspended");

        var shortlist = await recommendations.GetAsync(id.Value, User.UserId(), token);
        if (shortlist is null) return NotFound();
        var model = page.Combine(room, shortlist);
        if (TakePlanProblem(room, "Combine") is { } problem) model.Waiting = problem;
        return View(model);
    }

    /// <summary>No room → the rooms list; not a joined member → 404; otherwise the page.</summary>
    private async Task<IActionResult> MemberPage(int? room)
    {
        if (room is null) return RedirectToAction("Index", "Rooms");
        var access = await rooms.FindForMemberAsync(room.Value, User.UserId());
        if (access is null || (access.MyStatus != "joined" || access.IsGuest)) return NotFound();
        if (await db.Rooms.AnyAsync(row => row.Id == room.Value && row.GatherType == "other"))
            return RedirectToAction("Index", "EventOffers", new { id = room });
        return View();
    }
}
