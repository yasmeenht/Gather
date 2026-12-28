using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.ViewModels.Rooms;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>What each member wants, and the group’s combined answers. Joined members only (404 otherwise).</summary>
[Authorize]
[TypeFilter<ParticipantFilter>]
public class PreferencesController(PlanPageService plans, PreferenceService preferences, PreferencesPageService page, WishService wishes,
    RecommendationsPageService results, RecommendationService recommendations) : RoomPageController
{
    /// <summary>My answers in six steps. After I submit, the same address shows them read-only.</summary>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(int? id, int step = 1, CancellationToken token = default)
    {
        if (id is null) return Redirect(PageLinks.Rooms);
        var room = await plans.JoinedRoomAsync(id.Value, User.UserId(), User.FullName(), token);
        if (room is null) return NotFound();
        if (room.Type == "other") return RedirectToAction("Index", "EventOffers", new { id });
        if (room.AdminStatus == "Suspended") return View("PreferencesSuspended");

        var model = await page.PageAsync(room, User.UserId(), token);
        if (model is null) return NotFound();
        model.Step = Math.Clamp(step, 1, 6);
        model.GoingBack = TempData["PreferencesBack"] is true;
        if (TempData["WishRead"] is string read) model.JustRead = Enum.Parse<WishReadingResult>(read);
        model.Unmatched = TempData["WishUnmatched"] as string[] ?? [];
        if (!model.Locked) return View(model);

        // Right after submitting: "You’re in.", with the way to the top 3 for the manager when everybody is done.
        if (TempData["PreferencesSent"] is true)
        {
            ViewData["EverybodyDone"] = await page.EverybodyDoneAsync(id.Value, User.UserId(), token);
            ViewData["IsManager"] = PlanPageService.IsManager(room);
        }
        return View("Locked", model);
    }

    /// <summary>
    /// Saves all my answers: a draft when I change step, or the final answers when Submit is true.
    /// from = the step I was on; step = the step to open next. Step 0 is the room page.
    /// A text that was not read yet is read first, and step 5 opens again so I can check the result.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Save(int id, PreferencesViewModel model, int from, int step, CancellationToken token)
    {
        var problem = ModelState.Values.SelectMany(value => value.Errors).FirstOrDefault()?.ErrorMessage;
        var readFirst = problem is null && (model.Submit || from == 5 && step == 6) && await wishes.IsUnreadAsync(id, User.UserId(), model.Wishes, token);
        if (readFirst) model.Submit = false;
        var result = problem is null
            ? await preferences.SaveAsync(id, User.UserId(), model, token)
            : RoomResult.Invalid(problem);

        if (result.Outcome == RoomOutcome.Ok && model.Submit)
        {
            TempData["PreferencesSent"] = true;
            ShowToast("Preferences submitted — nice one", confetti: 90);
        }
        if (readFirst && result.Outcome == RoomOutcome.Ok)
        {
            TempData["WishRead"] = (await wishes.ReadAsync(id, User.UserId(), token)).ToString();
            TempData["WishUnmatched"] = wishes.Unmatched.ToArray();
            return Finish(result, RedirectToAction("Index", new { id, step = 5 }));
        }
        if (!model.Submit && step == 0) return Finish(result, RedirectToAction("Details", "Rooms", new { id }));

        // After a refusal the same step opens again with the answers the server has.
        if (result.Outcome != RoomOutcome.Ok) step = from;
        if (step < from && !model.Submit) TempData["PreferencesBack"] = true;
        return Finish(result, RedirectToAction("Index", new { id, step = model.Submit && result.Outcome == RoomOutcome.Ok ? (int?)null : step }));
    }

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
        var model = results.Combine(room, shortlist);
        if (TakePlanProblem(room, "Combine") is { } problem) model.Waiting = problem;
        return View(model);
    }
}
