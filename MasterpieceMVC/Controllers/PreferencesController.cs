using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>What each member wants, and the group’s combined answers. Joined members only (404 otherwise).</summary>
[Authorize]
public class PreferencesController(RoomQueryService rooms) : Controller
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
        if (access is null || access.MyStatus != "joined") return NotFound();
        return View();
    }
}
