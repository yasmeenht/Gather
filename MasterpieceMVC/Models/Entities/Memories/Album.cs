namespace MasterpieceMVC.Models.Entities;

/// <summary>The shared gallery of a completed room and how it is styled.</summary>
public class Album
{
    public int Id { get; set; }
    public int RoomId { get; set; }
    public string Title { get; set; } = "";
    public string? StickyNote { get; set; }
    /// <summary>One of: scrapbook, sunny, lilac, midnight, garden, cobalt.</summary>
    public string Theme { get; set; } = "scrapbook";
    /// <summary>One of: scrap, collage, polaroid, wall.</summary>
    public string Layout { get; set; } = "scrap";
    public string Background { get; set; } = "#F5EEDF";
    public string Accent { get; set; } = "#FF6A4D";
    /// <summary>One of: paper, dots, grid, lines, stars, none.</summary>
    public string Texture { get; set; } = "paper";
    /// <summary>One of: pola, print, bare.</summary>
    public string Frame { get; set; } = "pola";
    public bool ShowTape { get; set; } = true;
    public bool ShowPins { get; set; }
    public bool ShowDoodles { get; set; } = true;
    public bool ShowExtras { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Room Room { get; set; } = null!;

    public ICollection<Photo> Photos { get; set; } = [];
}
