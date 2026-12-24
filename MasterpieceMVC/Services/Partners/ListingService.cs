using System.Globalization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Rooms;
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

        var activities = await owned.Where(row => row.Activity != null).OrderBy(row => row.Id)
            .Select(row => new WorkspaceActivity(row.Id, row.Activity!.Name, row.Activity.Category, row.Activity.Description,
                row.Activity.Price, row.Activity.DurationMinutes, row.Activity.MinGroup, row.Activity.MaxGroup, row.Activity.MinAge,
                row.Activity.VisitMode, row.Activity.PhotoUrl, row.Activity.Status,
                row.ListingTags.OrderBy(tag => tag.Tag.Name).Select(tag => tag.Tag.Name).ToList(),
                new Moderation(row.Moderation, row.HiddenReason, row.ReviewRequestedAt != null))).ToListAsync(token);
        var sessions = await db.ActivitySessions.Where(row => owned.Any(listing => listing.Id == row.ActivityId))
            .OrderBy(row => row.SessionDate).ThenBy(row => row.StartTime).ThenBy(row => row.Id)
            .Select(row => new WorkspaceSession(row.Id, row.ActivityId, row.SessionDate, row.StartTime, row.Capacity,
                row.SeatsBooked, row.Status)).ToListAsync(token);
        var offers = await owned.Where(row => row.GroupOffer != null).OrderByDescending(row => row.Id)
            .Select(row => new WorkspaceOffer(row.Id, row.GroupOffer!.Title, row.GroupOffer.Description ?? "", row.GroupOffer.PercentOff,
                row.GroupOffer.MenuItemId, row.GroupOffer.StartsOn, row.GroupOffer.EndsOn, row.GroupOffer.EndedAt != null,
                new Moderation(row.Moderation, row.HiddenReason, row.ReviewRequestedAt != null))).ToListAsync(token);
        var places = await owned.Where(row => row.GuidePlace != null).OrderBy(row => row.Id)
            .Select(row => new WorkspaceGuidePlace(row.Id, row.GuidePlace!.PlaceId, row.GuidePlace.Place.Name, row.GuidePlace.Rate,
                row.GuidePlace.RateUnit, row.GuidePlace.DurationHours, row.GuidePlace.Notes ?? "", row.GuidePlace.OfferText ?? "",
                new Moderation(row.Moderation, row.HiddenReason, row.ReviewRequestedAt != null))).ToListAsync(token);
        var service = await owned.Where(row => row.PartnerService != null)
            .Select(row => new WorkspaceService(row.PartnerService!.Scope, row.PartnerService.Pricing ?? "", row.PartnerService.Availability))
            .SingleOrDefaultAsync(token);
        var destinations = partner.PartnerType != "guide" ? [] : await db.Places
            .Where(row => row.Kind == "destination" && row.Status == "live").OrderBy(row => row.Name)
            .Select(row => new WorkspaceDestination(row.Id, row.Name)).ToListAsync(token);

        return new(partner.PartnerType == "restaurant" ? await ReadMenuAsync(partner.Id, token) : WorkspaceMenu.Empty,
            activities, sessions, offers, places, service ?? WorkspaceService.Empty, destinations, await owned.CountAsync(token));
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

        activity.Name = input.Name.Trim();
        activity.Category = input.Category.Trim();
        activity.Description = input.Description.Trim();
        activity.Price = input.Price;
        activity.DurationMinutes = input.Duration;
        activity.MinGroup = input.MinGroup;
        activity.MaxGroup = input.MaxGroup;
        activity.MinAge = input.MinAge;
        activity.VisitMode = input.Mode;
        var existing = listing.ListingTags.ToArray();
        var retained = tags.Where(tag => tag.Id != 0).Select(tag => tag.Id).ToHashSet();
        // Preserve imported taxonomy. The modal owns the descriptive tags it displays and submits.
        db.ListingTags.RemoveRange(existing.Where(tag => tag.Tag.Kind == "detail" && !retained.Contains(tag.TagId)));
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

    public async Task<RoomResult> SessionAsync(Partner partner, int? id, HubSessionInput input, CancellationToken token)
    {
        if (partner.PartnerType != "activity") return RoomResult.NotFound;
        if (!await ForPartner(partner).AnyAsync(row => row.Id == input.ActivityId && row.Kind == "activity", token))
            return RoomResult.NotFound;

        if (input.Date < PartnerVisibility.AmmanToday() || input.Date > DateOnly.MaxValue.AddDays(-49))
            return RoomResult.Invalid("Choose a valid session date on or after today.");
        if (id.HasValue)
        {
            var session = await SessionQuery(partner).SingleOrDefaultAsync(row => row.Id == id, token);
            if (session is null) return RoomResult.NotFound;
            if (input.Capacity < session.SeatsBooked) return RoomResult.Invalid("Capacity cannot be less than booked seats.");
            if (session.SeatsBooked > 0 && session.ActivityId != input.ActivityId)
                return RoomResult.Conflict("A session with bookings cannot change activity.");
            session.ActivityId = input.ActivityId;
            session.SessionDate = input.Date;
            session.StartTime = input.Time;
            session.Capacity = input.Capacity;
        }
        else
        {
            for (var week = 0; week < input.Repeat; week++)
                db.ActivitySessions.Add(new ActivitySession
                {
                    ActivityId = input.ActivityId, SessionDate = input.Date.AddDays(week * 7),
                    StartTime = input.Time, Capacity = input.Capacity
                });
        }
        return RoomResult.Ok;
    }

    public Task<short?> BookedSeatsAsync(Partner partner, int sessionId, CancellationToken token) =>
        SessionQuery(partner).Where(row => row.Id == sessionId).Select(row => (short?)row.SeatsBooked).SingleOrDefaultAsync(token);

    public async Task<RoomResult> SessionStatusAsync(Partner partner, int id, string status, CancellationToken token)
    {
        if (partner.PartnerType != "activity") return RoomResult.NotFound;
        var session = await SessionQuery(partner).SingleOrDefaultAsync(row => row.Id == id, token);
        if (session is null) return RoomResult.NotFound;
        if (status == "delete")
        {
            if (session.SeatsBooked != 0 || await db.SessionBookings.AnyAsync(row => row.SessionId == id, token) ||
                await db.PartnerRequests.AnyAsync(row => row.SessionId == id, token) ||
                await db.Recommendations.AnyAsync(row => row.SessionId == id, token))
                session.Status = "cancelled";
            else db.ActivitySessions.Remove(session);
        }
        else
        {
            if (status == "open" && session.SessionDate < PartnerVisibility.AmmanToday())
                return RoomResult.Invalid("A past session cannot be reopened.");
            session.Status = status;
        }
        return RoomResult.Ok;
    }

    public async Task<RoomResult> BookAsync(Partner partner, int id, HubBookingInput input, CancellationToken token)
    {
        if (partner.PartnerType != "activity") return RoomResult.NotFound;
        var session = await SessionQuery(partner).SingleOrDefaultAsync(row => row.Id == id, token);
        if (session is null) return RoomResult.NotFound;
        if (session.Status != "open" || session.SessionDate < PartnerVisibility.AmmanToday() || input.Seats > session.Capacity - session.SeatsBooked)
            return RoomResult.Conflict("This session does not have enough available seats.");
        session.SeatsBooked += input.Seats;
        db.SessionBookings.Add(new SessionBooking { SessionId = id, GuestName = input.Name.Trim(), Seats = input.Seats });
        return RoomResult.Ok;
    }

    public async Task<RoomResult> OfferAsync(Partner partner, int? id, HubOfferInput input, CancellationToken token)
    {
        if (partner.PartnerType != "restaurant") return RoomResult.NotFound;
        if (input.Start == default || input.End < input.Start) return RoomResult.Invalid("Enter a valid offer period.");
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
        if (offer.StartsOn != input.Start || offer.EndsOn != input.End) offer.EndedAt = null;
        offer.StartsOn = input.Start;
        offer.EndsOn = input.End;
        if (!id.HasValue) db.Listings.Add(item);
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
                StartsOn = today, EndsOn = today.AddDays(30)
            } });
        }
        return RoomResult.Ok;
    }

    public async Task<RoomResult> GuidePlaceAsync(Partner partner, int? id, HubGuidePlaceInput input, CancellationToken token)
    {
        if (partner.PartnerType != "guide") return RoomResult.NotFound;
        if (input.RateUnit is not ("hour" or "session" or "group")) return RoomResult.Invalid("Choose a rate unit.");
        if (!await db.Places.AnyAsync(row => row.Id == input.PlaceId && row.Kind == "destination" && row.Status == "live", token))
            return RoomResult.NotFound;

        var existing = await db.GuidePlaces.Include(row => row.Listing)
            .SingleOrDefaultAsync(row => row.PartnerId == partner.Id && row.PlaceId == input.PlaceId, token);
        if (existing is not null && existing.ListingId != id &&
            (id.HasValue || existing.Listing.HiddenReason != RemovedReason))
            return RoomResult.Conflict("This place is already listed. Edit its existing entry.");

        var place = id.HasValue ? await db.GuidePlaces.SingleOrDefaultAsync(row => row.ListingId == id && row.PartnerId == partner.Id &&
            (row.Listing.HiddenReason == null || row.Listing.HiddenReason != RemovedReason), token) : existing;
        if (id.HasValue && place is null) return RoomResult.NotFound;
        if (place is null)
        {
            place = new GuidePlace { PartnerId = partner.Id, Listing = new Listing { PartnerId = partner.Id, Kind = "guide_place" } };
            db.GuidePlaces.Add(place);
        }
        if (existing is not null && !id.HasValue)
        {
            existing.Listing.Moderation = "visible";
            existing.Listing.HiddenReason = null;
        }
        place.PlaceId = input.PlaceId;
        place.Rate = input.Price;
        place.RateUnit = input.RateUnit;
        place.DurationHours = input.Duration;
        place.Notes = HubService.Clean(input.Notes);
        place.OfferText = HubService.Clean(input.Offer);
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
        service.Scope = input.Scope.Trim();
        service.Availability = input.Availability.Trim();
        return RoomResult.Ok;
    }

    public async Task<RoomResult> RemoveAsync(Partner partner, int id, string kind, CancellationToken token)
    {
        var listing = await ForPartner(partner).Include(row => row.Activity).Include(row => row.GroupOffer).Include(row => row.GuidePlace)
            .SingleOrDefaultAsync(row => row.Id == id && row.Kind == kind, token);
        if (listing is null) return RoomResult.NotFound;

        var retain = await db.Reports.AnyAsync(row => row.ListingId == id, token) || await db.Promotions.AnyAsync(row => row.ListingId == id, token);
        if (listing.Activity is { } activity)
        {
            var sessions = db.ActivitySessions.Where(row => row.ActivityId == id);
            retain |= await sessions.AnyAsync(row => row.SeatsBooked > 0 || row.SessionBookings.Any() ||
                row.PartnerRequests.Any() || row.Recommendations.Any(), token);
            if (!retain) db.Activities.Remove(activity);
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

    private IQueryable<Listing> ForPartner(Partner partner) => db.Listings.Where(row => row.PartnerId == partner.Id &&
        (row.HiddenReason == null || row.HiddenReason != RemovedReason));

    private IQueryable<ActivitySession> SessionQuery(Partner partner) => db.ActivitySessions
        .Where(row => ForPartner(partner).Any(listing => listing.Id == row.ActivityId));
}