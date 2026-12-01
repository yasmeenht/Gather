namespace MasterpieceMVC.Models.Entities;

/// <summary>How a guide or event manager helps: coverage, scope, pricing, availability.</summary>
public class PartnerService
{
    public int ListingId { get; set; }
    public int PartnerId { get; set; }
    public string? CoverageArea { get; set; }
    public string Scope { get; set; } = "";
    public string? Pricing { get; set; }
    public string Availability { get; set; } = "";
    public bool IsActive { get; set; } = true;

    public Listing Listing { get; set; } = null!;
    public Partner Partner { get; set; } = null!;
}
