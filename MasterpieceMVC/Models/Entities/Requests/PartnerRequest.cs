namespace MasterpieceMVC.Models.Entities;

/// <summary>A room’s reservation request or event brief sent to one partner, with the price they offered.</summary>
public class PartnerRequest
{
    public int Id { get; set; }
    public int RoomId { get; set; }
    public int PartnerId { get; set; }
    public int RequestedBy { get; set; }
    /// <summary>A brief becomes a reservation once the group picks its offer. One of: reservation, brief.</summary>
    public string Intent { get; set; } = "reservation";
    /// <summary>One of: new, in_progress, confirmed, declined.</summary>
    public string Status { get; set; } = "new";
    public DateOnly RequestedDate { get; set; }
    public TimeOnly? RequestedTime { get; set; }
    public short GroupSize { get; set; }
    public decimal TotalBudget { get; set; }
    public int? SessionId { get; set; }
    public int? GuidePlaceId { get; set; }
    /// <summary>Preferred guide language, a tag</summary>
    public int? LanguageId { get; set; }
    public string? Note { get; set; }
    /// <summary>Event offer: total price</summary>
    public decimal? OfferTotal { get; set; }
    public string? OfferIncludes { get; set; }
    public DateOnly? OfferDate { get; set; }
    public DateTime? OfferedAt { get; set; }
    public int? OfferVersion { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Room Room { get; set; } = null!;
    public Partner Partner { get; set; } = null!;
    public ApplicationUser RequestedByUser { get; set; } = null!;
    public ActivitySession? Session { get; set; }
    public GuidePlace? GuidePlace { get; set; }
    public Tag? Language { get; set; }

    public ICollection<Notification> Notifications { get; set; } = [];
    public ICollection<Recommendation> Recommendations { get; set; } = [];
    public ICollection<OfferItem> OfferItems { get; set; } = [];
    public ICollection<RequestMessage> RequestMessages { get; set; } = [];
    public SessionBooking? SessionBooking { get; set; }
}
