using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Sealed voting for a room. Joined members only (404 otherwise).</summary>
[Authorize]
public class VotingController(RoomQueryService rooms) : Controller
{
    [HttpGet("/pages/vote/vote.html")]
    public async Task<IActionResult> Index(int? room)
    {
        if (room is null) return RedirectToAction("Index", "Rooms");
        var access = await rooms.FindForMemberAsync(room.Value, User.UserId());
        if (access is null || access.MyStatus != "joined") return NotFound();
        return View();
    }
}
