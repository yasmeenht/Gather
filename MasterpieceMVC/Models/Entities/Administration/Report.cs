namespace MasterpieceMVC.Models.Entities;

/// <summary>A report about one photo, one room or one partner listing.</summary>
public class Report
{
    public int Id { get; set; }
    public int ReporterId { get; set; }
    public int? PhotoId { get; set; }
    public int? RoomId { get; set; }
    public int? ListingId { get; set; }
    /// <summary>One of: no_permission, inappropriate, harassment, spam, other.</summary>
    public string Reason { get; set; } = "";
    public string? Context { get; set; }
    /// <summary>One of: open, dismissed, removed.</summary>
    public string Status { get; set; } = "open";
    public int? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ApplicationUser Reporter { get; set; } = null!;
    public Photo? Photo { get; set; }
    public Room? Room { get; set; }
    public Listing? Listing { get; set; }
    public ApplicationUser? ReviewedByUser { get; set; }
}
