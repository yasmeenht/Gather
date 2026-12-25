using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Matching;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Tours;

/// <summary>What a tour costs a group: a part for the group, a part per person, and the entry fees the guide does not pay.</summary>
public sealed record TourPrice(decimal Group, decimal Person, decimal Entry)
{
    public decimal Total(int people) => Group + (Person + Entry) * people;
    public decimal PerPerson(int people) => Math.Round(Total(people) / Math.Max(1, people), 2, MidpointRounding.AwayFromZero);

    /// <summary>"Guide 60 JD for the group + 5 JD each · entry 8 JD each"</summary>
    public string Text(bool entryIncluded)
    {
        var guide = string.Join(" + ", new[] { Group > 0 ? $"{PageText.Money(Group)} for the group" : "", Person > 0 ? $"{PageText.Money(Person)} each" : "" }.Where(part => part != ""));
        return $"Tour {guide} · " + (entryIncluded ? "entry fees included" : Entry > 0 ? $"entry {PageText.Money(Entry)} each" : "free entry");
    }
}

/// <summary>A place on the tour. Entry is null when Gather does not know the fee; the hours are null when nobody entered them.</summary>
public sealed record TourPlace(int Id, string Name, string Area, string? City, string? Region, MapPoint? Point, decimal? Entry,
    TimeOnly? Opens, TimeOnly? Closes, byte ClosedDays, string? Note, IReadOnlyList<string> Tags)
{
    /// <summary>"08:00 to 18:00, closed Fri", or null when nobody entered them.</summary>
    public string? HoursText => PlaceHoursText(Opens, Closes, ClosedDays);

    public static string? PlaceHoursText(TimeOnly? opens, TimeOnly? closes, byte closedDays)
    {
        var hours = opens is { } from && closes is { } until ? $"{from:HH\\:mm} to {until:HH\\:mm}" : "";
        var closed = closedDays == 0 ? "" : "closed " + Weekdays.Text(closedDays);
        return hours == "" && closed == "" ? null : string.Join(", ", new[] { hours, closed }.Where(text => text != ""));
    }

    /// <summary>Open for at least a part of the tour. Unknown hours never refuse a tour: the page says that they are not stated.</summary>
    public bool OpenDuring(DateOnly date, TimeOnly start, int minutes)
    {
        if (Weekdays.Has(ClosedDays, date.DayOfWeek)) return false;
        if (Opens is not { } opens || Closes is not { } closes) return true;
        var from = start.ToTimeSpan().TotalMinutes;
        return from < closes.ToTimeSpan().TotalMinutes && opens.ToTimeSpan().TotalMinutes < from + minutes;
    }
}

