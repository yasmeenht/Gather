namespace MasterpieceMVC.Models.Entities;

/// <summary>A dish with its price.</summary>
public class MenuItem
{
    public int ListingId { get; set; }
    public int PartnerId { get; set; }
    public int CategoryId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public string? PhotoUrl { get; set; }
    /// <summary>Chef’s pick</summary>
    public bool IsPopular { get; set; }
    public bool IsSoldOut { get; set; }

    public Listing Listing { get; set; } = null!;
    public Partner Partner { get; set; } = null!;
    public MenuCategory Category { get; set; } = null!;

    public ICollection<GroupOffer> GroupOffers { get; set; } = [];
}
