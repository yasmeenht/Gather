using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers.Api;

[Authorize]
[ApiController]
[Route("api/hub/{partnerId:int}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class HubApiController(HubService hub, ListingService listings, EventProfileService events,
    RequestService requests) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Workspace(int partnerId, CancellationToken token)
    {
        var partner = await hub.FindOwnedAsync(partnerId, User.UserId(), token);
        return partner is null ? NotFound() : Ok(await hub.WorkspaceAsync(partner, token));
    }

    [HttpGet("requests")]
    public async Task<IActionResult> Reservations(int partnerId, CancellationToken token) =>
        await requests.ForOwnerAsync(partnerId, User.UserId(), token) is { } result ? Ok(result) : NotFound();

    [HttpPost("requests/{id:int}/start")]
    public Task<IActionResult> StartReservation(int partnerId, int id, CancellationToken token) =>
        MoveReservation(partnerId, id, ReservationAction.Start, token);

    [HttpPost("requests/{id:int}/confirm")]
    public Task<IActionResult> ConfirmReservation(int partnerId, int id, CancellationToken token) =>
        MoveReservation(partnerId, id, ReservationAction.Confirm, token);

    [HttpPost("requests/{id:int}/decline")]
    public async Task<IActionResult> DeclineReservation(int partnerId, int id,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] DeclineInput? input, CancellationToken token) =>
        Answer(await requests.MoveAsync(partnerId, id, User.UserId(), ReservationAction.Decline, token, input?.Reason));

    public sealed record DeclineInput(string? Reason);

    [HttpPost("requests/{id:int}/undo")]
    public Task<IActionResult> UndoReservation(int partnerId, int id, CancellationToken token) =>
        MoveReservation(partnerId, id, ReservationAction.Undo, token);

    private async Task<IActionResult> MoveReservation(int partnerId, int id, ReservationAction action, CancellationToken token) =>
        Answer(await requests.MoveAsync(partnerId, id, User.UserId(), action, token));

    [HttpGet("menu")]
    public async Task<IActionResult> Menu(int partnerId, CancellationToken token)
    {
        var menu = await listings.ListMenuAsync(partnerId, User.UserId(), token);
        return menu is null ? NotFound() : Ok(menu);
    }

    [HttpPost("gallery/add")]
    [RequestSizeLimit(HubService.PhotoLimit + 65536)]
    public Task<IActionResult> AddPhoto(int partnerId, [FromForm] HubPhotoInput input, CancellationToken token) =>
        Write(partnerId, partner => hub.PhotoAsync(partner, null, input, token), token);

    [HttpPost("gallery/{id:int}/edit")]
    [RequestSizeLimit(HubService.PhotoLimit + 65536)]
    public Task<IActionResult> EditPhoto(int partnerId, int id, [FromForm] HubPhotoInput input, CancellationToken token) =>
        Write(partnerId, partner => hub.PhotoAsync(partner, id, input, token), token);

    [HttpPost("profile")]
    [HttpPut("profile")]
    public Task<IActionResult> Profile(int partnerId, HubProfileInput input, CancellationToken token) =>
        Write(partnerId, partner => hub.ProfileAsync(partner, input, token), token);

    [HttpPost("capacity")]
    public Task<IActionResult> Capacity(int partnerId, HubCapacityInput input, CancellationToken token) =>
        Write(partnerId, partner => Task.FromResult(HubService.Capacity(partner, input)), token);

    [HttpPost("hours")]
    public Task<IActionResult> Hours(int partnerId, HubHoursInput input, CancellationToken token) =>
        Write(partnerId, partner => hub.HoursAsync(partner, input, token), token);

    /// <summary>Q8: a draft tagline, story and existing tags for the partner to edit. Saves nothing; owner only (404 otherwise).</summary>
    [HttpPost("listing-draft")]
    public async Task<IActionResult> ListingDraft(int partnerId, ListingDraftInput input, [FromServices] ListingDraftWriter writer,
        CancellationToken token) =>
        await writer.DraftAsync(partnerId, User.UserId(), input, token) is { } draft ? Ok(draft) : NotFound();

    [HttpPost("profile/tags")]
    public Task<IActionResult> Tags(int partnerId, HubTagsInput input, CancellationToken token) =>
        Write(partnerId, partner => hub.TagsAsync(partner, input, token), token);

    [HttpPost("settings")]
    public Task<IActionResult> Settings(int partnerId, HubSettingsInput input, CancellationToken token) =>
        Write(partnerId, partner => Task.FromResult(HubService.Settings(partner, input)), token);

    [HttpPost("settings/accept-groups")]
    public Task<IActionResult> AcceptGroups(int partnerId, HubAcceptGroupsInput input, CancellationToken token) =>
        Write(partnerId, partner => Set(() => partner.AcceptGroups = input.AcceptGroups), token);

    [HttpPost("setup")]
    public Task<IActionResult> Setup(int partnerId, HubSetupInput input, CancellationToken token) =>
        Write(partnerId, partner => Set(() => partner.SetupStep = input.Step), token);

    [HttpPost("publish")]
    public Task<IActionResult> Publish(int partnerId, CancellationToken token) =>
        Write(partnerId, partner => hub.PublishAsync(partner, token), token, HubService.PublishGateMessage);

    [HttpPost("unpublish")]
    public async Task<IActionResult> Unpublish(int partnerId, CancellationToken token) =>
        Answer(await hub.PauseAsync(partnerId, User.UserId(), token));

    [HttpPost("gallery/{id:int}/cover")]
    public Task<IActionResult> CoverPhoto(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, partner => hub.PhotoActionAsync(partner, id, true, token), token);

    [HttpPost("gallery/{id:int}/remove")]
    public Task<IActionResult> RemovePhoto(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, partner => hub.PhotoActionAsync(partner, id, false, token), token);

    [HttpPost("notices/{id:int}/read")]
    public Task<IActionResult> ReadNotice(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, partner => hub.ReadNoticeAsync(partner, id, token), token);

    [HttpPost("activities/add")]
    public Task<IActionResult> AddActivity(int partnerId, HubActivityInput input, CancellationToken token) =>
        Write(partnerId, partner => listings.ActivityAsync(partner, null, input, token), token);

    [HttpPost("activities/{id:int}/edit")]
    public Task<IActionResult> EditActivity(int partnerId, int id, HubActivityInput input, CancellationToken token) =>
        Write(partnerId, partner => listings.ActivityAsync(partner, id, input, token), token);

    [HttpPost("activities/{id:int}/pause")]
    public Task<IActionResult> PauseActivity(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, partner => listings.ActivityStatusAsync(partner, id, true, token), token);

    [HttpPost("activities/{id:int}/resume")]
    public Task<IActionResult> ResumeActivity(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, partner => listings.ActivityStatusAsync(partner, id, false, token), token);

    [HttpPost("activities/{id:int}/delete")]
    public Task<IActionResult> DeleteActivity(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, partner => listings.RemoveAsync(partner, id, "activity", token), token);

    [HttpPost("sessions/add")]
    public Task<IActionResult> AddSession(int partnerId, HubSessionInput input, CancellationToken token) =>
        Write(partnerId, partner => listings.SessionAsync(partner, null, input, token), token);

    [HttpPost("sessions/{id:int}/edit")]
    public Task<IActionResult> EditSession(int partnerId, int id, HubSessionInput input, CancellationToken token) =>
        Write(partnerId, partner => listings.SessionAsync(partner, id, input, token), token);

    [HttpPost("sessions/{id:int}/cancel")]
    public Task<IActionResult> CancelSession(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, partner => listings.SessionStatusAsync(partner, id, "cancelled", token), token);

    [HttpPost("sessions/{id:int}/reopen")]
    public Task<IActionResult> ReopenSession(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, partner => listings.SessionStatusAsync(partner, id, "open", token), token);

    [HttpPost("sessions/{id:int}/delete")]
    public Task<IActionResult> DeleteSession(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, partner => listings.SessionStatusAsync(partner, id, "delete", token), token);

    [HttpPost("sessions/{id:int}/bookings/add")]
    public Task<IActionResult> BookSession(int partnerId, int id, HubBookingInput input, CancellationToken token) =>
        Write(partnerId, partner => listings.BookAsync(partner, id, input, token), token);

    [HttpPost("offers/add")]
    public Task<IActionResult> AddOffer(int partnerId, HubOfferInput input, CancellationToken token) =>
        Write(partnerId, partner => listings.OfferAsync(partner, null, input, token), token);

    [HttpPost("offers/{id:int}/edit")]
    public Task<IActionResult> EditOffer(int partnerId, int id, HubOfferInput input, CancellationToken token) =>
        Write(partnerId, partner => listings.OfferAsync(partner, id, input, token), token);

    [HttpPost("offers/{id:int}/copy")]
    public Task<IActionResult> CopyOffer(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, partner => listings.OfferActionAsync(partner, id, true, token), token);

    [HttpPost("offers/{id:int}/end")]
    public Task<IActionResult> EndOffer(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, partner => listings.OfferActionAsync(partner, id, false, token), token);

    [HttpPost("offers/{id:int}/delete")]
    public Task<IActionResult> DeleteOffer(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, partner => listings.RemoveAsync(partner, id, "offer", token), token);

    [HttpPost("guide-places/add")]
    public Task<IActionResult> AddGuidePlace(int partnerId, HubGuidePlaceInput input, CancellationToken token) =>
        Write(partnerId, partner => listings.GuidePlaceAsync(partner, null, input, token), token);

    [HttpPost("guide-places/{id:int}/edit")]
    public Task<IActionResult> EditGuidePlace(int partnerId, int id, HubGuidePlaceInput input, CancellationToken token) =>
        Write(partnerId, partner => listings.GuidePlaceAsync(partner, id, input, token), token);

    [HttpPost("guide-places/{id:int}/remove")]
    public Task<IActionResult> RemoveGuidePlace(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, partner => listings.RemoveAsync(partner, id, "guide_place", token), token);

    [HttpPost("guide-service")]
    public Task<IActionResult> GuideService(int partnerId, HubGuideServiceInput input, CancellationToken token) =>
        Write(partnerId, partner => listings.GuideServiceAsync(partner, input, token), token);

    [HttpPost("listings/{id:int}/request-review")]
    public Task<IActionResult> RequestReview(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, partner => listings.RequestReviewAsync(partner, id, token), token);

    [HttpPost("menu/items/add")]
    [Consumes("application/json")]
    public Task<IActionResult> AddMenuItem(int partnerId, MenuItemInput input, CancellationToken token) =>
        SaveMenuItem(partnerId, null, input, null, token);

    [HttpPost("menu/items/add")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(HubService.PhotoLimit + 65536)]
    public Task<IActionResult> AddMenuItemWithPhoto(int partnerId, [FromForm] MenuItemInput input, IFormFile photo, CancellationToken token) =>
        SaveMenuItem(partnerId, null, input, photo, token);

    [HttpPost("menu/items/{id:int}/edit")]
    [HttpPut("menu/items/{id:int}/edit")]
    [Consumes("application/json")]
    public Task<IActionResult> EditMenuItem(int partnerId, int id, MenuItemInput input, CancellationToken token) =>
        SaveMenuItem(partnerId, id, input, null, token);

    [HttpPost("menu/items/{id:int}/edit")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(HubService.PhotoLimit + 65536)]
    public Task<IActionResult> EditMenuItemWithPhoto(int partnerId, int id, [FromForm] MenuItemInput input, IFormFile photo, CancellationToken token) =>
        SaveMenuItem(partnerId, id, input, photo, token);

    [HttpPost("menu/items/{id:int}/hide")]
    public Task<IActionResult> HideMenuItem(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, _ => listings.SetMenuItemHiddenAsync(partnerId, User.UserId(), id, true, token), token);

    [HttpPost("menu/items/{id:int}/show")]
    public Task<IActionResult> ShowMenuItem(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, _ => listings.SetMenuItemHiddenAsync(partnerId, User.UserId(), id, false, token), token);

    [HttpPost("menu/categories/add")]
    public Task<IActionResult> AddMenuCategory(int partnerId, MenuCategoryInput input, CancellationToken token) =>
        Write(partnerId, _ => listings.SaveMenuCategoryAsync(partnerId, User.UserId(), null, input, token), token);

    [HttpPost("menu/categories/{id:int}/rename")]
    public Task<IActionResult> RenameMenuCategory(int partnerId, int id, MenuCategoryInput input, CancellationToken token) =>
        Write(partnerId, _ => listings.SaveMenuCategoryAsync(partnerId, User.UserId(), id, input, token), token);

    [HttpPost("menu/categories/{id:int}/delete")]
    public Task<IActionResult> DeleteMenuCategory(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, _ => listings.DeleteMenuCategoryAsync(partnerId, User.UserId(), id, token), token);

    private Task<IActionResult> SaveMenuItem(int partnerId, int? id, MenuItemInput input, IFormFile? photo, CancellationToken token) =>
        Write(partnerId, async partner =>
        {
            if (partner.PartnerType != "restaurant") return RoomResult.NotFound;
            string? uploadedUrl = null;
            if (photo is not null)
            {
                var upload = await hub.StorePhotoAsync(photo, token);
                if (upload.Url is null) return RoomResult.Invalid(upload.Error!);
                uploadedUrl = upload.Url;
            }

            return id is { } itemId
                ? await listings.UpdateMenuItemAsync(partnerId, User.UserId(), itemId, input, token, uploadedUrl)
                : await listings.CreateMenuItemAsync(partnerId, User.UserId(), input, token, uploadedUrl);
        }, token);

    [HttpPost("about")]
    public Task<IActionResult> SaveEventAbout(int partnerId, EventAboutInput input, CancellationToken token) =>
        WriteEvent(partnerId, partner => hub.SaveContactAsync(partner, input, token), token);

    [HttpGet("packages")]
    public Task<IActionResult> Packages(int partnerId, CancellationToken token) =>
        ReadEvent(partnerId, sections => sections.Packages, token);

    [HttpGet("past-events")]
    public Task<IActionResult> PastEvents(int partnerId, CancellationToken token) =>
        ReadEvent(partnerId, sections => sections.PastEvents, token);

    [HttpGet("features")]
    public Task<IActionResult> Features(int partnerId, CancellationToken token) =>
        ReadEvent(partnerId, sections => sections.Features, token);

    [HttpPost("packages/add")]
    public Task<IActionResult> AddPackage(int partnerId, EventPackageInput input, CancellationToken token) =>
        WriteEvent(partnerId, partner => events.PackageAsync(partner.Id, null, input, token), token);

    [HttpPost("packages/{id:int}/edit")]
    public Task<IActionResult> EditPackage(int partnerId, int id, EventPackageInput input, CancellationToken token) =>
        WriteEvent(partnerId, partner => events.PackageAsync(partner.Id, id, input, token), token);

    [HttpPost("packages/{id:int}/hide")]
    public Task<IActionResult> HidePackage(int partnerId, int id, CancellationToken token) =>
        WriteEvent(partnerId, partner => events.PackageVisibilityAsync(partner.Id, id, true, token), token);

    [HttpPost("packages/{id:int}/show")]
    public Task<IActionResult> ShowPackage(int partnerId, int id, CancellationToken token) =>
        WriteEvent(partnerId, partner => events.PackageVisibilityAsync(partner.Id, id, false, token), token);

    [HttpPost("past-events/add")]
    public Task<IActionResult> AddPastEvent(int partnerId, PartnerEventInput input, CancellationToken token) =>
        WriteEvent(partnerId, partner => events.PastEventAsync(partner.Id, null, input, token), token);

    [HttpPost("past-events/{id:int}/edit")]
    public Task<IActionResult> EditPastEvent(int partnerId, int id, PartnerEventInput input, CancellationToken token) =>
        WriteEvent(partnerId, partner => events.PastEventAsync(partner.Id, id, input, token), token);

    [HttpPost("past-events/{id:int}/remove")]
    public Task<IActionResult> RemovePastEvent(int partnerId, int id, CancellationToken token) =>
        WriteEvent(partnerId, partner => events.RemovePastEventAsync(partner.Id, id, hub.RetirePhoto, token), token);

    [HttpPost("features/add")]
    public Task<IActionResult> AddFeature(int partnerId, EventFeatureInput input, CancellationToken token) =>
        WriteEvent(partnerId, partner => events.FeatureAsync(partner.Id, null, input, token), token);

    [HttpPost("features/{id:int}/edit")]
    public Task<IActionResult> EditFeature(int partnerId, int id, EventFeatureInput input, CancellationToken token) =>
        WriteEvent(partnerId, partner => events.FeatureAsync(partner.Id, id, input, token), token);

    [HttpPost("features/{id:int}/hide")]
    public Task<IActionResult> HideFeature(int partnerId, int id, CancellationToken token) =>
        WriteEvent(partnerId, partner => events.FeatureVisibilityAsync(partner.Id, id, true, token), token);

    [HttpPost("features/{id:int}/show")]
    public Task<IActionResult> ShowFeature(int partnerId, int id, CancellationToken token) =>
        WriteEvent(partnerId, partner => events.FeatureVisibilityAsync(partner.Id, id, false, token), token);

    [HttpPost("packages/{id:int}/photos/add")]
    [RequestSizeLimit(HubService.PhotoLimit + 65536)]
    public Task<IActionResult> AddPackagePhoto(int partnerId, int id, [FromForm] HubPhotoInput input, CancellationToken token) =>
        EventPhoto(partnerId, EventPhotoOwner.Package, id, null, input, token);

    [HttpPost("packages/{id:int}/photos/{photoId:int}/edit")]
    [RequestSizeLimit(HubService.PhotoLimit + 65536)]
    public Task<IActionResult> EditPackagePhoto(int partnerId, int id, int photoId, [FromForm] HubPhotoInput input, CancellationToken token) =>
        EventPhoto(partnerId, EventPhotoOwner.Package, id, photoId, input, token);

    [HttpPost("packages/{id:int}/photos/{photoId:int}/remove")]
    public Task<IActionResult> RemovePackagePhoto(int partnerId, int id, int photoId, CancellationToken token) =>
        WriteEvent(partnerId, partner => events.RemovePhotoAsync(partner.Id, EventPhotoOwner.Package, id, photoId, hub.RetirePhoto, token), token);

    [HttpPost("past-events/{id:int}/photos/add")]
    [RequestSizeLimit(HubService.PhotoLimit + 65536)]
    public Task<IActionResult> AddPastEventPhoto(int partnerId, int id, [FromForm] HubPhotoInput input, CancellationToken token) =>
        EventPhoto(partnerId, EventPhotoOwner.PastEvent, id, null, input, token);

    [HttpPost("past-events/{id:int}/photos/{photoId:int}/edit")]
    [RequestSizeLimit(HubService.PhotoLimit + 65536)]
    public Task<IActionResult> EditPastEventPhoto(int partnerId, int id, int photoId, [FromForm] HubPhotoInput input, CancellationToken token) =>
        EventPhoto(partnerId, EventPhotoOwner.PastEvent, id, photoId, input, token);

    [HttpPost("past-events/{id:int}/photos/{photoId:int}/remove")]
    public Task<IActionResult> RemovePastEventPhoto(int partnerId, int id, int photoId, CancellationToken token) =>
        WriteEvent(partnerId, partner => events.RemovePhotoAsync(partner.Id, EventPhotoOwner.PastEvent, id, photoId, hub.RetirePhoto, token), token);

    private async Task<IActionResult> ReadEvent(int partnerId, Func<EventSectionsDto, object> select, CancellationToken token)
    {
        var partner = await hub.FindOwnedAsync(partnerId, User.UserId(), token);
        return partner?.PartnerType != "events" ? NotFound() : Ok(select(await events.SectionsAsync(partner.Id, true, token)));
    }

    private Task<IActionResult> WriteEvent(int partnerId, Func<Partner, Task<RoomResult>> change, CancellationToken token) =>
        Write(partnerId, partner => partner.PartnerType == "events" ? change(partner) : Task.FromResult(RoomResult.NotFound), token);

    private Task<IActionResult> EventPhoto(int partnerId, EventPhotoOwner owner, int id, int? photoId, HubPhotoInput input,
        CancellationToken token) => WriteEvent(partnerId, partner =>
            events.PhotoAsync(partner.Id, owner, id, photoId, input, hub.StorePhotoAsync, hub.RetirePhoto, token), token);

    private async Task<IActionResult> Write(int partnerId, Func<Partner, Task<RoomResult>> change,
        CancellationToken token, string? inactiveMessage = null)
    {
        var result = await hub.WriteAsync(partnerId, User.UserId(), change, token, inactiveMessage);
        if (result.Outcome == RoomOutcome.Forbidden && result.Message == HubService.PublishGateMessage)
            return Problem(statusCode: 400, detail: result.Message, extensions: new Dictionary<string, object?>
            {
                ["subscriptionUrl"] = HubService.SubscriptionUrl(partnerId)
            });
        return Answer(result);
    }

    private IActionResult Answer(RoomResult result) => result.Outcome switch
    {
        RoomOutcome.Ok => NoContent(),
        RoomOutcome.NotFound => NotFound(),
        RoomOutcome.Conflict => Problem(statusCode: 409, detail: result.Message),
        RoomOutcome.Forbidden => Problem(statusCode: 403, detail: result.Message),
        _ => Problem(statusCode: 400, detail: result.Message)
    };

    private static Task<RoomResult> Set(Action change)
    {
        change();
        return Task.FromResult(RoomResult.Ok);
    }

}