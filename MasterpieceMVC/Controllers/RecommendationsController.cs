using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Rooms;
using MasterpieceMVC.Services.Tours;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>The shortlist of a room. Joined members only (404 otherwise).</summary>
[Authorize]
[TypeFilter<ParticipantFilter>]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class RecommendationsController(PlanPageService plans, RecommendationsPageService page, RecommendationService recommendations,
    RoomService roomService, VotingService voting, AiQuota quota) : RoomPageController
{
    /// <summary>Opening the page only reads the saved shortlist; it never starts matching.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(int? id, CancellationToken token)
    {
        if (id is null) return Redirect(PageLinks.Rooms);
        var room = await plans.JoinedRoomAsync(id.Value, User.UserId(), User.FullName(), token);
        if (room is null) return NotFound();
        if (room.Type == "other") return RedirectToAction("Index", "EventOffers", new { id });
        if (room.AdminStatus == "Suspended") return View("Suspended");

        var shortlist = await recommendations.GetAsync(id.Value, User.UserId(), token);
        if (shortlist is null) return NotFound();
        var model = await page.TopThreeAsync(room, shortlist, token);
        if (TakePlanProblem(room, "Index") is { } problem) model.Waiting = problem;
        return View(model);
    }

    /// <summary>The manager starts matching. A saved shortlist is never replaced.</summary>
    [HttpPost]
    public async Task<IActionResult> Find(int id, string? from, CancellationToken token)
    {
        var (_, fail) = await recommendations.GenerateAsync(id, User.UserId(), new GenerateRecommendationsRequest(Generate: true), token);
        if (fail is { Outcome: RoomOutcome.NotFound }) return NotFound();
        if (fail is { Outcome: RoomOutcome.Forbidden }) return StatusCode(StatusCodes.Status403Forbidden);
        if (fail is { Outcome: RoomOutcome.Conflict })
            KeepPlanProblem(fail.Message!.Contains("in progress") ? "Matching is in progress" : PlanWaiting.MatchingFailed, fail.Message);
        else if (fail is not null)
            KeepPlanProblem("Matching isn’t available", fail.Message);
        return BackTo(from, id);
    }

    /// <summary>The manager cancels every open invitation, so the group can continue.</summary>
    [HttpPost]
    public async Task<IActionResult> ContinueWithoutPending(int id, string? from, CancellationToken token)
    {
        var result = await roomService.ContinueWithoutPendingAsync(id, User.UserId(), token);
        if (result.Outcome == RoomOutcome.NotFound) return NotFound();
        if (result.Outcome == RoomOutcome.Forbidden) return StatusCode(StatusCodes.Status403Forbidden);
        if (result.Outcome != RoomOutcome.Ok) KeepPlanProblem("Invitations weren’t changed", result.Message);
        return BackTo(from, id);
    }

    /// <summary>No guided tour fits: the manager chooses places without a guide, or goes back to looking for a tour.</summary>
    [HttpPost]
    public Task<IActionResult> WithoutGuide(int id, string? from, [FromServices] GuideChoiceService choice, CancellationToken token) => ChooseGuideAsync(id, from, false, choice, token);

    [HttpPost]
    public Task<IActionResult> WithGuide(int id, string? from, [FromServices] GuideChoiceService choice, CancellationToken token) => ChooseGuideAsync(id, from, true, choice, token);

    private async Task<IActionResult> ChooseGuideAsync(int id, string? from, bool guided, GuideChoiceService choice, CancellationToken token)
    {
        var result = await choice.ChangeAsync(id, User.UserId(), guided, token);
        if (result.Outcome == RoomOutcome.NotFound) return NotFound();
        if (result.Outcome == RoomOutcome.Forbidden) return StatusCode(StatusCodes.Status403Forbidden);
        if (result.Outcome != RoomOutcome.Ok) KeepPlanProblem("Nothing was changed", result.Message);
        return BackTo(from, id);
    }

    /// <summary>The manager opens round 1 with the saved options.</summary>
    [HttpPost]
    public async Task<IActionResult> StartVoting(int id, CancellationToken token)
    {
        var result = await voting.OpenAsync(id, User.UserId(), User.FirstName(), token);
        return Finish(result, result.Outcome == RoomOutcome.Ok
            ? RedirectToAction("Index", "Voting", new { id })
            : RedirectToAction(nameof(Index), new { id }));
    }

    /// <summary>A note about fairness, only for the manager. It is loaded after the page, because the AI may word it.</summary>
    [HttpGet]
    public async Task<IActionResult> Fairness(int id, [FromServices] FairnessService fairness, CancellationToken token)
    {
        if (!quota.TryTake(User.UserId(), "fairness", AiQuota.FairnessPerHour)) return StatusCode(StatusCodes.Status429TooManyRequests);
        var (access, result) = await fairness.ForManagerAsync(id, User.UserId(), token);
        return Panel(access, "_Fairness", string.IsNullOrEmpty(result?.Sentence) ? null : result);
    }

    /// <summary>Ways to get unstuck, only for the manager. Loaded after the page, because the AI may order them.</summary>
    [HttpGet]
    public async Task<IActionResult> Compromise(int id, [FromServices] CompromiseService compromise, CancellationToken token)
    {
        if (!quota.TryTake(User.UserId(), "compromise", AiQuota.CompromisePerHour)) return StatusCode(StatusCodes.Status429TooManyRequests);
        var (access, result) = await compromise.ForManagerAsync(id, User.UserId(), token);
        ViewData["RoomId"] = id.ToString();
        return Panel(access, "_Compromise", result?.Options.Count > 0 ? result : null);
    }

    private IActionResult Panel(CompromiseService.Access access, string view, object? model) => access switch
    {
        CompromiseService.Access.NotFound => NotFound(),
        CompromiseService.Access.Forbidden => StatusCode(StatusCodes.Status403Forbidden),
        _ => model is null ? NoContent() : PartialView(view, model)
    };

    /// <summary>Both the combine page and the top 3 page have these buttons; go back to the one that was used.</summary>
    private IActionResult BackTo(string? from, int id) => from == "Combine"
        ? RedirectToAction("Combine", "Preferences", new { id })
        : RedirectToAction(nameof(Index), new { id });
}
