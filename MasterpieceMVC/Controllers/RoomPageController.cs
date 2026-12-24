using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>What the room pages share: short messages, and the answer after a room action.</summary>
public abstract class RoomPageController : Controller
{
    /// <summary>A short message that disappears by itself. It is shown on the next page.</summary>
    protected void ShowToast(string message, int confetti = 0)
    {
        TempData["Toast"] = message;
        if (confetti > 0) TempData["Confetti"] = confetti;
    }

    /// <summary>A message that stays on the next page, for something the person must read.</summary>
    protected void ShowNotice(string message) => TempData["Notice"] = message;

    /// <summary>A failed "Find the top 3" stays readable on the next page.</summary>
    protected void KeepPlanProblem(string heading, string? text)
    {
        TempData["PlanProblem"] = heading;
        TempData["PlanProblemText"] = text ?? "That didn’t go through. Please try again.";
    }

    protected PlanWaitingViewModel? TakePlanProblem(RoomDto room, string from) =>
        TempData["PlanProblem"] is string heading
            ? PlanWaiting.Problem(room, from, heading, (string)TempData["PlanProblemText"]!)
            : null;

    /// <summary>
    /// Ends a post. Outsiders get 404 and members without the right get 403, as before.
    /// Any other refusal shows the service's message on the next page.
    /// </summary>
    protected IActionResult Finish(RoomResult result, IActionResult nextPage)
    {
        if (result.Outcome == RoomOutcome.NotFound) return NotFound();
        if (result.Outcome == RoomOutcome.Forbidden) return StatusCode(StatusCodes.Status403Forbidden);
        if (result.Outcome != RoomOutcome.Ok) ShowToast(result.Message ?? "That didn’t go through. Please try again.");
        return nextPage;
    }
}
