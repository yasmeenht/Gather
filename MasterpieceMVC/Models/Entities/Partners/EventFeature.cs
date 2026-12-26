namespace MasterpieceMVC.Models.Entities;

/// <summary>One service or product in an event organiser's catalogue, for example chairs, flowers or a photographer.</summary>
public class EventFeature
{
    public int Id { get; set; }
    public int PartnerId { get; set; }
    public string Name { get; set; } = "";
    /// <summary>One of the ids in EventCatalog.Categories.</summary>
    public string Category { get; set; } = "other";
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public decimal Price { get; set; }
    /// <summary>One of: per_item, per_guest, per_event, per_hour.</summary>
    public string Unit { get; set; } = "";
    /// <summary>How many the organiser has on one day. Null: no limit.</summary>
    public int? Available { get; set; }
    /// <summary>In every basket from the start, for example delivery. Only the organiser can take it out.</summary>
    public bool AlwaysIncluded { get; set; }
    public bool IsHidden { get; set; }

    public Partner Partner { get; set; } = null!;
}
