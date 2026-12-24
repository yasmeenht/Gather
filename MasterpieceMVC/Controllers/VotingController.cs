using System.Text.RegularExpressions;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.Voting;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Sealed voting for a room. Joined members only (404 otherwise).</summary>
[Authorize]
[TypeFilter<ParticipantFilter>]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class VotingController(RoomQueryService rooms, PlanPageService plans, VotingPageService page,
    VotingService voting, FinalPlanService finalPlans) : RoomPageController
{
    [HttpGet]
    public async Task<IActionResult> Index(int? id, CancellationToken token)
    {
        if (id is null) return Redirect(PageLinks.Rooms);
        var room = await FindRoomAsync(id.Value, token);
        if (room is null) return NotFound();
        if (room.AdminStatus == "Suspended") return View("Suspended");

        var (items, message) = await plans.OptionsAsync(room, User.UserId(), token);
        if (items.Count == 0)
            return View("NoOptions", new NoOptionsViewModel { RoomId = room.Id, RoomName = room.Name, Message = message });

        return View(await page.BuildAsync(room, items, User.UserId(), token));
    }

    /// <summary>My vote. The voter is always the signed-in member, never an id from the form.</summary>
    [HttpPost]
    public async Task<IActionResult> Cast(int id, CastVoteRequest vote, CancellationToken token)
    {
        if (!ModelState.IsValid) return BadRequest();
        var result = await voting.CastAsync(id, User.UserId(), vote.RecommendationId, token, vote.Round);

        if (result.Outcome == RoomOutcome.Conflict)
        {
            ShowNotice(result.Message!.Contains("no longer available", StringComparison.OrdinalIgnoreCase)
                ? "That option can no longer be booked, so your vote was not saved. Choose another one."
                : "Your last click was not saved, because the vote changed while this page was open. This is the current state.");
            return RedirectToAction(nameof(Index), new { id });
        }
        if (result.Outcome == RoomOutcome.Ok)
        {
            // The totals and the confetti appear only when this vote closed the round.
            var closed = (await voting.GetAsync(id, User.UserId(), token))?.Complete == true;
            ShowToast(closed ? "That was the last vote — the totals are in" : "Vote cast — results stay sealed", confetti: closed ? 40 : 0);
        }
        return Finish(result, RedirectToAction(nameof(Index), new { id }));
    }

    /// <summary>The manager starts a second round between the tied options.</summary>
    [HttpPost]
    public async Task<IActionResult> Revote(int id, CancellationToken token)
    {
        var result = await voting.RevoteAsync(id, User.UserId(), token);
        return AfterManagerAction(id, result, "Revote started — only tied options remain");
    }

    /// <summary>The manager restarts the vote without options that can no longer be booked.</summary>
    [HttpPost]
    public async Task<IActionResult> Restart(int id, CancellationToken token)
    {
        var result = await voting.ResetAsync(id, User.UserId(), token, recoverUnavailable: true);
        return AfterManagerAction(id, result, "The vote started again with the available options");
    }

    /// <summary>The "Lock the final plan" dialog for the winner, or for one tied option when the manager picks.</summary>
    [HttpGet]
    public async Task<IActionResult> Lock(int id, int recommendationId, CancellationToken token)
    {
        var room = await FindRoomAsync(id, token);
        if (room is null) return NotFound();
        if (!room.Members.Any(member => member.Host && member.Id == "me")) return StatusCode(StatusCodes.Status403Forbidden);

        var (items, _) = await plans.OptionsAsync(room, User.UserId(), token);
        var item = items.FirstOrDefault(option => option.Id == recommendationId);
        return item is null ? NotFound() : PartialView("_LockPlan", VotingPageService.LockDialog(room, item));
    }

    [HttpPost]
    public async Task<IActionResult> Lock(int id, LockPlanViewModel model, CancellationToken token)
    {
        model.RoomId = id;
        if (!ModelState.IsValid) return PartialView("_LockPlan", model);

        var result = await finalPlans.LockAsync(id, User.UserId(),
            new LockPlanRequest(model.RecommendationId, model.Date, model.Time), token);
        if (result.Outcome is RoomOutcome.Invalid or RoomOutcome.Conflict)
        {
            ModelState.AddModelError("", result.Message ?? "The final plan could not be locked.");
            return PartialView("_LockPlan", model);
        }
        return Finish(result, Redirect(PageLinks.FinalPlan(id.ToString())));
    }

    /// <summary>The room for a joined member. Guests and event rooms have no voting.</summary>
    private async Task<RoomDto?> FindRoomAsync(int id, CancellationToken token)
    {
        var access = await rooms.FindForMemberAsync(id, User.UserId(), token);
        if (access is null || access.MyStatus != "joined" || access.IsGuest) return null;
        var room = await plans.RoomAsync(id, User.UserId(), User.FullName(), token);
        return room is null || room.Type == "other" ? null : room;
    }

    private IActionResult AfterManagerAction(int id, RoomResult result, string success)
    {
        var page = RedirectToAction(nameof(Index), new { id });
        if (result.Outcome == RoomOutcome.Conflict)
        {
            // "… Reload and try again." is wrong here: this page already shows the latest state.
            var message = Regex.Replace(result.Message!, @"\s*Reload[^.]*\.?$", "", RegexOptions.IgnoreCase);
            ShowNotice(message + " This page now shows the latest state.");
            return page;
        }
        if (result.Outcome == RoomOutcome.Ok) ShowToast(success);
        return Finish(result, page);
    }
}
