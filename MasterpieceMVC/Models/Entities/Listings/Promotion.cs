namespace MasterpieceMVC.Models.Entities;

/// <summary>A request to feature a listing, reviewed by an admin. Not used yet: partners pay by subscription.</summary>
public class Promotion
{
    public int Id { get; set; }
    public int ListingId { get; set; }
    /// <summary>7, 14 or 30 days</summary>
    public short Days { get; set; }
    /// <summary>One of: group_plans, home_spotlight.</summary>
    public string Placement { get; set; } = "";
    /// <summary>Price when requested</summary>
    public decimal Price { get; set; }
    public string? Note { get; set; }
    /// <summary>One of: pending, approved, rejected, ended.</summary>
    public string Status { get; set; } = "pending";
    public string? Reason { get; set; }
    public int? ReviewedBy { get; set; }
    public DateTime? StartsAt { get; set; }
    public DateTime? EndsAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Listing Listing { get; set; } = null!;
    public ApplicationUser? ReviewedByUser { get; set; }
}
