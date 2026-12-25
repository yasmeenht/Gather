namespace MasterpieceMVC.Models.Entities;

/// <summary>A date on which the partner takes no new bookings. Bookings confirmed before stay as they are.</summary>
public class PartnerClosedDay
{
    public int PartnerId { get; set; }
    public DateOnly ClosedOn { get; set; }
    /// <summary>Only the partner reads this note.</summary>
    public string? Note { get; set; }

    public Partner Partner { get; set; } = null!;
}
