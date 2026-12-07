using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers.Api;

[Authorize]
[ApiController]
[Route("api/hub/{partnerId:int}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class HubApiController(HubService hub, ListingService listings) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Workspace(int partnerId, CancellationToken token)
    {
        var partner = await hub.FindOwnedAsync(partnerId, User.UserId(), token);
        return partner is null || partner.PartnerType == "events" ? NotFound() : Ok(await hub.WorkspaceAsync(partner, token));
    }

    [HttpGet("menu")]
    public async Task<IActionResult> Menu(int partnerId, CancellationToken token)
    {
        var partner = await hub.FindOwnedAsync(partnerId, User.UserId(), token);
        if (partner?.PartnerType != "restaurant") return NotFound();
        try { return Ok(await listings.ListMenuAsync(partner.Id, token)); }
        catch (NotImplementedException) { return MenuNotImplemented(); }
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
        Write(partnerId, partner => hub.PublishAsync(partner, true, token), token);

    [HttpPost("unpublish")]
    public Task<IActionResult> Unpublish(int partnerId, CancellationToken token) =>
        Write(partnerId, partner => hub.PublishAsync(partner, false, token), token);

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
    public Task<IActionResult> AddMenuItem(int partnerId, MenuItemInput input, CancellationToken token) =>
        Write(partnerId, partner => MenuChange(partner, () => listings.CreateMenuItemAsync(partner.Id, input, token)), token);

    [HttpPost("menu/items/{id:int}/edit")]
    public Task<IActionResult> EditMenuItem(int partnerId, int id, MenuItemInput input, CancellationToken token) =>
        Write(partnerId, partner => MenuChange(partner, () => listings.UpdateMenuItemAsync(partner.Id, id, input, token)), token);

    [HttpPost("menu/items/{id:int}/hide")]
    public Task<IActionResult> HideMenuItem(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, partner => MenuChange(partner, () => listings.SetMenuItemHiddenAsync(partner.Id, id, true, token)), token);

    [HttpPost("menu/categories/add")]
    public Task<IActionResult> AddMenuCategory(int partnerId, MenuCategoryInput input, CancellationToken token) =>
        Write(partnerId, partner => MenuChange(partner, MenuCategoryExercise), token);

    [HttpPost("menu/categories/{id:int}/rename")]
    public Task<IActionResult> RenameMenuCategory(int partnerId, int id, MenuCategoryInput input, CancellationToken token) =>
        Write(partnerId, partner => MenuChange(partner, MenuCategoryExercise), token);

    [HttpPost("menu/categories/{id:int}/delete")]
    public Task<IActionResult> DeleteMenuCategory(int partnerId, int id, CancellationToken token) =>
        Write(partnerId, partner => MenuChange(partner, MenuCategoryExercise), token);

    private async Task<IActionResult> Write(int partnerId, Func<Partner, Task<RoomResult>> change, CancellationToken token)
    {
        try
        {
            var result = await hub.WriteAsync(partnerId, User.UserId(), change, token);
            return result.Outcome switch
            {
                RoomOutcome.Ok => NoContent(),
                RoomOutcome.NotFound => NotFound(),
                RoomOutcome.Conflict => Problem(statusCode: 409, detail: result.Message),
                RoomOutcome.Forbidden => Problem(statusCode: 403, detail: result.Message),
                _ => Problem(statusCode: 400, detail: result.Message)
            };
        }
        catch (NotImplementedException)
        {
            return MenuNotImplemented();
        }
    }

    private static Task<RoomResult> Set(Action change)
    {
        change();
        return Task.FromResult(RoomResult.Ok);
    }

    private static Task<RoomResult> MenuChange(Partner partner, Func<Task<RoomResult>> change) =>
        partner.PartnerType == "restaurant" ? change() : Task.FromResult(RoomResult.NotFound);

    private static Task<RoomResult> MenuCategoryExercise() => throw new NotImplementedException();

    private ObjectResult MenuNotImplemented() => Problem(statusCode: 501, detail: "Menu editing is reserved for Exercise 11.");
}