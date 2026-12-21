using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>The locked plan of a room. Joined members only (404 otherwise).</summary>
[Authorize]
[TypeFilter<ParticipantFilter>]
public class FinalPlanController(RoomQueryService rooms, PlanBriefService briefs) : Controller
{
    [HttpGet("/pages/final/final.html")]
    public async Task<IActionResult> Index(int? room)
    {
        if (room is null) return RedirectToAction("Index", "Rooms");
        var access = await rooms.FindForMemberAsync(room.Value, User.UserId());
        if (access is null || access.MyStatus != "joined") return NotFound();
        return View();
    }

    /// <summary>C10: the locked plan as a calendar file. Joined members only (404 otherwise).</summary>
    [HttpGet("/final-plan/{roomId:int}/calendar.ics")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Calendar(int roomId, CancellationToken token)
    {
        var facts = await briefs.FactsAsync(roomId, User.UserId(), token);
        if (facts is null) return NotFound();
        var bytes = System.Text.Encoding.UTF8.GetBytes(PlanBriefService.Calendar(facts, DateTime.UtcNow));
        return File(bytes, "text/calendar; charset=utf-8", $"gather-plan-{roomId}.ics");
    }
}
