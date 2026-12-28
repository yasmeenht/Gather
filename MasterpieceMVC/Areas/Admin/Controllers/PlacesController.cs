using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.ViewModels.Admin;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Admin;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>The catalogue of places.</summary>
public class PlacesController(AdminPlaceService places) : AdminControllerBase
{
    private const int PageSize = 8;

    [HttpGet]
    public async Task<IActionResult> Index(string? q, string? status, CancellationToken token, int page = 1) =>
        View(new PlacesPage(q, status, await places.ListAsync(q, status, page, PageSize, token)));

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken token) =>
        await places.FindAsync(id, token) is { } place ? PartialView("_Details", place) : NotFound();

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken token) => await FormAsync(null, null, token);

    [HttpPost]
    public Task<IActionResult> Create(PlaceInput input, CancellationToken token) => SaveAsync(null, input, token);

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken token) =>
        await places.FindAsync(id, token) is not { } place ? NotFound()
            : await FormAsync(id, new(place.Name, place.Kind, place.Category, place.CityId, place.Area, place.PriceFrom, place.Website,
                place.Reservation, place.Notes, place.TownSection, place.MandatoryFeePerPerson, null, place.OpensAt, place.ClosesAt,
                [.. Enumerable.Range(0, 7).Where(day => Weekdays.Has(place.ClosedWeekdays, (DayOfWeek)day))]), token);

    [HttpPost]
    public Task<IActionResult> Edit(int id, PlaceInput input, CancellationToken token) => SaveAsync(id, input, token);

    [HttpGet]
    public async Task<IActionResult> Status(int id, string status, CancellationToken token) =>
        await places.FindAsync(id, token) is { } place
            ? PartialView("_Confirm", new ConfirmDialog("Change visibility", $"{(status == "hidden" ? "Hide" : "Publish")} {place.Name}?")) : NotFound();

    [HttpPost, ActionName("Status")]
    public async Task<IActionResult> SaveStatus(int id, string status, CancellationToken token) =>
        Finish(await places.StatusAsync(id, status, User.UserId(), token), "Visibility updated");

    /// <summary>A refused form stays open with what was typed.</summary>
    private async Task<IActionResult> SaveAsync(int? id, PlaceInput input, CancellationToken token)
    {
        var problem = ModelState.Values.SelectMany(value => value.Errors).FirstOrDefault()?.ErrorMessage;
        if (problem is null)
        {
            var result = await places.SaveAsync(id, User.UserId(), input, token);
            if (result.StatusCode != 400) return Finish(result, id is null ? "Place added" : "Place updated");
            problem = result.Message;
        }
        TempData["Toast"] = problem;
        return await FormAsync(id, input, token);
    }

    private async Task<IActionResult> FormAsync(int? id, PlaceInput? input, CancellationToken token) =>
        PartialView("_Form", new PlaceForm(id, input, await places.CitiesAsync(token)));
}
