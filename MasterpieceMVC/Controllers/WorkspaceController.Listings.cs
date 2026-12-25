using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>What the partner offers: menu, offers, activities with their sessions, and the places of a guide.</summary>
public partial class WorkspaceController
{
    /// <summary>Asks Gather to look again at something it hid.</summary>
    [HttpPost]
    public Task<IActionResult> RequestReview(int id, CancellationToken token) =>
        SaveAsync(partner => listings.RequestReviewAsync(partner, id, token), "Review requested.", token);

    // ---------- menu ----------

    [HttpGet]
    public Task<IActionResult> Menu(int? categoryId, CancellationToken token) =>
        ShowAsync(nameof(Menu), token, model => model.CategoryId = categoryId);

    [HttpGet]
    public Task<IActionResult> Category(int? id, CancellationToken token) =>
        DialogAsync("_Category", model => id is null ? new WorkspaceMenuCategory(0, "")
            : model.Listings.Menu.Categories.FirstOrDefault(row => row.Id == id), token);

    [HttpPost]
    public Task<IActionResult> Category(int? id, MenuCategoryInput input, CancellationToken token) =>
        SaveAsync(partner => listings.SaveMenuCategoryAsync(partner.Id, User.UserId(), id, input, token),
            id is null ? "Menu category added." : "Category renamed.", token);

    [HttpPost]
    public Task<IActionResult> DeleteCategory(int id, CancellationToken token) =>
        SaveAsync(partner => listings.DeleteMenuCategoryAsync(partner.Id, User.UserId(), id, token), "Category deleted.", token);

    /// <summary>The dish form. Without a category there is nothing to choose, so the category form comes first.</summary>
    [HttpGet]
    public async Task<IActionResult> MenuItem(int? id, CancellationToken token)
    {
        if (await ModelAsync(token) is not { } model) return NotFound();
        var menu = model.Listings.Menu;
        if (menu.Categories.Count == 0) return PartialView("_Category", new WorkspaceMenuCategory(0, ""));
        var item = menu.Items.FirstOrDefault(row => row.Id == id);
        return id.HasValue && item is null ? NotFound() : PartialView("_MenuItem", new MenuItemDialog(item, menu.Categories));
    }

