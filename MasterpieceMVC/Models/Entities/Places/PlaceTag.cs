namespace MasterpieceMVC.Models.Entities;

/// <summary>Facts about a place, used for matching.</summary>
public class PlaceTag
{
    public int PlaceId { get; set; }
    public int TagId { get; set; }

    public Place Place { get; set; } = null!;
    public Tag Tag { get; set; } = null!;
}
