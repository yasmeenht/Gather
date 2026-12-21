using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

/// <summary>What each member wants, and the group’s combined answers. Joined members only (404 otherwise).</summary>
[Authorize]
[TypeFilter<ParticipantFilter>]
public class PreferencesController(RoomQueryService rooms, MasterpieceMVC.Data.GatherDbContext db) : Controller
{
    [HttpGet("/pages/preferences/preferences.html")]
    public Task<IActionResult> Index(int? room) => MemberPage(room);

    [HttpGet("/pages/combine/combine.html")]
    public Task<IActionResult> Combine(int? room) => MemberPage(room);

    /// <summary>No room → the rooms list; not a joined member → 404; otherwise the page.</summary>
    private async Task<IActionResult> MemberPage(int? room)
    {
        if (room is null) return RedirectToAction("Index", "Rooms");
        var access = await rooms.FindForMemberAsync(room.Value, User.UserId());
        if (access is null || (access.MyStatus != "joined" || access.IsGuest)) return NotFound();
        if (await db.Rooms.AnyAsync(row => row.Id == room.Value && row.GatherType == "other"))
            return RedirectToAction("Index", "Recommendations", new { room });
        return View();
    }
}
