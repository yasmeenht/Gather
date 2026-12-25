using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Rooms;
using MasterpieceMVC.Services.Tours;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>What a guide offers: tours, their fixed dates and the hours the guide works.</summary>
public partial class WorkspaceController
{
    [HttpGet]
    public Task<IActionResult> Tours(CancellationToken token) => ShowAsync(nameof(Tours), token);

    /// <summary>The old address of this page.</summary>
    [HttpGet]
    public IActionResult Services() => RedirectToAction(nameof(Tours));

    /// <summary>copy: start from another tour. place: start from a place the guide listed before tours existed. Also open during the setup.</summary>
    [HttpGet]
    public async Task<IActionResult> Tour(int? id, int? copy, int? place, [FromServices] TourService tours, CancellationToken token)
    {
        if (await hub.MineAsync(User.UserId(), token) is not { } partner || await tours.EditorAsync(partner, id, copy, place, token) is not { } editor) return NotFound();
        ViewData["PortalPage"] = nameof(Tours);
        return View(editor);
    }

    [HttpPost, RequestSizeLimit(PhotoRequestLimit)]
    public async Task<IActionResult> Tour(int? id, TourInput input, IFormFile? photo, [FromServices] TourService tours, CancellationToken token)
    {
        if (await hub.MineAsync(User.UserId(), token) is not { } partner) return NotFound();
        var result = !ModelState.IsValid ? RoomResult.Invalid(ModelState.Values.SelectMany(value => value.Errors).First().ErrorMessage)
            : await hub.WriteAsync(partner.Id, User.UserId(), async row =>
            {
                string? url = null;
                if (photo is not null)
                {
                    var upload = await hub.StorePhotoAsync(photo, token);
                    if (upload.Url is null) return RoomResult.Invalid(upload.Error!);
                    url = upload.Url;
                }
                return await tours.SaveAsync(row, id, input, url, hub.RetirePhoto, token);
            }, token);
        if (result.Outcome == RoomOutcome.NotFound) return NotFound();
        if (result.Outcome == RoomOutcome.Ok)
        {
            TempData["Toast"] = id is null ? "Tour added." : "Tour saved.";
            return RedirectToAction(nameof(Tours), new { id = "" });
        }
        // The page comes back with everything the guide typed.
        if (await tours.EditorAsync(partner, id, input, token) is not { } editor) return NotFound();
        editor.Problem = result.Message;
        ViewData["PortalPage"] = nameof(Tours);
        return View(editor);
    }

    [HttpPost]
    public Task<IActionResult> PauseTour(int id, bool paused, [FromServices] TourService tours, CancellationToken token) =>
        SaveAsync(partner => tours.PauseAsync(partner, id, paused, token), paused ? "Tour paused. Groups no longer get it as a suggestion." : "Groups can find this tour again.", token);

    [HttpPost]
    public Task<IActionResult> RemoveTour(int id, CancellationToken token) =>
        SaveAsync(partner => listings.RemoveAsync(partner, id, "tour", token), "Tour removed.", token);

    [HttpPost]
    public Task<IActionResult> RemoveGuidePlace(int id, CancellationToken token) =>
        SaveAsync(partner => listings.RemoveAsync(partner, id, "guide_place", token), "Place removed.", token);

    // ---------- fixed dates ----------

    [HttpGet]
    public async Task<IActionResult> TourDates([FromServices] TourService tours, CancellationToken token)
    {
        if (await ReadyPartnerAsync(token) is not { } partner) return NotReady();
        return await tours.DatesAsync(partner, token) is { } page ? View(page) : NotFound();
    }

    [HttpGet]
    public async Task<IActionResult> TourDate(int? id, int? tourId, [FromServices] TourService tours, CancellationToken token) =>
        await hub.MineAsync(User.UserId(), token) is { } partner && await tours.DateDialogAsync(partner, id, tourId, token) is { } dialog ? PartialView("_TourDate", dialog) : NotFound();

    [HttpPost]
    public Task<IActionResult> TourDate(int? id, TourDateInput input, [FromServices] TourService tours, CancellationToken token) =>
        SaveAsync(partner => id is { } date ? tours.ChangeSeatsAsync(partner, date, input.Seats, input.OtherSeats, token) : tours.AddDatesAsync(partner, input, token),
            id.HasValue ? "Seats saved." : input.Repeat > 1 ? "Dates added." : "Date added.", token);

    [HttpGet]
    public async Task<IActionResult> CancelTourDate(int id, [FromServices] TourService tours, CancellationToken token) =>
        await hub.MineAsync(User.UserId(), token) is { } partner && await tours.CancelDialogAsync(partner, id, token) is { } dialog ? PartialView("_CancelTourDate", dialog) : NotFound();

    [HttpPost]
    public Task<IActionResult> CancelTourDate(int id, string? reason, [FromServices] TourService tours, CancellationToken token) =>
        SaveAsync(partner => tours.CancelAsync(partner, id, reason, token), "Date cancelled.", token);

    // ---------- working hours ----------

    [HttpGet]
    public Task<IActionResult> Availability(CancellationToken token) => ShowAsync(nameof(Availability), token);

    [HttpPost]
    public Task<IActionResult> GuideTimes(GuideTimesInput input, CancellationToken token) =>
        SaveAsync(partner => Task.FromResult(TourService.SaveTimes(partner, input)), null, token);
}
