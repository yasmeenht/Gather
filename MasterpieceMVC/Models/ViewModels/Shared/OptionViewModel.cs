namespace MasterpieceMVC.Models.ViewModels.Shared;

/// <summary>One saved option of a room (a place, partner or session) as every member may see it.</summary>
public class OptionViewModel
{
    public string Name { get; set; } = "";
    public string Area { get; set; } = "";
    public string Price { get; set; } = "";
    public string? Rating { get; set; }
    public string Hours { get; set; } = "";
    public PhotoViewModel Photo { get; set; } = null!;
    public List<string> Reasons { get; set; } = [];

    /// <summary>"Sat 12 Dec · 18:00" for an activity with a fixed session.</summary>
    public string? Session { get; set; }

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
