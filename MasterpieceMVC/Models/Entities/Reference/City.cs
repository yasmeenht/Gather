namespace MasterpieceMVC.Models.Entities;

/// <summary>Cities offered when planning a room or applying as a partner, with their region.</summary>
public class City
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>One of: north, central, south.</summary>
    public string Region { get; set; } = "";
}
