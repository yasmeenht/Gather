namespace MasterpieceMVC.Models.Entities;

/// <summary>Dietary tags on a dish, useful details on an activity.</summary>
public class ListingTag
{
    public int ListingId { get; set; }
    public int TagId { get; set; }

    public Listing Listing { get; set; } = null!;
    public Tag Tag { get; set; } = null!;
}
