namespace MasterpieceMVC.Models.Entities;

/// <summary>Hearts on a photo.</summary>
public class PhotoLike
{
    public int PhotoId { get; set; }
    public int UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Photo Photo { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;
}
