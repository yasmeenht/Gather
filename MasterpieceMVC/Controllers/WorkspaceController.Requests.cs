using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Models.ViewModels.Requests;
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

    /// <summary>open: the request whose conversation opens at once (from a notification).</summary>
    [HttpGet]
    public Task<IActionResult> Requests(int? open, CancellationToken token)
    {
        ViewData["OpenRequest"] = open;
        return ShowAsync(nameof(Requests), token);
    }

    [HttpPost]
    public Task<IActionResult> StartRequest(int id, CancellationToken token) =>
        MoveAsync(id, ReservationAction.Start, "Request in progress.", token);

    [HttpPost]
    public Task<IActionResult> ConfirmRequest(int id, CancellationToken token) =>
        MoveAsync(id, ReservationAction.Confirm, "Request confirmed. The group can see the updated status.", token);

    [HttpGet]
    public Task<IActionResult> CancelRequest(int id, CancellationToken token) =>
        DialogAsync("_CancelRequest", model => model.Requests.FirstOrDefault(row => row.Id == id.ToString()), token);

    /// <summary>Takes back a confirmation. The group always reads why.</summary>
    [HttpPost]
    public Task<IActionResult> CancelRequest(int id, string? reason, CancellationToken token) =>
        MoveAsync(id, ReservationAction.Cancel, "Reservation cancelled. The group has been told.", token, reason);

    [HttpGet]
    public Task<IActionResult> DeclineRequest(int id, CancellationToken token) =>
        DialogAsync("_Decline", model => model.Requests.FirstOrDefault(row => row.Id == id.ToString()), token);

    /// <summary>The reason is optional. The group reads it as the provider's reply.</summary>
    [HttpPost]
    public Task<IActionResult> DeclineRequest(int id, string? reason, CancellationToken token) =>
        MoveAsync(id, ReservationAction.Decline, "Request declined.", token, reason);

    private async Task<IActionResult> MoveAsync(int id, ReservationAction action, string done, CancellationToken token, string? reason = null) =>
        await hub.MineAsync(User.UserId(), token) is { } partner
            ? Finish(await requests.MoveAsync(partner.Id, id, User.UserId(), action, token, reason), done) : NotFound();

    /// <summary>The conversation about one request. Opening it marks the group's messages as read.</summary>
    [HttpGet]
    public async Task<IActionResult> Reply(int id, CancellationToken token)
    {
        if (await ModelAsync(token) is not { } model || model.Requests.FirstOrDefault(row => row.Id == id.ToString()) is not { } request)
            return NotFound();
        return await conversations.OpenAsync(id, User.UserId(), token) is { } thread
            ? PartialView("_Reply", new ReplyDialog(id, request.From, thread.Messages)) : NotFound();
    }

    [HttpPost]
    public async Task<IActionResult> Reply(int id, string? message, CancellationToken token) =>
        Finish(await conversations.SendAsync(id, User.UserId(), message ?? "", token), "Reply sent.");

    // ---------- price offers for an event ----------

    [HttpGet]
    public Task<IActionResult> EventOffer(int id, CancellationToken token) => DialogAsync("_EventOffer", model =>
        model.Events is { } sections && model.Requests.FirstOrDefault(row => row.Id == id.ToString()) is { Plan.Intent: "brief" } request
            ? EventOfferDialog.For(request, sections) : null, token);

    [HttpPost]
    public async Task<IActionResult> EventOffer(int id, EventOfferInput input, CancellationToken token)
    {
        if (!ModelState.IsValid) return Refuse("The offer could not be saved. Check the quantities and try again.");
        // A form sends an empty note as null; an offer keeps it as an empty text.
        input = input with { Lines = input.Lines.Select(line => line with { Note = line.Note ?? "" }).ToArray() };
        return await hub.MineAsync(User.UserId(), token) is { } partner
            ? Finish(await offers.SaveOfferAsync(partner.Id, id, User.UserId(), input, token), "Offer sent.") : NotFound();
    }

    // ---------- about ----------

    [HttpGet]
    public async Task<IActionResult> About(CancellationToken token)
    {
        var cities = await applications.CitiesAsync(token);
        var served = await hub.MineAsync(User.UserId(), token) is { } partner
            ? await offers.GetCoverageAsync(partner.Id, User.UserId(), token) : null;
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
            ? Finish(await offers.SaveCoverageAsync(partner.Id, User.UserId(), cityIds ?? [], token), "Cities saved.") : NotFound();

    // ---------- packages, past events and features ----------

    [HttpGet]
    public Task<IActionResult> Packages(CancellationToken token) => ShowAsync(nameof(Packages), token);

    [HttpGet]
    public Task<IActionResult> PastEvents(CancellationToken token) => ShowAsync(nameof(PastEvents), token);

    [HttpGet]
    public Task<IActionResult> Features(CancellationToken token) => ShowAsync(nameof(Features), token);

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
        ? new EventFeatureDto(0, "", 0, "per_event", false) : model.Events?.Features.FirstOrDefault(row => row.Id == id), token);

    [HttpPost]
    public Task<IActionResult> Feature(int? id, EventFeatureInput input, CancellationToken token) =>
        SaveEventAsync(partner => events.FeatureAsync(partner.Id, id, input, token), "Feature saved.", token);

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
