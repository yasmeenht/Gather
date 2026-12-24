using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.FinalPlan;
using MasterpieceMVC.Models.ViewModels.Requests;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>The locked plan of a room, and the reservations that belong to it. Joined members only (404 otherwise).</summary>
[Authorize]
[TypeFilter<ParticipantFilter>]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class FinalPlanController(PlanPageService plans, FinalPlanPageService page, FinalPlanService finalPlans,
    ReservationPageService reservations, RequestService requests, PlanBriefService briefs) : RoomPageController
{
    [HttpGet]
    public async Task<IActionResult> Index(int? id, CancellationToken token)
    {
        if (id is null) return Redirect(PageLinks.Rooms);
        var room = await plans.RoomAsync(id.Value, User.UserId(), User.FullName(), token);
        if (room is null) return NotFound();
        if (room.AdminStatus == "Suspended") return View("Suspended");
        if (room.Stage is not ("final" or "done")) return View("NotLocked", room);

        var model = room.Type == "other" && room.EventPlan is null ? null : await page.BuildAsync(room, User.UserId(), token);
        return model is null ? View("Unavailable") : View(model);
    }

    /// <summary>The plan in a few lines with a message to share. Loaded after the page, because the AI may word the message.</summary>
    [HttpGet]
    public async Task<IActionResult> Brief(int id, CancellationToken token)
    {
        var brief = await briefs.BriefAsync(id, User.UserId(), token);
        ViewData["RoomId"] = id;
        return brief is null ? NoContent() : PartialView("_Brief", brief);
    }

    /// <summary>The locked plan as a calendar file.</summary>
    [HttpGet]
    public async Task<IActionResult> Calendar(int id, CancellationToken token)
    {
        var facts = await briefs.FactsAsync(id, User.UserId(), token);
        if (facts is null) return NotFound();
        var bytes = System.Text.Encoding.UTF8.GetBytes(PlanBriefService.Calendar(facts, DateTime.UtcNow));
        return File(bytes, "text/calendar; charset=utf-8", $"gather-plan-{id}.ics");
    }

    [HttpPost]
    public async Task<IActionResult> Complete(int id, CancellationToken token)
    {
        var result = await finalPlans.CompleteAsync(id, User.UserId(), token);
        return Finish(result, result.Outcome == RoomOutcome.Ok
            ? Redirect(PageLinks.Gallery(id.ToString()))
            : RedirectToAction(nameof(Index), new { id }));
    }

    // ---------- reservations ----------

    /// <summary>The request dialog for the chosen place or for a guide.</summary>
    [HttpGet]
    public async Task<IActionResult> Reserve(int id, int partnerId, string? language, CancellationToken token)
    {
        var plan = await PlanAsync(id, token);
        if (plan is null) return NotFound();
        if (!plan.IsManager) return StatusCode(StatusCodes.Status403Forbidden);
        var model = await reservations.RequestAsync(plan, partnerId, language, token);
        return model is null ? NotFound() : PartialView("_Reserve", model);
    }

    /// <summary>Sends the request. The date, time and group size are read from the plan again, never from the form.</summary>
    [HttpPost]
    public async Task<IActionResult> Reserve(int id, ReserveViewModel form, CancellationToken token)
    {
        var plan = await PlanAsync(id, token);
        if (plan is null) return NotFound();
        if (!plan.IsManager) return StatusCode(StatusCodes.Status403Forbidden);
        var model = await reservations.RequestAsync(plan, form.PartnerId, form.Language, token);
        if (model is null) return NotFound();
        model.Note = form.Note;
        if (!ModelState.IsValid) return PartialView("_Reserve", model);

        var result = await requests.CreateAsync(id, User.UserId(), new ReservationInput(model.PartnerId, model.Date, model.Time,
            model.GroupSize, model.Note ?? "", model.SessionId, model.GuidePlaceId, model.LanguageId), token);
        if (result.Outcome == RoomOutcome.Ok) return PartialView("_Reserved", model);

        ModelState.AddModelError("", result.Message ?? "This provider can’t take requests right now.");
        return PartialView("_Reserve", model);
    }

    [HttpGet]
    public async Task<IActionResult> Withdraw(int id, int requestId, CancellationToken token)
    {
        var request = (await requests.ForRoomAsync(id, User.UserId(), token))?.FirstOrDefault(row => row.Id == requestId);
        return request is null ? NotFound() : PartialView("_Withdraw", request);
    }

    /// <summary>Only a pending request can be withdrawn; a confirmed one is between the group and the provider.</summary>
    [HttpPost, ActionName("Withdraw")]
    public async Task<IActionResult> WithdrawRequest(int id, int requestId, CancellationToken token)
    {
        var result = await requests.WithdrawAsync(id, requestId, User.UserId(), token);
        if (result.Outcome is not (RoomOutcome.Invalid or RoomOutcome.Conflict)) return Finish(result, NoContent());
        // The provider may have answered in the meantime.
        ModelState.AddModelError("", result.Message!);
        return await Withdraw(id, requestId, token);
    }

    private async Task<RoomReservations?> PlanAsync(int id, CancellationToken token)
    {
        var room = await plans.JoinedRoomAsync(id, User.UserId(), User.FullName(), token);
        if (room is null || room.AdminStatus == "Suspended") return null;
        var (options, _) = await plans.OptionsAsync(room, User.UserId(), token);
        return await reservations.ForRoomAsync(room, options, User.UserId(), token);
    }
}
