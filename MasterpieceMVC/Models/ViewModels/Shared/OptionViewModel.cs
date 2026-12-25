namespace MasterpieceMVC.Models.ViewModels.Shared;

/// <summary>One saved option of a room (a place, partner or session) as every member may see it.</summary>
public class OptionViewModel
{
    public string Name { get; set; } = "";
    public string Area { get; set; } = "";
    /// <summary>The city, unless the area already names it.</summary>
    public string City { get; set; } = "";
    /// <summary>Area and city together.</summary>
    public string Place { get; set; } = "";
    public string Category { get; set; } = "";
    public List<string> Tags { get; set; } = [];
    public string Price { get; set; } = "";
    public string? Rating { get; set; }
    public int? Reviews { get; set; }
    public string Hours { get; set; } = "";
    public PhotoViewModel Photo { get; set; } = null!;
    public List<string> Reasons { get; set; } = [];

    /// <summary>"Sat 12 Dec · 18:00" for an activity with a fixed session.</summary>
    public string? Session { get; set; }

    /// <summary>"Group feast, 20% off": already inside the price.</summary>
    public string? Offer { get; set; }

    /// <summary>The guided tour, with its guide and its places.</summary>
    public MasterpieceMVC.Services.Tours.TourFacts? Tour { get; set; }

    /// <summary>Set when the place has changed its price since the option was saved.</summary>
    public string? NewPrice { get; set; }
    public bool Unavailable { get; set; }
    public string? UnavailableReason { get; set; }

    /// <summary>For the photos and details dialog; null when the place is no longer public.</summary>
    public string? ProviderId { get; set; }
    public string ProviderName { get; set; } = "";
    public bool IsRestaurant { get; set; }
    public int RoomId { get; set; }
}
