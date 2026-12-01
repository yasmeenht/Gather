namespace MasterpieceMVC.Models.Entities;

/// <summary>A month or a year a partner paid for, or the free first month. An admin activates it.</summary>
public class PartnerSubscription
{
    public int Id { get; set; }
    public int PartnerId { get; set; }
    /// <summary>One of: trial, monthly, yearly.</summary>
    public string PlanCode { get; set; } = "";
    /// <summary>Price when requested; 0 for the free month</summary>
    public decimal Price { get; set; }
    /// <summary>From the transfer receipt, never card details</summary>
    public string? PaymentReference { get; set; }
    /// <summary>Ended and upcoming periods are worked out from the dates. One of: pending, active, rejected.</summary>
    public string Status { get; set; } = "pending";
    /// <summary>Why it was rejected</summary>
    public string? Reason { get; set; }
    public DateOnly? StartsOn { get; set; }
    /// <summary>Last day covered</summary>
    public DateOnly? EndsOn { get; set; }
    public int? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Partner Partner { get; set; } = null!;
    public ApplicationUser? ReviewedByUser { get; set; }
}
