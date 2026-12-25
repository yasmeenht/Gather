namespace MasterpieceMVC.Models.Entities;

/// <summary>Anything a partner publishes. Gives moderation, reports and promotions one thing to point at.</summary>
public class Listing
{
    public int Id { get; set; }
    public int PartnerId { get; set; }
    /// <summary>One of: menu_item, activity, offer, guide_place, tour, service.</summary>
    public string Kind { get; set; } = "";
    /// <summary>One of: visible, hidden.</summary>
    public string Moderation { get; set; } = "visible";
    public string? HiddenReason { get; set; }
    public int? ModeratedBy { get; set; }
    /// <summary>The partner asked for another look</summary>
    public DateTime? ReviewRequestedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Partner Partner { get; set; } = null!;
    public ApplicationUser? ModeratedByUser { get; set; }

    public ICollection<ListingTag> ListingTags { get; set; } = [];
    public MenuItem? MenuItem { get; set; }
    public Activity? Activity { get; set; }
    public GroupOffer? GroupOffer { get; set; }
    public GuidePlace? GuidePlace { get; set; }
    public TourPackage? Tour { get; set; }
    public PartnerService? PartnerService { get; set; }
    public ICollection<Promotion> Promotions { get; set; } = [];
    public ICollection<Report> Reports { get; set; } = [];
}
