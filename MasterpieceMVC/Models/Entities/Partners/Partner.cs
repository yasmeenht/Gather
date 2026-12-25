namespace MasterpieceMVC.Models.Entities;

/// <summary>An approved business or guide: its workspace, public profile and settings.</summary>
public class Partner
{
    public int Id { get; set; }
    public int ApplicationId { get; set; }
    public int OwnerId { get; set; }
    /// <summary>One of: restaurant, activity, guide, events.</summary>
    public string PartnerType { get; set; } = "";
    /// <summary>One of: active, suspended.</summary>
    public string Status { get; set; } = "active";
    public string? SuspensionReason { get; set; }
    /// <summary>Publishing is the partner’s own choice</summary>
    public bool IsPublished { get; set; }
    public byte SetupStep { get; set; }
    public DateTime? SetupDoneAt { get; set; }
    public string Name { get; set; } = "";
    public string? Tagline { get; set; }
    public string? Description { get; set; }
    public string? Category { get; set; }
    /// <summary>One of: low, medium, high.</summary>
    public string? PriceRange { get; set; }
    // Null means the legacy home-city policy. An explicit empty list declares no coverage.
    public string? ServiceCityIdsJson { get; set; }
    public int CityId { get; set; }
    public string? Area { get; set; }
    public string? StreetAddress { get; set; }
    public string? Landmark { get; set; }
    public string? MapUrl { get; set; }
    public decimal MandatoryFeePerPerson { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Whatsapp { get; set; }
    public byte? ExperienceYears { get; set; }
    public short? MinGroup { get; set; }
    public short? MaxGroup { get; set; }
    public short? TotalSeats { get; set; }
    /// <summary>Restaurant: seats for Gather groups. Null means all of TotalSeats.</summary>
    public short? GatherSeats { get; set; }
    /// <summary>Restaurant: how long a group usually stays</summary>
    public short VisitMinutes { get; set; } = 120;
    /// <summary>Guide: the shortest time between a request and a private tour, in hours</summary>
    public short TourNoticeHours { get; set; } = 24;
    /// <summary>Guide: how many tours they lead on one day</summary>
    public byte ToursPerDay { get; set; } = 1;
    public bool EmailAlerts { get; set; } = true;
    public bool AutoReply { get; set; }
    public bool ShowPrices { get; set; } = true;
    /// <summary>Off pauses new requests</summary>
    public bool AcceptGroups { get; set; } = true;
    public string? BookingUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public PartnerApplication Application { get; set; } = null!;
    public ApplicationUser Owner { get; set; } = null!;
    public City City { get; set; } = null!;

    public ICollection<Notification> Notifications { get; set; } = [];
    public ICollection<GalleryPhoto> GalleryPhotos { get; set; } = [];
    public ICollection<Recommendation> Recommendations { get; set; } = [];
    public ICollection<PartnerSubscription> PartnerSubscriptions { get; set; } = [];
    public ICollection<PartnerHour> PartnerHours { get; set; } = [];
    public ICollection<PartnerClosedDay> ClosedDays { get; set; } = [];
    public ICollection<PartnerSeatWindow> SeatWindows { get; set; } = [];
    public ICollection<PartnerTag> PartnerTags { get; set; } = [];
    public ICollection<PartnerDailyStat> PartnerDailyStats { get; set; } = [];
    public ICollection<Listing> Listings { get; set; } = [];
    public ICollection<MenuCategory> MenuCategories { get; set; } = [];
    public ICollection<MenuItem> MenuItems { get; set; } = [];
    public ICollection<GroupOffer> GroupOffers { get; set; } = [];
    public ICollection<GuidePlace> GuidePlaces { get; set; } = [];
    public ICollection<TourPackage> Tours { get; set; } = [];
    public PartnerService? PartnerService { get; set; }
    public ICollection<PartnerRequest> PartnerRequests { get; set; } = [];
}
