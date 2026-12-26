using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>The requests of groups, and the pages of an event organiser: about, packages, past events and features.</summary>
public partial class WorkspaceController
{
    // ---------- requests ----------

    /// <summary>For an organiser this is the yes to a new event: the customer can now open a studio.</summary>
    [HttpPost]
    public async Task<IActionResult> StartRequest(int id, CancellationToken token)
    {
        if (await hub.MineAsync(User.UserId(), token) is { PartnerType: "events" })
            return Finish(await briefs.AcceptAsync(id, User.UserId(), token), "Accepted. The customer can open your Event Studio now.");
        return await MoveAsync(id, ReservationAction.Start, "Request in progress.", token);
    }

    [HttpPost]
    public Task<IActionResult> ConfirmRequest(int id, CancellationToken token) =>
        MoveAsync(id, ReservationAction.Confirm, "Request confirmed. The group can see the updated status.", token);

    [HttpGet]
    public Task<IActionResult> CancelRequest(int id, CancellationToken token) =>
        RequestDialogAsync("_CancelRequest", id, token);

    /// <summary>Takes back a confirmation. The group always reads why.</summary>
    [HttpPost]
    public Task<IActionResult> CancelRequest(int id, string? reason, CancellationToken token) =>
        MoveAsync(id, ReservationAction.Cancel, "Reservation cancelled. The group has been told.", token, reason);

    [HttpGet]
    public Task<IActionResult> DeclineRequest(int id, CancellationToken token) =>
        RequestDialogAsync("_Decline", id, token);

    private async Task<IActionResult> RequestDialogAsync(string view, int id, CancellationToken token) =>
        await hub.MineAsync(User.UserId(), token) is { } partner && await requests.InquiryAsync(partner, id, token) is { } request ? PartialView(view, request) : NotFound();

    /// <summary>The reason is optional. The group reads it as the provider's reply.</summary>
    [HttpPost]
    public Task<IActionResult> DeclineRequest(int id, string? reason, CancellationToken token) =>
        MoveAsync(id, ReservationAction.Decline, "Request declined.", token, reason);

    private async Task<IActionResult> MoveAsync(int id, ReservationAction action, string done, CancellationToken token, string? reason = null)
    {
        if (await hub.MineAsync(User.UserId(), token) is not { } partner) return NotFound();
        // An event is confirmed by its customer in the studio. The organiser can only say no, or cancel.
        if (partner.PartnerType == "events")
            return action is ReservationAction.Decline or ReservationAction.Cancel
                ? Finish(await studio.EndAsync(id, User.UserId(), reason, token), done) : NotFound();
        return Finish(await requests.MoveAsync(partner.Id, id, User.UserId(), action, token, reason), done);
    }

    [HttpPost]
    public async Task<IActionResult> Reply(int id, string? message, CancellationToken token) =>
        Finish(await conversations.SendAsync(id, User.UserId(), message ?? "", token), "Reply sent.");

    // ---------- about ----------

    [HttpGet]
    public async Task<IActionResult> About(CancellationToken token)
    {
        var cities = await applications.CitiesAsync(token);
        var served = await hub.MineAsync(User.UserId(), token) is { } partner
            ? await coverage.GetAsync(partner.Id, User.UserId(), token) : null;
        return await ShowAsync(nameof(About), token, model => { model.Cities = cities; model.ServiceCityIds = served ?? []; });
    }

    [HttpPost]
    public Task<IActionResult> About(EventAboutInput input, CancellationToken token)
    {
        var map = MapLocation.Link(input.MapLocation);
        if (map.Length == 0 && !string.IsNullOrWhiteSpace(input.MapLocation))
            return Task.FromResult(Refuse("Enter a valid Maps link or coordinates."));
        var point = MapLocation.Coordinates(map);
        return SaveEventAsync(partner => hub.SaveContactAsync(partner,
            input with { MapLocation = map, Latitude = point?.Latitude, Longitude = point?.Longitude }, token), "About details saved.", token);
    }

    [HttpPost]
    public async Task<IActionResult> ServiceCities(int[]? cityIds, CancellationToken token) =>
        await hub.MineAsync(User.UserId(), token) is { } partner
            ? Finish(await coverage.SaveAsync(partner.Id, User.UserId(), cityIds ?? [], token), "Cities saved.") : NotFound();

    // ---------- packages, past events and features ----------

    [HttpGet]
    public Task<IActionResult> Packages(CancellationToken token) => ShowAsync(nameof(Packages), token);

    [HttpGet]
    public Task<IActionResult> PastEvents(CancellationToken token) => ShowAsync(nameof(PastEvents), token);

    /// <summary>The items customers can put in their basket.</summary>
    [HttpGet]
    public Task<IActionResult> Catalogue(CancellationToken token) => ShowAsync(nameof(Catalogue), token);

    /// <summary>The address before the catalogue had its own page.</summary>
    [HttpGet]
    public IActionResult Features() => RedirectToActionPermanent(nameof(Catalogue));