    [HttpPost, RequestSizeLimit(PhotoRequestLimit)]
    public Task<IActionResult> MenuItem(int? id, MenuItemInput input, IFormFile? photo, CancellationToken token) =>
        SaveAsync(async partner =>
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
                ? await listings.UpdateMenuItemAsync(partner.Id, User.UserId(), itemId, input, token, uploadedUrl)
                : await listings.CreateMenuItemAsync(partner.Id, User.UserId(), input, token, uploadedUrl);
        }, id is null ? "Menu item added." : "Menu item updated.", token);

    [HttpPost]
    public Task<IActionResult> HideMenuItem(int id, CancellationToken token) =>
        SaveAsync(partner => listings.SetMenuItemHiddenAsync(partner.Id, User.UserId(), id, true, token), "Dish hidden.", token);

    [HttpPost]
    public Task<IActionResult> ShowMenuItem(int id, CancellationToken token) =>
        SaveAsync(partner => listings.SetMenuItemHiddenAsync(partner.Id, User.UserId(), id, false, token), "Dish shown.", token);

    [HttpPost]
    public Task<IActionResult> SoldOut(int id, bool on, CancellationToken token) =>
        SaveAsync(partner => listings.SoldOutAsync(partner, id, on, token), on ? "Marked as sold out." : "Back on the menu.", token);

    // ---------- offers ----------

    [HttpGet]
    public Task<IActionResult> Offers(string? show, CancellationToken token) =>
        ShowAsync(nameof(Offers), token, model => model.Show = show is "active" or "scheduled" or "expired" ? show : "all");

    [HttpGet]
    public Task<IActionResult> Offer(int? id, CancellationToken token) => DialogAsync("_Offer", model =>
        model.Listings.Offers.FirstOrDefault(row => row.Id == id) is var offer && id.HasValue && offer is null ? null
            : new OfferDialog(offer, model.Listings.Menu.Items, model.Today), token);

    [HttpPost]
    public Task<IActionResult> Offer(int? id, HubOfferInput input, CancellationToken token)
    {
        if (ModelState.ErrorCount > 0 && ModelState[nameof(input.Percent)]?.Errors.Count > 0)
            return Task.FromResult(Refuse("Enter a percentage from 1 to 100."));
        if (input.End < input.Start) return Task.FromResult(Refuse("The end date must be after the start date."));
        return SaveAsync(partner => listings.OfferAsync(partner, id, input, token), id is null ? "Offer created." : "Offer updated.", token);
    }

    [HttpPost]
    public Task<IActionResult> EndOffer(int id, CancellationToken token) =>
        SaveAsync(partner => listings.OfferActionAsync(partner, id, false, token), "Offer ended.", token);

    [HttpPost]
    public Task<IActionResult> CopyOffer(int id, CancellationToken token) =>
        SaveAsync(partner => listings.OfferActionAsync(partner, id, true, token), "Offer duplicated.", token);

    [HttpPost]
    public Task<IActionResult> DeleteOffer(int id, CancellationToken token) =>
        SaveAsync(partner => listings.RemoveAsync(partner, id, "offer", token), "Offer removed.", token);

    // ---------- activities ----------

    [HttpGet]
    public Task<IActionResult> Activities(CancellationToken token) => ShowAsync(nameof(Activities), token);

    [HttpGet]
    public Task<IActionResult> Activity(int? id, CancellationToken token) => DialogAsync("_Activity", model =>
        model.Listings.Activities.FirstOrDefault(row => row.Id == id) is var activity && id.HasValue && activity is null ? null
            : new ActivityDialog(activity, model.Partner), token);

    [HttpPost]
    public Task<IActionResult> Activity(int? id, HubActivityInput input, string? details, CancellationToken token)
    {
        if (ModelState.IsValid && input.MaxGroup < input.MinGroup)
            return Task.FromResult(Refuse("Use whole group sizes, with maximum at least minimum."));
        return SaveAsync(partner => listings.ActivityAsync(partner, id, input with { Tags = CommaList(details) }, token), null, token);
    }

    [HttpPost]
    public Task<IActionResult> PauseActivity(int id, bool paused, CancellationToken token) =>
        SaveAsync(partner => listings.ActivityStatusAsync(partner, id, paused, token), null, token);

    [HttpPost]
    public Task<IActionResult> DeleteActivity(int id, CancellationToken token) =>
        SaveAsync(partner => listings.RemoveAsync(partner, id, "activity", token), "Activity removed.", token);

    // ---------- sessions ----------

    [HttpGet]
    public Task<IActionResult> Sessions(string? show, int? activityId, CancellationToken token) => ShowAsync(nameof(Sessions), token, model =>
    {
        model.Show = show is "past" or "cancelled" or "all" ? show : "upcoming";
        model.ActivityId = activityId;
    });

    [HttpGet]
    public Task<IActionResult> Session(int? id, int? activityId, CancellationToken token) => DialogAsync("_Session", model =>
        model.Listings.Sessions.FirstOrDefault(row => row.Id == id) is var session && id.HasValue && session is null ? null
            : new SessionDialog(session, model.Listings.Activities, activityId, model.Today.AddDays(1)), token);

    [HttpPost]
    public Task<IActionResult> Session(int? id, HubSessionInput input, short? booked, CancellationToken token) =>
        SaveAsync(async partner =>
        {
            if (id.HasValue && await sessions.BookedSeatsAsync(partner, id.Value, token) is { } seats && booked != seats)
                return RoomResult.Conflict("Someone booked while this was open. Look again and save once more.");
            return await sessions.SaveAsync(partner, id, input with { Repeat = Math.Clamp(input.Repeat, 1, 8) }, token);
        }, id is null ? "Session added." : "Session updated.", token);

    [HttpGet]
    public async Task<IActionResult> CancelSession(int id, CancellationToken token) =>
        await hub.MineAsync(User.UserId(), token) is { } partner && await sessions.CancelDialogAsync(partner, id, token) is { } dialog
            ? PartialView("_CancelSession", dialog) : NotFound();

    [HttpPost]
    public Task<IActionResult> CancelSession(int id, string? reason, int? replacementId, CancellationToken token) =>
        SaveAsync(partner => sessions.CancelAsync(partner, id, reason, replacementId, token), "Session cancelled.", token);

    [HttpPost]
    public Task<IActionResult> ReopenSession(int id, CancellationToken token) =>
        SaveAsync(partner => sessions.ReopenAsync(partner, id, token), "Session reopened.", token);

    [HttpPost]
    public Task<IActionResult> DeleteSession(int id, CancellationToken token) =>
        SaveAsync(partner => sessions.DeleteAsync(partner, id, token), "Session deleted.", token);

    [HttpGet]
    public Task<IActionResult> Booking(int id, CancellationToken token) =>
        DialogAsync("_Booking", model => model.Listings.Sessions.FirstOrDefault(row => row.Id == id), token);

    [HttpPost]
    public Task<IActionResult> Booking(int id, HubBookingInput input, CancellationToken token) =>
        SaveAsync(partner => sessions.BookAsync(partner, id, input, token), "Booking recorded.", token);

    /// <summary>Everyone who holds seats on a session.</summary>
    [HttpGet]
    public async Task<IActionResult> SessionBookings(int id, CancellationToken token) =>
        await hub.MineAsync(User.UserId(), token) is { } partner && await sessions.BookingsAsync(partner, id, token) is { } dialog
            ? PartialView("_SessionBookings", dialog) : NotFound();

    [HttpPost]
    public Task<IActionResult> ChangeBooking(int id, HubBookingInput input, CancellationToken token) =>
        SaveAsync(partner => sessions.ChangeBookingAsync(partner, id, input, token), "Booking changed.", token);

    [HttpPost]
    public Task<IActionResult> CancelBooking(int id, CancellationToken token) =>
        SaveAsync(partner => sessions.CancelBookingAsync(partner, id, token), "Booking cancelled.", token);

    [HttpPost]
    public Task<IActionResult> FreeSeats(int id, short seats, CancellationToken token) =>
        SaveAsync(partner => sessions.FreeUnnamedSeatsAsync(partner, id, seats, token), "Seats freed.", token);

    // ---------- the places and the service of a guide ----------

    [HttpGet]
    public Task<IActionResult> Services(CancellationToken token) => ShowAsync(nameof(Services), token);

    [HttpPost]
    public Task<IActionResult> Services(HubGuideServiceInput input, CancellationToken token) =>
        SaveAsync(partner => listings.GuideServiceAsync(partner, input, token), null, token);

    /// <summary>id: a place that is already listed. placeId: a destination the guide wants to add.</summary>
    [HttpGet]
    public Task<IActionResult> GuidePlace(int? id, int? placeId, CancellationToken token) => DialogAsync("_GuidePlace", model =>
        model.Listings.Places.FirstOrDefault(row => row.Id == id) is var place && id.HasValue && place is null ? null
            : new GuidePlaceDialog(place, placeId, model.Listings.Destinations), token);

    [HttpPost]
    public Task<IActionResult> GuidePlace(int? id, HubGuidePlaceInput input, CancellationToken token) =>
        SaveAsync(partner => listings.GuidePlaceAsync(partner, id, input, token), "Place saved to your public guide listing.", token);

    [HttpPost]
    public Task<IActionResult> RemoveGuidePlace(int id, CancellationToken token) =>
        SaveAsync(partner => listings.RemoveAsync(partner, id, "guide_place", token), null, token);
}
