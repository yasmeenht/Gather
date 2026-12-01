namespace MasterpieceMVC.Models.Entities;

/// <summary>A photo on a profile, or in a shared gallery when it has an album.</summary>
public class Photo
{
    public int Id { get; set; }
    /// <summary>Who added it</summary>
    public int UserId { get; set; }
    /// <summary>Null means a profile post</summary>
    public int? AlbumId { get; set; }
    /// <summary>The profile post it was shared from</summary>
    public int? SourcePhotoId { get; set; }
    public string Url { get; set; } = "";
    public string? Caption { get; set; }
    public string? Location { get; set; }
    public decimal? AspectRatio { get; set; }
    /// <summary>Gallery only, like size and look</summary>
    public short Rotation { get; set; }
    /// <summary>One of: s, m, l.</summary>
    public string Size { get; set; } = "m";
    /// <summary>One of: none, warm, fade, bw, pop.</summary>
    public string Look { get; set; } = "none";
    public short SortOrder { get; set; }
    /// <summary>Taken down after a report</summary>
    public DateTime? RemovedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ApplicationUser User { get; set; } = null!;
    public Album? Album { get; set; }
    public Photo? SourcePhoto { get; set; }

    public ICollection<PhotoTag> PhotoTags { get; set; } = [];
    public ICollection<PhotoLike> PhotoLikes { get; set; } = [];
    public ICollection<Report> Reports { get; set; } = [];
}
