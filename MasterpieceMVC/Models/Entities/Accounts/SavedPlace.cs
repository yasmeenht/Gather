namespace MasterpieceMVC.Models.Entities;

/// <summary>Places a user keeps on their profile.</summary>
public class SavedPlace
{
    public int UserId { get; set; }
    public int PlaceId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ApplicationUser User { get; set; } = null!;
    public Place Place { get; set; } = null!;
}
