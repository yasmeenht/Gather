using System.Globalization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Providers;
using MasterpieceMVC.Services.Tours;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Partners;

/// <summary>
/// Reads the public directory: visible partners (PartnerVisibility) and live curated places,
/// in the shape the member pages already read. Read-only; public fields only.
/// </summary>
public class ProviderQueryService(GatherDbContext db)
{
    private static readonly string[] Weekdays = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];

    // Activity partners in these categories are venues for "other" rooms (celebrations, study), not bookable sessions.
    private static readonly string[] VenueCategories = ["Celebration venue", "Study space"];

    private static readonly IReadOnlyList<object> None = [];

    public async Task<IReadOnlyList<ProviderDto>> GetVisibleAsync(CancellationToken cancellationToken)
    {
        var today = PartnerVisibility.AmmanToday();

        var partners = await PartnerVisibility.PublicDirectory(db.Partners.AsNoTracking(), today)
            .OrderBy(p => p.Id)
            .Select(p => new PartnerRow(
                p.Id, p.PartnerType, p.Name, p.Tagline, p.Description, p.Category, p.City.Name, p.Area, p.Landmark,
                p.ExperienceYears, p.MinGroup, p.MaxGroup, p.TotalSeats,
                p.PartnerTags.Select(t => new TagRow(t.TagId, t.Tag.Name, t.Tag.Kind)).ToList(),
                p.GalleryPhotos.OrderBy(g => g.SortOrder)
                    .Select(g => new PhotoRow(g.Id, g.Url, g.Caption, g.IsCover, g.Scene, g.Palette)).ToList(),
                p.PartnerHours.OrderBy(h => h.Weekday)
                    .Select(h => new HourRow(h.Weekday, h.IsClosed, h.OpensAt, h.ClosesAt)).ToList(),
                p.MenuCategories.OrderBy(c => c.SortOrder).Select(c => new CategoryRow(c.Id, c.Name)).ToList(),
                p.MenuItems.Where(m => m.Listing.Moderation == "visible").OrderBy(m => m.ListingId)
                    .Select(m => new MenuItemRow(m.ListingId, m.CategoryId, m.Name, m.Price, m.Description, m.IsSoldOut, m.PhotoUrl)).ToList(),
                p.Listings.Where(l => l.Kind == "activity" && l.Moderation == "visible" && l.Activity != null).OrderBy(l => l.Id)
                    .Select(l => new ActivityRow(
                        l.Activity!.ListingId, l.Activity.Name, l.Activity.Category, l.Activity.Description, l.Activity.Price,
                        l.Activity.DurationMinutes, l.Activity.MinGroup, l.Activity.MaxGroup, l.Activity.MinAge,
                        l.Activity.Status, l.Activity.VisitMode,
                        l.Activity.ActivitySessions.Where(s => s.SessionDate >= today)
                            .OrderBy(s => s.SessionDate).ThenBy(s => s.StartTime)
                            .Select(s => new SessionRow(s.Id, s.SessionDate, s.StartTime, s.Capacity, s.SeatsBooked, s.Status)).ToList()))
                    .ToList(),
                p.PartnerService != null && p.PartnerService.Listing.Moderation == "visible"
                    ? new ServiceRow(p.PartnerService.CoverageArea, p.PartnerService.Scope, p.PartnerService.Pricing,
                        p.PartnerService.Availability, p.PartnerService.IsActive)
                    : null,
                p.GuidePlaces.Where(row => row.Listing.Moderation == "visible" && row.Place.Status == "live")
                    .OrderBy(row => row.Place.Name)
                    .Select(row => new ProviderGuidePlaceDto(row.ListingId, row.Place.Name, row.Rate, row.RateUnit,
                        row.DurationHours, row.Notes, row.OfferText)).ToList(),
                p.GroupOffers.Where(row => row.Listing.Moderation == "visible" && row.EndedAt == null && row.EndsOn >= today &&
                        (row.MenuItem == null || row.MenuItem.Listing.Moderation == "visible"))
                    .OrderBy(row => row.StartsOn).ThenByDescending(row => row.PercentOff)
                    .Select(row => new OfferRow(row.Title, row.Description, row.PercentOff, row.MenuItem == null ? null : row.MenuItem.Name,
                        row.MinGroup, row.Days, row.FromTime, row.ToTime, row.StartsOn, row.EndsOn)).ToList()))
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        var tours = (await TourFacts.LoadAsync(TourFacts.Offered(db, today), cancellationToken)).ToLookup(tour => tour.GuideId);
        var places = await db.Places
            .AsNoTracking()
            .Where(p => p.Status == "live")
            .OrderBy(p => p.Id)
            .Select(p => new PlaceRow(
                p.Id, p.Kind, p.TownSection, p.Name, p.Category, p.Description, p.City != null ? p.City.Name : null, p.Area, p.PriceLabel,
                p.PlaceTags.Select(t => t.Tag.Name).ToList(),
                p.GalleryPhotos.OrderBy(g => g.SortOrder)
                    .Select(g => new PhotoRow(g.Id, g.Url, g.Caption, g.IsCover, g.Scene, g.Palette)).ToList()))
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        return [.. partners.Select(partner => ToDto(partner, [.. tours[partner.Id]])), .. places.Select(ToDto)];
    }

    private static ProviderDto ToDto(PartnerRow p, IReadOnlyList<TourFacts> tours)
    {
        var id = "partner-" + p.Id;
        var tags = p.Tags.Select(t => t.Name).Distinct().ToList();
        var planType = p.Type == "activity" ? (VenueCategories.Contains(p.Category) ? "other" : "activity") : null;
        var photos = p.Photos.Select(Photo).ToList();

        var activities = p.Activities.Select(a => new ProviderActivityDto(
            "activity-" + a.ListingId, a.Name, a.Category, a.Description, a.Price, a.DurationMinutes,
            a.MinGroup, a.MaxGroup, a.MinAge, a.Status, Mode(a.VisitMode, planType), tags)).ToList();

        var sessions = p.Activities.SelectMany(a => a.Sessions.Select(s => new ProviderSessionDto(
            "session-" + s.Id, "activity-" + a.ListingId,
            s.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            s.Time.ToString("HH:mm", CultureInfo.InvariantCulture),
            s.Capacity, s.Booked, s.Status))).ToList();

        var menu = p.Categories.Count == 0 && p.MenuItems.Count == 0 ? null : new ProviderMenuDto(
            p.Categories.Select(c => new ProviderMenuCategoryDto("category-" + c.Id, c.Name)).ToList(),
            p.MenuItems.Select(m => new ProviderMenuItemDto("dish-" + m.ListingId, "category-" + m.CategoryId, m.Name, m.Price,
                m.Description, [], m.IsSoldOut, m.PhotoUrl)).ToList());

        var service = p.Service is null && p.Type != "guide" ? null : new ProviderServiceDto(
            p.Service?.CoverageArea, p.Service?.Scope ?? "", p.Service?.Pricing, p.Service?.Availability ?? "",
            [], [], p.Service?.IsActive ?? true, p.GuidePlaces) { Tours = tours };
        var languages = p.Tags.Where(t => t.Kind == "language").ToList();

        var profile = new ProviderProfileDto(
            p.Name, p.Tagline, p.Description, p.City, p.Area, p.Landmark, p.Category,
            PriceLabel(p, service),
            tags,
            p.Tags.Where(t => t.Kind == "cuisine").Select(t => t.Name).Distinct().ToList(),
            languages.Select(t => t.Name).ToList(),
            p.ExperienceYears,
            p.MinGroup, p.MaxGroup,
            p.Hours.Select(h => new ProviderHourDto(Weekdays[h.Weekday],
                h.OpensAt?.ToString("HH:mm", CultureInfo.InvariantCulture),
                h.ClosesAt?.ToString("HH:mm", CultureInfo.InvariantCulture), h.IsClosed)).ToList(),
            p.TotalSeats is null ? null : new ProviderCapacityDto(p.MinGroup, p.MaxGroup, p.TotalSeats))
        {
            LanguageIds = p.Type == "guide" ? languages.ToDictionary(t => t.Name, t => t.Id) : null
        };

        return new ProviderDto(id, p.Type, p.Name, p.City, p.Area, p.Category, p.Category, planType, false,
            p.Description, tags, PhotoKey(p.Photos), photos, "approved", true,
            new ProviderWorkspaceDto(p.Type, true, profile, activities, sessions, menu, service, photos,
                [.. p.Offers.Select(o => new ProviderOfferDto(o.Title, o.Description, o.Percent, o.Dish, OfferTerms.Text(o.MinGroup, o.Days, o.From, o.To), o.Starts, o.Ends))], None));
    }

    /// <summary>Curated places are shown as activities and trips retain the destination flag.</summary>
    private static ProviderDto ToDto(PlaceRow p)
    {
        var photos = p.Photos.Select(Photo).ToList();
        var profile = new ProviderProfileDto(p.Name, null, p.Description, p.City, p.Area, null, p.Category, p.PriceLabel,
            p.Tags, [], [], null, null, null, [], null);
        return new ProviderDto("place-" + p.Id, "activity", p.Name, p.City, p.Area, p.Category, p.Category, null, p.Kind == "destination",
            p.Description, p.Tags, PhotoKey(p.Photos), photos, "approved", true,
            new ProviderWorkspaceDto("activity", true, profile, [], [], null, null, photos, [], None), p.TownSection);
    }

    private static ProviderPhotoDto Photo(PhotoRow g) =>
        new("photo-" + g.Id, g.Url ?? "", g.Caption, g.IsCover, g.Scene, g.Palette);

    /// <summary>"/assets/img/providers/terrace.jpg" → "terrace" (the key photoURL() and the cards use).</summary>
    private static string? PhotoKey(List<PhotoRow> photos)
    {
        var url = (photos.FirstOrDefault(g => g.IsCover) ?? photos.FirstOrDefault())?.Url;
        const string folder = "/assets/img/providers/";
        return url is not null && url.StartsWith(folder, StringComparison.OrdinalIgnoreCase)
            ? Path.GetFileNameWithoutExtension(url)
            : null;
    }

    /// <summary>The price line a card shows, built from real prices.</summary>
    private static string? PriceLabel(PartnerRow p, ProviderServiceDto? service)
    {
        if (p.Type == "restaurant" && p.MenuItems.Count > 0)
        {
            var min = p.MenuItems.Min(m => m.Price);
            var max = p.MenuItems.Max(m => m.Price);
            return min == max ? $"{Jd(min)} JD pp" : $"{Jd(min)}–{Jd(max)} JD pp";
        }
        if (p.Activities.Count > 0) return $"{Jd(p.Activities.Min(a => a.Price))} JD per person";
        // The lowest price a group can really get: the cheapest tour with a full group.
        if (service?.Tours.Select(tour => tour.Price?.PerPerson(tour.MaxGroup)).Min() is { } lowest) return $"Tours from {Jd(lowest)} JD per person";
        return service?.Pricing;
    }

    private static string Jd(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Mode(string visitMode, string? planType) => visitMode switch
    {
        "scheduled" => "Scheduled sessions",
        "walk_in" => "Walk in",
        _ => planType == "other" ? "Request a visit" : "Ask before visiting"
    };

    // ---------- query rows ----------

    private sealed record OfferRow(string Title, string? Description, byte Percent, string? Dish, short? MinGroup, byte Days, TimeOnly? From, TimeOnly? To, DateOnly Starts, DateOnly Ends);
    private sealed record TagRow(int Id, string Name, string Kind);
    private sealed record PhotoRow(int Id, string? Url, string? Caption, bool IsCover, string? Scene, string? Palette);
    private sealed record HourRow(byte Weekday, bool IsClosed, TimeOnly? OpensAt, TimeOnly? ClosesAt);
    private sealed record CategoryRow(int Id, string Name);
    private sealed record MenuItemRow(int ListingId, int CategoryId, string Name, decimal Price, string? Description, bool IsSoldOut, string? PhotoUrl);
    private sealed record SessionRow(int Id, DateOnly Date, TimeOnly Time, short Capacity, short Booked, string Status);
    private sealed record ActivityRow(int ListingId, string Name, string Category, string Description, decimal Price,
        short DurationMinutes, short MinGroup, short MaxGroup, byte MinAge, string Status, string VisitMode, List<SessionRow> Sessions);
    private sealed record ServiceRow(string? CoverageArea, string Scope, string? Pricing, string Availability, bool IsActive);
    private sealed record PartnerRow(int Id, string Type, string Name, string? Tagline, string? Description, string? Category,
        string City, string? Area, string? Landmark, byte? ExperienceYears, short? MinGroup, short? MaxGroup, short? TotalSeats,
        List<TagRow> Tags, List<PhotoRow> Photos, List<HourRow> Hours, List<CategoryRow> Categories, List<MenuItemRow> MenuItems,
        List<ActivityRow> Activities, ServiceRow? Service, List<ProviderGuidePlaceDto> GuidePlaces, List<OfferRow> Offers);
    private sealed record PlaceRow(int Id, string Kind, string? TownSection, string Name, string Category, string? Description, string? City, string Area,
        string? PriceLabel, List<string> Tags, List<PhotoRow> Photos);
}
