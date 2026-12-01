namespace MasterpieceMVC.Models.Entities;

/// <summary>People tagged in a photo.</summary>
public class PhotoTag
{
    public int PhotoId { get; set; }
    public int UserId { get; set; }

    public Photo Photo { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;
}
