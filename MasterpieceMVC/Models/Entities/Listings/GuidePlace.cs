namespace MasterpieceMVC.Models.Entities;

/// <summary>A destination a guide covers and the rate for it.</summary>
public class GuidePlace
{
    public int ListingId { get; set; }
    public int PartnerId { get; set; }
    public int PlaceId { get; set; }
    public decimal Rate { get; set; }
    /// <summary>One of: hour, session, group.</summary>
    public string RateUnit { get; set; } = "session";
    public decimal? DurationHours { get; set; }
    public string? Notes { get; set; }
    public string? OfferText { get; set; }

    public Listing Listing { get; set; } = null!;
    public Partner Partner { get; set; } = null!;
    public Place Place { get; set; } = null!;

    public ICollection<PartnerRequest> PartnerRequests { get; set; } = [];
}