    [HttpGet]
    public async Task<IActionResult> EventRules(CancellationToken token)
    {
        var rules = await hub.MineAsync(User.UserId(), token) is { PartnerType: "events" } partner ? await events.RulesAsync(partner.Id, token) : null;
        return await ShowAsync(nameof(EventRules), token, model => model.EventRules = rules);
    }

    [HttpPost]
    public Task<IActionResult> EventRules(EventRulesInput input, CancellationToken token) =>
        SaveEventAsync(partner => events.SaveRulesAsync(partner.Id, input, token), "Your rules are saved.", token);

    [HttpGet]
    public Task<IActionResult> Package(int? id, CancellationToken token) => DialogAsync("_Package", model => id is null
        ? new EventPackageDto(0, "", "", 0, (short)(model.Events?.Packages.Count ?? 0), false, [])
        : model.Events?.Packages.FirstOrDefault(row => row.Id == id), token);

    [HttpPost]
    public Task<IActionResult> Package(int? id, EventPackageInput input, CancellationToken token) =>
        SaveEventAsync(partner => events.PackageAsync(partner.Id, id, input, token), "Package saved.", token);

    [HttpPost]
    public Task<IActionResult> ShowPackage(int id, bool hidden, CancellationToken token) =>
        SaveEventAsync(partner => events.PackageVisibilityAsync(partner.Id, id, hidden, token), null, token);

    [HttpGet]
    public Task<IActionResult> PastEvent(int? id, CancellationToken token) => DialogAsync("_PastEvent", model => id is null
        ? new PastEventDto(0, "", default, "", []) : model.Events?.PastEvents.FirstOrDefault(row => row.Id == id), token);

    [HttpPost]
    public Task<IActionResult> PastEvent(int? id, PartnerEventInput input, CancellationToken token) =>
        SaveEventAsync(partner => events.PastEventAsync(partner.Id, id, input, token), "Past event saved.", token);

    [HttpPost]
    public Task<IActionResult> RemovePastEvent(int id, CancellationToken token) =>
        SaveEventAsync(partner => events.RemovePastEventAsync(partner.Id, id, hub.RetirePhoto, token), "Past event removed.", token);

    [HttpGet]
    public Task<IActionResult> Feature(int? id, CancellationToken token) => DialogAsync("_Feature", model => id is null
        ? new EventFeatureDto(0, "", 0, "per_item", false, "furniture") : model.Events?.Features.FirstOrDefault(row => row.Id == id), token);

    [HttpPost, RequestSizeLimit(PhotoRequestLimit)]
    public Task<IActionResult> Feature(int? id, EventFeatureInput input, CancellationToken token) =>
        SaveEventAsync(partner => events.FeatureAsync(partner.Id, id, input, hub.StorePhotoAsync, hub.RetirePhoto, token), "Item saved.", token);

    [HttpPost]
    public Task<IActionResult> ShowFeature(int id, bool hidden, CancellationToken token) =>
        SaveEventAsync(partner => events.FeatureVisibilityAsync(partner.Id, id, hidden, token), null, token);

    // ---------- the photos of a package or a past event ----------

    [HttpGet]
    public Task<IActionResult> EventPhoto(int? id, EventPhotoOwner owner, int ownerId, CancellationToken token) => DialogAsync("_EventPhoto", model =>
    {
        var photos = owner == EventPhotoOwner.Package ? model.Events?.Packages.FirstOrDefault(row => row.Id == ownerId)?.Photos
            : model.Events?.PastEvents.FirstOrDefault(row => row.Id == ownerId)?.Photos;
        var photo = id is null ? new EventPhotoDto(0, null, "table", "sunset", "") : photos?.FirstOrDefault(row => row.Id == id);
        return photos is null || photo is null ? null : new EventPhotoDialog(photo, owner, ownerId);
    }, token);

    [HttpPost, RequestSizeLimit(PhotoRequestLimit)]
    public Task<IActionResult> EventPhoto(int? id, EventPhotoOwner owner, int ownerId, HubPhotoInput input, CancellationToken token) =>
        SaveEventAsync(partner => events.PhotoAsync(partner.Id, owner, ownerId, id, input, hub.StorePhotoAsync, hub.RetirePhoto, token), "Photo saved.", token);

    [HttpPost]
    public Task<IActionResult> RemoveEventPhoto(int id, EventPhotoOwner owner, int ownerId, CancellationToken token) =>
        SaveEventAsync(partner => events.RemovePhotoAsync(partner.Id, owner, ownerId, id, hub.RetirePhoto, token), null, token);

    private Task<IActionResult> SaveEventAsync(Func<Partner, Task<RoomResult>> change, string? done, CancellationToken token) =>
        SaveAsync(partner => partner.PartnerType == "events" ? change(partner) : Task.FromResult(RoomResult.NotFound), done, token);
}
