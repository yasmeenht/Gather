using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Events;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>
/// The Event Studio of one request. The customer and the organiser use the same page; the services decide from the signed-in person which side they are.
/// </summary>
[Authorize]
[TypeFilter<NotAdministratorFilter>]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class StudioController(StudioViewService view, StudioService studio, ConversationService conversations) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int id, CancellationToken token)
    {
        if (await view.GetAsync(id, User.UserId(), token) is not { } model) return NotFound();
        await conversations.OpenAsync(id, User.UserId(), token);   // messages and notices of this studio are read now
        return View(model);
    }

    /// <summary>The page asks this now and then, and after every live signal. It loads again only when the number is new.</summary>
    [HttpGet]
    public async Task<IActionResult> Stamp(int id, CancellationToken token) =>
        await view.StampAsync(id, User.UserId(), token) is { } stamp ? Json(stamp) : NotFound();

    /// <summary>Keeps the unsent basket and answers with the real prices.</summary>
    [HttpPost]
    public async Task<IActionResult> Keep(int id, int version, string? basket, CancellationToken token)
    {
        if (StudioBasket.Read(basket) is not { } lines) return BadRequest();
        var (result, priced, budget) = await studio.KeepAsync(id, User.UserId(), version, lines, token);
        if (result.Outcome == RoomOutcome.NotFound) return NotFound();
        if (priced is null) return Conflict(result.Message);
        return Json(new
        {
            total = priced.Total, budget, problems = lines.Count == 0 ? [] : priced.Problems,
            lines = priced.Lines.Select(line => new { key = line.Kind + "-" + line.SourceId, total = line.LineTotal })
        });
    }

    [HttpPost]
    public async Task<IActionResult> Send(int id, int version, string? basket, string? note, CancellationToken token) =>
        StudioBasket.Read(basket) is { } lines ? Finish(id, await studio.SendAsync(id, User.UserId(), version, lines, note, token), "Sent. It’s their turn now.") : BadRequest();

    [HttpPost]
    public async Task<IActionResult> Approve(int id, int version, CancellationToken token) =>
        Finish(id, await studio.ApproveAsync(id, User.UserId(), version, token), "Approved. The customer can confirm now.");

    [HttpPost]
    public async Task<IActionResult> TakeBack(int id, int version, CancellationToken token) =>
        Finish(id, await studio.TakeBackAsync(id, User.UserId(), version, token), "You have the turn again.");

    [HttpPost]
    public async Task<IActionResult> Confirm(int id, int version, decimal? extra, CancellationToken token) =>
        Finish(id, await studio.ConfirmAsync(id, User.UserId(), version, extra, token), "Your event is confirmed!", 90);

    [HttpPost]
    public async Task<IActionResult> End(int id, string? reason, CancellationToken token) =>
        Finish(id, await studio.EndAsync(id, User.UserId(), reason, token), "Done. The other side has been told.");

    [HttpPost]
    public async Task<IActionResult> Message(int id, string? text, CancellationToken token) =>
        Finish(id, await studio.MessageAsync(id, User.UserId(), text, conversations, token), null);

    private IActionResult Finish(int id, RoomResult result, string? done, int confetti = 0)
    {
        if (result.Outcome == RoomOutcome.NotFound) return NotFound();
        if (result.Outcome == RoomOutcome.Forbidden) return Forbid();
        TempData["Toast"] = result.Outcome == RoomOutcome.Ok ? done : result.Message;
        if (confetti > 0 && result.Outcome == RoomOutcome.Ok) TempData["Confetti"] = confetti;
        return RedirectToAction(nameof(Index), new { id });
    }
}