/// <summary>Everything the rules need to know about one tour, read once.</summary>
public sealed record TourFacts(int Id, int GuideId, string Guide, string Name, string Summary, int Minutes, bool FixedDates,
    decimal GroupPrice, decimal PersonPrice, decimal GuideFee, bool EntryIncluded, int MinGroup, int MaxGroup, IReadOnlyList<TourPlace> Places, IReadOnlyList<string> OwnTags)
{
    // What a reader sees next to the numbers.
    public string? Photo { get; init; }
    public int? GuideYears { get; init; }
    public IReadOnlyList<string> Languages { get; init; } = [];
    public string? MeetingPoint { get; init; }
    public string Transport { get; init; } = "unknown";
    public string? Included { get; init; }
    public string? NotIncluded { get; init; }

    public string? TransportText => Transport switch { "included" => "Included", "own" => "Your own", _ => null };

    /// <summary>Half of a normal day out. It decides which answer to "How long" a tour fits.</summary>
    public const int HalfDayMinutes = 300;

    /// <summary>Null while an entry fee is unknown: then the full price cannot be shown before the vote.</summary>
    public TourPrice? Price => EntryIncluded ? new(GroupPrice, PersonPrice + GuideFee, 0)
        : Places.Any(place => place.Entry is null) ? null : new(GroupPrice, PersonPrice + GuideFee, Places.Sum(place => place.Entry!.Value));

    public IReadOnlyList<string> Tags => [.. WishCatalogue.TourWords(OwnTags, Places.Select(place => place.Tags).ToList()), Minutes <= HalfDayMinutes ? "Half day" : "Full day"];

    /// <summary>"Petra, Little Petra": the route in a few words.</summary>
    public string Route => string.Join(", ", Places.Select(place => place.Name));

    public bool OpenDuring(DateOnly date, TimeOnly start) => Places.All(place => place.OpenDuring(date, start, Minutes));

    /// <summary>Tours that a group may be offered now: the guide is public and takes requests, and every place is still in the catalogue.</summary>
    public static IQueryable<TourPackage> Offered(GatherDbContext db, DateOnly today) =>
        from tour in db.TourPackages
        join guide in Partners.PartnerVisibility.PublicDirectory(db.Partners, today) on tour.PartnerId equals guide.Id
        where guide.PartnerType == "guide" && guide.AcceptGroups && tour.Status == "active" && tour.Listing.Moderation == "visible" &&
            tour.Stops.Any() && tour.Stops.All(stop => stop.Place.Status == "live")
        select tour;

    public static async Task<List<TourFacts>> LoadAsync(IQueryable<TourPackage> tours, CancellationToken token)
    {
        var rows = await tours.AsNoTracking().OrderBy(tour => tour.ListingId).Select(tour => new
        {
            tour.ListingId, tour.PartnerId, Guide = tour.Partner.Name, Fee = tour.Partner.MandatoryFeePerPerson, tour.Name, tour.Summary, tour.DurationMinutes, tour.FixedDates,
            tour.GroupPrice, tour.PersonPrice, tour.EntryIncluded, tour.MinGroup, tour.MaxGroup,
            tour.MeetingPoint, tour.Transport, tour.Included, tour.NotIncluded, tour.Partner.ExperienceYears,
            Photo = tour.PhotoUrl ?? tour.Stops.OrderBy(stop => stop.Position)
                .SelectMany(stop => stop.Place.GalleryPhotos.Where(photo => photo.Url != null).OrderByDescending(photo => photo.IsCover).ThenBy(photo => photo.SortOrder).Take(1)).Select(photo => photo.Url).FirstOrDefault(),
            Languages = tour.Listing.ListingTags.Where(link => link.Tag.Kind == "language").OrderBy(link => link.Tag.Name).Select(link => link.Tag.Name).ToList(),
            GuideLanguages = tour.Partner.PartnerTags.Where(link => link.Tag.Kind == "language").OrderBy(link => link.Tag.Name).Select(link => link.Tag.Name).ToList(),
            Tags = tour.Listing.ListingTags.Where(link => link.Tag.Kind != "language").Select(link => link.Tag.Name).ToList(),
            Stops = tour.Stops.OrderBy(stop => stop.Position).Select(stop => new
            {
                stop.PlaceId, stop.Note, stop.Place.Name, stop.Place.Area, stop.Place.Latitude, stop.Place.Longitude, stop.Place.PriceFrom, stop.Place.PriceLabel,
                stop.Place.MandatoryFeePerPerson, stop.Place.OpensAt, stop.Place.ClosesAt, stop.Place.ClosedWeekdays,
                City = stop.Place.City != null ? stop.Place.City.Name : null, Region = stop.Place.City != null ? stop.Place.City.Region : null,
                Tags = stop.Place.PlaceTags.Select(link => link.Tag.Name).ToList()
            }).ToList()
        }).AsSplitQuery().ToListAsync(token);

        return rows.Select(row => new TourFacts(row.ListingId, row.PartnerId, row.Guide, row.Name, row.Summary, row.DurationMinutes, row.FixedDates,
            row.GroupPrice, row.PersonPrice, row.Fee, row.EntryIncluded, row.MinGroup, row.MaxGroup,
            row.Stops.Select(stop => new TourPlace(stop.PlaceId, stop.Name, stop.Area, stop.City, stop.Region, Geography.Point(stop.Latitude, stop.Longitude),
                CataloguePrice.Entry(stop.PriceFrom, stop.PriceLabel, stop.MandatoryFeePerPerson),
                stop.OpensAt, stop.ClosesAt, stop.ClosedWeekdays, stop.Note, stop.Tags)).ToList(), row.Tags)
        {
            Photo = row.Photo, GuideYears = row.ExperienceYears, Languages = row.Languages.Count > 0 ? row.Languages : row.GuideLanguages,
            MeetingPoint = row.MeetingPoint, Transport = row.Transport, Included = row.Included, NotIncluded = row.NotIncluded
        }).ToList();
    }

    public static async Task<TourFacts?> FindAsync(GatherDbContext db, int tourId, CancellationToken token) =>
        (await LoadAsync(db.TourPackages.Where(tour => tour.ListingId == tourId), token)).SingleOrDefault();
}
