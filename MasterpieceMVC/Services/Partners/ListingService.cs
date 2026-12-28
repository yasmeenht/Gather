using System.Globalization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using MasterpieceMVC.Services.Tours;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Partners;

public sealed class ListingService(GatherDbContext db)
{
    private const string RemovedReason = "Removed by the partner.";
    private const string OwnerHiddenReason = "Hidden by the owner";
    /// <summary>Everything the owner listed, with hidden items but without removed ones.</summary>
    internal async Task<WorkspaceListings> ReadAsync(Partner partner, CancellationToken token)
    {
        var owned = db.Listings.AsNoTracking().Where(row => row.PartnerId == partner.Id &&
            (row.HiddenReason == null || row.HiddenReason != RemovedReason));

        var today = PartnerVisibility.AmmanToday();
        var activities = await owned.Where(row => row.Activity != null).OrderBy(row => row.Id)
            .Select(row => new WorkspaceActivity(row.Id, row.Activity!.Name, row.Activity.Category, row.Activity.Description,
                row.Activity.Price, row.Activity.DurationMinutes, row.Activity.MinGroup, row.Activity.MaxGroup, row.Activity.MinAge,
                row.Activity.VisitMode, row.Activity.PhotoUrl, row.Activity.Status,
                row.ListingTags.Where(tag => tag.Tag.Kind == "detail").OrderBy(tag => tag.Tag.Name).Select(tag => tag.Tag.Name).ToList(),
                new Moderation(row.Moderation, row.HiddenReason, row.ReviewRequestedAt != null),
                row.ListingTags.Where(tag => tag.Tag.Kind != "detail").OrderBy(tag => tag.Tag.Id).Select(tag => tag.Tag.Name).ToList())).ToListAsync(token);
        var sessions = await db.ActivitySessions.Where(row => owned.Any(listing => listing.Id == row.ActivityId))
            .OrderBy(row => row.SessionDate).ThenBy(row => row.StartTime).ThenBy(row => row.Id)
            .Select(row => new WorkspaceSession(row.Id, row.ActivityId, row.SessionDate, row.StartTime, row.Capacity,
                row.SeatsBooked, row.Status)).ToListAsync(token);
        var offers = await owned.Where(row => row.GroupOffer != null).OrderByDescending(row => row.Id)
            .Select(row => new WorkspaceOffer(row.Id, row.GroupOffer!.Title, row.GroupOffer.Description ?? "", row.GroupOffer.PercentOff,
                row.GroupOffer.MenuItemId, row.GroupOffer.StartsOn, row.GroupOffer.EndsOn, row.GroupOffer.EndedAt != null,
                new Moderation(row.Moderation, row.HiddenReason, row.ReviewRequestedAt != null),
                row.GroupOffer.MinGroup, row.GroupOffer.Days, row.GroupOffer.FromTime, row.GroupOffer.ToTime, row.GroupOffer.TermsChecked)).ToListAsync(token);
        var places = await owned.Where(row => row.GuidePlace != null).OrderBy(row => row.Id)
            .Select(row => new WorkspaceGuidePlace(row.Id, row.GuidePlace!.PlaceId, row.GuidePlace.Place.Name, row.GuidePlace.Rate,
                row.GuidePlace.RateUnit, row.GuidePlace.DurationHours, row.GuidePlace.Notes ?? "", row.GuidePlace.OfferText ?? "",
                new Moderation(row.Moderation, row.HiddenReason, row.ReviewRequestedAt != null))).ToListAsync(token);
        var service = await owned.Where(row => row.PartnerService != null)
            .Select(row => new WorkspaceService(row.PartnerService!.Scope, row.PartnerService.Pricing ?? "", row.PartnerService.Availability))
            .SingleOrDefaultAsync(token);
        var tourRows = partner.PartnerType != "guide" ? [] : await owned.Where(row => row.Tour != null).Select(row => new
        {
            row.Id, row.Tour!.Status, State = new Moderation(row.Moderation, row.HiddenReason, row.ReviewRequestedAt != null),
            Next = row.Tour.Departures.Where(date => date.Status == "open" && date.StartsOn >= today).Min(date => (DateOnly?)date.StartsOn)
        }).ToDictionaryAsync(row => row.Id, token);
        var tours = tourRows.Count == 0 ? [] : await TourFacts.LoadAsync(db.TourPackages.Where(row => owned.Any(listing => listing.Id == row.ListingId)), token);

        return new(partner.PartnerType == "restaurant" ? await ReadMenuAsync(partner.Id, token) : WorkspaceMenu.Empty,
            activities, sessions, offers, places, service ?? WorkspaceService.Empty, await owned.CountAsync(token))
        {
            Tours = [.. tours.Select(tour => new WorkspaceTour(tour, tourRows[tour.Id].Status, tourRows[tour.Id].State, tourRows[tour.Id].Next))]
        };
    }

