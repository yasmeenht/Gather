namespace MasterpieceMVC.Models.Entities;

/// <summary>Opening hours per weekday, with optional rooftop opening.</summary>
public class PartnerHour
{
    public int PartnerId { get; set; }
    /// <summary>0 is Sunday</summary>
    public byte Weekday { get; set; }
    public bool IsClosed { get; set; } = true;
    public TimeOnly? OpensAt { get; set; }
    /// <summary>May be after midnight</summary>
    public TimeOnly? ClosesAt { get; set; }
    public TimeOnly? RooftopOpensAt { get; set; }

    public Partner Partner { get; set; } = null!;
}
