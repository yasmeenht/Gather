using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>The shortlist for a room. Joined members only (404 otherwise).</summary>
[Authorize]
[TypeFilter<ParticipantFilter>]
public class RecommendationsController(RoomQueryService rooms) : Controller
{
    [HttpGet("/pages/recommendations/recommendations.html")]
    public async Task<IActionResult> Index(int? room)
    {
        if (room is null) return RedirectToAction("Index", "Rooms");
        var access = await rooms.FindForMemberAsync(room.Value, User.UserId());
        if (access is null || (access.MyStatus != "joined" || access.IsGuest)) return NotFound();
        return View();
    }
}