    public async Task<RoomResult> ActivityAsync(Partner partner, int? id, HubActivityInput input, CancellationToken token)
    {
        if (partner.PartnerType != "activity") return RoomResult.NotFound;
        if (input.MinGroup > input.MaxGroup || input.Mode is not ("walk_in" or "ask_first" or "scheduled"))
            return RoomResult.Invalid("Choose valid group sizes and a visit mode.");

        var listing = id.HasValue ? await ForPartner(partner).Include(row => row.Activity).Include(row => row.ListingTags).ThenInclude(row => row.Tag)
            .SingleOrDefaultAsync(row => row.Id == id && row.Kind == "activity", token)
            : new Listing { PartnerId = partner.Id, Kind = "activity", Activity = new Activity() };
        if (listing?.Activity is not { } activity) return RoomResult.NotFound;
        var imported = listing.ListingTags.Where(link => link.Tag.Kind != "detail")
            .Select(link => link.Tag.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var tags = await ResolveTagsAsync("detail", (input.Tags ?? []).Where(name => !imported.Contains(name)).ToArray(), token);
        if (tags is null) return RoomResult.Invalid("Enter tags of 1–60 characters.");

        // The words groups wish for come only from Gather's own list.
        var names = (input.Traits ?? []).Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var words = WishCatalogue.All("activity").Where(word => names.Contains(word.Name, StringComparer.OrdinalIgnoreCase)).ToList();
        if (words.Count != names.Length) return RoomResult.Invalid("Choose from the list.");
        if (words.Count(word => word.Kind == "intensity") > 1) return RoomResult.Invalid("Choose one level of effort.");
        var wordIds = (await WishService.TagIdsAsync(db, words, token)).Values.ToHashSet();

        activity.Name = input.Name.Trim();
        activity.Category = input.Category.Trim();
        activity.Description = input.Description.Trim();
        activity.Price = input.Price;
        activity.DurationMinutes = input.Duration;
        activity.MinGroup = input.MinGroup;
        activity.MaxGroup = input.MaxGroup;
        activity.MinAge = input.MinAge ?? 0;
        activity.VisitMode = input.Mode;
        var existing = listing.ListingTags.ToArray();
        var retained = tags.Where(tag => tag.Id != 0).Select(tag => tag.Id).ToHashSet();
        // The dialog owns the tags it shows: the details and the words of the list. Any other kind stays.
        db.ListingTags.RemoveRange(existing.Where(tag => tag.Tag.Kind == "detail" ? !retained.Contains(tag.TagId)
            : WishCatalogue.ActivityKinds.Contains(tag.Tag.Kind) && !wordIds.Contains(tag.TagId)));
        foreach (var tagId in wordIds.Where(tagId => existing.All(link => link.TagId != tagId)))
            listing.ListingTags.Add(new ListingTag { TagId = tagId });
        foreach (var tag in tags.Where(tag => tag.Id == 0 || existing.All(link => link.TagId != tag.Id)))
            listing.ListingTags.Add(new ListingTag { Tag = tag });
        if (!id.HasValue) db.Listings.Add(listing);
        return RoomResult.Ok;
    }

    public async Task<RoomResult> ActivityStatusAsync(Partner partner, int id, bool paused, CancellationToken token)
    {
        if (partner.PartnerType != "activity") return RoomResult.NotFound;
        var activity = await db.Activities.SingleOrDefaultAsync(row => row.ListingId == id && row.Listing.PartnerId == partner.Id &&
            (row.Listing.HiddenReason == null || row.Listing.HiddenReason != RemovedReason), token);
        if (activity is null) return RoomResult.NotFound;
        activity.Status = paused ? "paused" : "active";
        return RoomResult.Ok;
    }

    public async Task<RoomResult> OfferAsync(Partner partner, int? id, HubOfferInput input, CancellationToken token)
    {
        if (partner.PartnerType != "restaurant") return RoomResult.NotFound;
        if (input.Start == default || input.End < input.Start) return RoomResult.Invalid("Enter a valid offer period.");
        if (Weekdays.Pack(input.Days) is not { } days) return RoomResult.Invalid("Choose at least one day.");
        if (input.From.HasValue != input.To.HasValue || input.From.HasValue && input.From == input.To)
            return RoomResult.Invalid("Enter both hours, or leave both empty for the whole day.");
        if (input.MinGroup > partner.MaxGroup) return RoomResult.Invalid($"Your largest group is {partner.MaxGroup}, so nobody could get this offer.");
        if (input.MenuItemId is { } dish && !await db.MenuItems.AnyAsync(row => row.ListingId == dish && row.PartnerId == partner.Id, token))
            return RoomResult.NotFound;

        var item = id.HasValue ? await ForPartner(partner).Include(row => row.GroupOffer)
            .SingleOrDefaultAsync(row => row.Id == id && row.Kind == "offer", token)
            : new Listing { PartnerId = partner.Id, Kind = "offer", GroupOffer = new GroupOffer { PartnerId = partner.Id } };
        if (item?.GroupOffer is not { } offer) return RoomResult.NotFound;
        offer.Title = input.Title.Trim();
        offer.Description = HubService.Clean(input.Description);
        offer.PercentOff = input.Percent;
        offer.MenuItemId = input.MenuItemId;
        (offer.MinGroup, offer.Days, offer.FromTime, offer.ToTime) = (input.MinGroup, days, input.From, input.To);
        offer.TermsChecked = true;
        if (offer.StartsOn != input.Start || offer.EndsOn != input.End) offer.EndedAt = null;
        offer.StartsOn = input.Start;
        offer.EndsOn = input.End;
        if (!id.HasValue) db.Listings.Add(item);
        return RoomResult.Ok;
    }

    /// <summary>A sold out dish stays on the menu but no longer counts in the price Gather compares.</summary>
    public async Task<RoomResult> SoldOutAsync(Partner partner, int id, bool soldOut, CancellationToken token)
    {
        if (partner.PartnerType != "restaurant" || await db.MenuItems.SingleOrDefaultAsync(row => row.ListingId == id && row.PartnerId == partner.Id &&
                (row.Listing.HiddenReason == null || row.Listing.HiddenReason != RemovedReason), token) is not { } dish) return RoomResult.NotFound;
        dish.IsSoldOut = soldOut;
        return RoomResult.Ok;
    }

    public async Task<RoomResult> OfferActionAsync(Partner partner, int id, bool copy, CancellationToken token)
    {
        if (partner.PartnerType != "restaurant") return RoomResult.NotFound;
        var offer = await db.GroupOffers.SingleOrDefaultAsync(row => row.ListingId == id && row.PartnerId == partner.Id &&
            (row.Listing.HiddenReason == null || row.Listing.HiddenReason != RemovedReason), token);
        if (offer is null) return RoomResult.NotFound;
        if (!copy) offer.EndedAt ??= DateTime.UtcNow;
        else
        {
            var today = PartnerVisibility.AmmanToday();
            db.Listings.Add(new Listing { PartnerId = partner.Id, Kind = "offer", GroupOffer = new GroupOffer
            {
                PartnerId = partner.Id, Title = offer.Title[..Math.Min(113, offer.Title.Length)] + " (copy)",
                Description = offer.Description, MenuItemId = offer.MenuItemId, PercentOff = offer.PercentOff,
                MinGroup = offer.MinGroup, Days = offer.Days, FromTime = offer.FromTime, ToTime = offer.ToTime, TermsChecked = offer.TermsChecked,
                // A copy keeps the period. When that is over, it starts today and lasts as long as before.
                StartsOn = offer.EndsOn < today ? today : offer.StartsOn,
                EndsOn = offer.EndsOn < today ? today.AddDays(offer.EndsOn.DayNumber - offer.StartsOn.DayNumber) : offer.EndsOn
            } });
        }
        return RoomResult.Ok;
    }

    public async Task<RoomResult> GuideServiceAsync(Partner partner, HubGuideServiceInput input, CancellationToken token)
    {
        if (partner.PartnerType != "guide") return RoomResult.NotFound;
        var service = await db.PartnerServices.SingleOrDefaultAsync(row => row.PartnerId == partner.Id, token);
        if (service is null)
        {
            service = new PartnerService { PartnerId = partner.Id, Listing = new Listing { PartnerId = partner.Id, Kind = "service" } };
            db.PartnerServices.Add(service);
        }
        service.Scope = input.Scope?.Trim() ?? "";
        if (service.Availability == "") service.Availability = "On request";
        return RoomResult.Ok;
    }

    public async Task<RoomResult> RemoveAsync(Partner partner, int id, string kind, CancellationToken token)
    {
        var listing = await ForPartner(partner).Include(row => row.Activity).Include(row => row.GroupOffer).Include(row => row.GuidePlace).Include(row => row.Tour)
            .SingleOrDefaultAsync(row => row.Id == id && row.Kind == kind, token);
        if (listing is null) return RoomResult.NotFound;

        var retain = await db.Reports.AnyAsync(row => row.ListingId == id, token) || await db.Promotions.AnyAsync(row => row.ListingId == id, token);
        if (listing.Activity is { } activity)
        {
            var sessions = db.ActivitySessions.Where(row => row.ActivityId == id);
            if (await sessions.AnyAsync(row => row.Status == "open" && row.SeatsBooked > 0 && row.SessionDate >= PartnerVisibility.AmmanToday(), token))
                return RoomResult.Conflict("People booked upcoming sessions of this activity. Cancel those sessions first, so they are told.");
            retain |= await sessions.AnyAsync(row => row.SeatsBooked > 0 || row.SessionBookings.Any() ||
                row.PartnerRequests.Any() || row.Recommendations.Any(), token);
            if (!retain) db.Activities.Remove(activity);
        }
        if (listing.Tour is { } tour)
        {
            if (await db.PartnerRequests.AnyAsync(row => row.TourId == id && RequestStatus.Live.Contains(row.Status) && row.RequestedDate >= PartnerVisibility.AmmanToday(), token) ||
                await db.TourDepartures.AnyAsync(row => row.TourId == id && row.Status == "open" && row.StartsOn >= PartnerVisibility.AmmanToday(), token))
                return RoomResult.Conflict("Groups asked for this tour, or it still has dates in your calendar. Finish those first, or pause the tour.");
            retain |= await db.PartnerRequests.AnyAsync(row => row.TourId == id, token) || await db.Recommendations.AnyAsync(row => row.TourId == id, token) ||
                await db.TourDepartures.AnyAsync(row => row.TourId == id, token);
            if (!retain) db.TourPackages.Remove(tour);
        }
        if (listing.GuidePlace is { } place)
        {
            retain |= await db.PartnerRequests.AnyAsync(row => row.GuidePlaceId == id, token);
            if (!retain) db.GuidePlaces.Remove(place);
        }
        if (!retain && listing.GroupOffer is { } offer) db.GroupOffers.Remove(offer);
        if (retain)
        {
            listing.Moderation = "hidden";
            // Keep a moderator's reason intact. The owner cannot clear admin moderation.
            listing.HiddenReason ??= RemovedReason;
        }
        else db.Listings.Remove(listing);
        return RoomResult.Ok;
    }

    public async Task<RoomResult> RequestReviewAsync(Partner partner, int id, CancellationToken token)
    {
        var listing = await ForPartner(partner).SingleOrDefaultAsync(row => row.Id == id, token);
        if (listing is null) return RoomResult.NotFound;
        if (listing.Moderation != "hidden") return RoomResult.Conflict("This listing is not hidden.");
        listing.ReviewRequestedAt ??= DateTime.UtcNow;
        return RoomResult.Ok;
    }

    private async Task<WorkspaceMenu> ReadMenuAsync(int partnerId, CancellationToken token)
    {
        var categories = await db.MenuCategories.Where(row => row.PartnerId == partnerId)
            .OrderBy(row => row.SortOrder).ThenBy(row => row.Name).ThenBy(row => row.Id)
            .Select(row => new WorkspaceMenuCategory(row.Id, row.Name)).ToListAsync(token);
        var items = await db.MenuItems.Where(row => row.PartnerId == partnerId)
            .OrderBy(row => row.Category.SortOrder).ThenBy(row => row.Category.Name).ThenBy(row => row.Name).ThenBy(row => row.ListingId)
            .Select(row => new WorkspaceMenuItem(row.ListingId, row.CategoryId, row.Name, row.Description, row.Price, row.PhotoUrl,
                row.IsPopular, row.IsSoldOut, row.Listing.ListingTags.OrderBy(link => link.Tag.Name).Select(link => link.Tag.Name).ToList(),
                // A dish the owner hid can be shown again; one that Gather hid cannot.
                row.Listing.Moderation == "hidden" && row.Listing.ModeratedBy == null && row.Listing.HiddenReason == OwnerHiddenReason,
                new Moderation(row.Listing.Moderation, row.Listing.HiddenReason, row.Listing.ReviewRequestedAt != null))).ToListAsync(token);
        return new(categories, items);
    }

    public async Task<RoomResult> CreateMenuItemAsync(int partnerId, int userId, MenuItemInput input, CancellationToken token, string? uploadedUrl = null)
    {
        if (!await Mine(partnerId, userId).AnyAsync(row => row.Status == "active", token)) return RoomResult.NotFound;
        var item = new MenuItem { PartnerId = partnerId };
        var result = await ApplyMenuInputAsync(item, input, token, uploadedUrl);
        if (result.Outcome == RoomOutcome.Ok)
            db.Listings.Add(new Listing { PartnerId = partnerId, Kind = "menu_item", MenuItem = item });
        // HubService saves the listing and detail together in the workspace transaction.
        return result;
    }

    public async Task<RoomResult> UpdateMenuItemAsync(int partnerId, int userId, int itemId, MenuItemInput input, CancellationToken token, string? uploadedUrl = null)
    {
        var owned = Mine(partnerId, userId).Where(row => row.Status == "active");
        var item = await db.MenuItems.SingleOrDefaultAsync(row => row.ListingId == itemId &&
            row.PartnerId == partnerId && owned.Any(partner => partner.Id == row.PartnerId), token);
        return item is null ? RoomResult.NotFound : await ApplyMenuInputAsync(item, input, token, uploadedUrl);
    }

    private async Task<RoomResult> ApplyMenuInputAsync(MenuItem item, MenuItemInput input, CancellationToken token, string? uploadedUrl = null)
    {
        if (!await db.MenuCategories.AnyAsync(row => row.Id == input.CategoryId && row.PartnerId == item.PartnerId, token))
            return RoomResult.Invalid("Choose one of your menu sections.");
        // Only a server-generated upload can introduce a new local hub URL.
        var photoUrl = uploadedUrl ?? HubService.Clean(input.PhotoUrl);
        if (photoUrl is not null && photoUrl != item.PhotoUrl && uploadedUrl == null &&
            !photoUrl.StartsWith("/assets/", StringComparison.Ordinal) &&
            !(Uri.TryCreate(photoUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0))
            return RoomResult.Invalid("Choose an uploaded photo or enter a valid HTTPS photo URL.");

        item.CategoryId = input.CategoryId;
        item.Name = input.Name.Trim();
        item.Description = HubService.Clean(input.Description);
        item.Price = input.Price;
        item.PhotoUrl = photoUrl;
        item.IsPopular = input.IsPopular;
        item.IsSoldOut = input.IsSoldOut;
        return RoomResult.Ok;
    }

    public async Task<RoomResult> SetMenuItemHiddenAsync(int partnerId, int userId, int itemId, bool hidden, CancellationToken token)
    {
        var owned = Mine(partnerId, userId).Where(row => row.Status == "active");
        var query = db.Listings.Where(row => row.Id == itemId && row.PartnerId == partnerId &&
            row.Kind == "menu_item" && row.MenuItem != null && owned.Any(partner => partner.Id == row.PartnerId));
        var state = await query.Select(row => new { row.Moderation, row.HiddenReason, row.ModeratedBy }).SingleOrDefaultAsync(token);
        if (state is null) return RoomResult.NotFound;
        if (hidden && state.Moderation == "hidden" || !hidden && state.Moderation == "visible") return RoomResult.Ok;
        if (!hidden && (state.ModeratedBy is not null || state.HiddenReason != OwnerHiddenReason))
            return RoomResult.Forbidden("Gather hid this item. Ask for another look instead.");

        // Recheck moderation in the update to avoid overwriting a simultaneous admin decision.
        var changed = hidden
            ? await query.Where(row => row.Moderation == "visible")
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.Moderation, "hidden")
                    .SetProperty(row => row.HiddenReason, OwnerHiddenReason)
                    .SetProperty(row => row.ModeratedBy, (int?)null)
                    .SetProperty(row => row.ReviewRequestedAt, (DateTime?)null), token)
            : await query.Where(row => row.Moderation == "hidden" && row.ModeratedBy == null && row.HiddenReason == OwnerHiddenReason)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.Moderation, "visible")
                    .SetProperty(row => row.HiddenReason, (string?)null), token);
        return changed == 1 ? RoomResult.Ok : RoomResult.Conflict("Someone changed this menu item. Refresh and try again.");
    }

    public async Task<RoomResult> SaveMenuCategoryAsync(int partnerId, int userId, int? id, MenuCategoryInput input, CancellationToken token)
    {
        if (!await Mine(partnerId, userId).AnyAsync(row => row.Status == "active", token)) return RoomResult.NotFound;
        var categories = db.MenuCategories.Where(row => row.PartnerId == partnerId);
        var category = id.HasValue ? await categories.SingleOrDefaultAsync(row => row.Id == id, token) : new MenuCategory { PartnerId = partnerId };
        if (category is null) return RoomResult.NotFound;
        var name = input.Name.Trim();
        if (await categories.AnyAsync(row => row.Id != id && row.Name == name, token))
            return RoomResult.Conflict("That category already exists.");
        category.Name = name;
        if (!id.HasValue)
        {
            var last = await categories.MaxAsync(row => (short?)row.SortOrder, token) ?? -1;
            category.SortOrder = (short)Math.Min(last + 1, short.MaxValue);
            db.MenuCategories.Add(category);
        }
        return RoomResult.Ok;
    }

    public async Task<RoomResult> DeleteMenuCategoryAsync(int partnerId, int userId, int id, CancellationToken token)
    {
        var owned = Mine(partnerId, userId).Where(row => row.Status == "active");
        var category = await db.MenuCategories.SingleOrDefaultAsync(row => row.Id == id &&
            owned.Any(partner => partner.Id == row.PartnerId), token);
        if (category is null) return RoomResult.NotFound;
        if (await db.MenuItems.AnyAsync(row => row.PartnerId == partnerId && row.CategoryId == id, token))
            return RoomResult.Conflict("Move the dishes out of this category first.");
        db.MenuCategories.Remove(category);
        return RoomResult.Ok;
    }

    private IQueryable<Partner> Mine(int partnerId, int userId) =>
        db.Partners.Where(row => row.Id == partnerId && row.OwnerId == userId && row.PartnerType == "restaurant");

    internal async Task<IReadOnlyList<Tag>?> ResolveTagsAsync(string kind, string[] names, CancellationToken token)
    {
        var clean = names.Select(HubService.Clean).Where(name => name is not null).Select(name => name!)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (clean.Length > 30 || clean.Any(name => name.Length > 60)) return null;
        // Use SQL's uniqueness semantics when resolving vocabulary names across owners.
        var matched = await db.Tags.Where(row => row.Kind == kind && clean.Contains(row.Name)).ToListAsync(token);
        foreach (var name in clean.Where(name => matched.All(tag => !string.Equals(tag.Name, name, StringComparison.OrdinalIgnoreCase))))
        {
            var tag = new Tag { Kind = kind, Name = name };
            db.Tags.Add(tag);
            matched.Add(tag);
        }
        return matched;
    }

    private IQueryable<Listing> ForPartner(Partner partner) => Current(db, partner);

    /// <summary>The partner's listings without the removed ones.</summary>
    internal static IQueryable<Listing> Current(GatherDbContext db, Partner partner) => db.Listings.Where(row => row.PartnerId == partner.Id &&
        (row.HiddenReason == null || row.HiddenReason != RemovedReason));
}
