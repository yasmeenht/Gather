using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

/// <summary>Sealed voting for a room. Joined members only (404 otherwise).</summary>
[Authorize]
[TypeFilter<ParticipantFilter>]
public class VotingController(RoomQueryService rooms, MasterpieceMVC.Data.GatherDbContext db) : Controller
{
    [HttpGet("/pages/vote/vote.html")]
    public async Task<IActionResult> Index(int? room)
    {
        if (room is null) return RedirectToAction("Index", "Rooms");
        var access = await rooms.FindForMemberAsync(room.Value, User.UserId());
        if (access is null || (access.MyStatus != "joined" || access.IsGuest)) return NotFound();
        if (await db.Rooms.AnyAsync(row => row.Id == room.Value && row.GatherType == "other")) return NotFound();
        return View();
    }
}
