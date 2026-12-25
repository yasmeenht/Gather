namespace MasterpieceMVC.Models.Entities;

/// <summary>Destinations and local picks managed by admins, not owned by a partner.</summary>
public class Place
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Destinations can be guided and recommended for trips. One of: destination, venue.</summary>
    public string Kind { get; set; } = "venue";
    public string Category { get; set; } = "";
    public string? Description { get; set; }
    public int? CityId { get; set; }
    public string Area { get; set; } = "";
    public decimal MandatoryFeePerPerson { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? PriceLabel { get; set; }
    /// <summary>Per person, for the group budget limit</summary>
    public decimal? PriceFrom { get; set; }
    /// <summary>Opening hours of a destination. Both null means Gather does not know them.</summary>
    public TimeOnly? OpensAt { get; set; }
    public TimeOnly? ClosesAt { get; set; }
    /// <summary>Closed on these weekdays, as in Helpers/Weekdays. 0 is none.</summary>
    public byte ClosedWeekdays { get; set; }
    public string? WebsiteUrl { get; set; }
    public string? ReservationUrl { get; set; }
    public string? Notes { get; set; }
    /// <summary>Curated from an outside source</summary>
    public decimal? Rating { get; set; }
    public int? RatingCount { get; set; }
    /// <summary>Where it appears on New to town. One of: local_favorites, things_to_do, cultural_spots, meeting_places.</summary>
    public string? TownSection { get; set; }
    /// <summary>One of: review, live, hidden.</summary>
    public string Status { get; set; } = "review";
    public int? AddedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public City? City { get; set; }
    public ApplicationUser? AddedByUser { get; set; }

    public ICollection<SavedPlace> SavedPlaces { get; set; } = [];
    public ICollection<PlaceTag> PlaceTags { get; set; } = [];
    public ICollection<GalleryPhoto> GalleryPhotos { get; set; } = [];
    public ICollection<Recommendation> Recommendations { get; set; } = [];
    public ICollection<GuidePlace> GuidePlaces { get; set; } = [];
}
