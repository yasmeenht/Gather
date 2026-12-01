namespace MasterpieceMVC.Models.Entities;

/// <summary>Something a group can do at an activity provider.</summary>
public class Activity
{
    public int ListingId { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>Per person</summary>
    public decimal Price { get; set; }
    public short DurationMinutes { get; set; }
    public short MinGroup { get; set; }
    public short MaxGroup { get; set; }
    public byte MinAge { get; set; }
    /// <summary>One of: walk_in, ask_first, scheduled.</summary>
    public string VisitMode { get; set; } = "ask_first";
    public string? PhotoUrl { get; set; }
    /// <summary>One of: active, paused.</summary>
    public string Status { get; set; } = "active";

    public Listing Listing { get; set; } = null!;

    public ICollection<ActivitySession> ActivitySessions { get; set; } = [];
}
