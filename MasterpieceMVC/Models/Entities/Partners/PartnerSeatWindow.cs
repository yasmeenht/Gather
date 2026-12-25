namespace MasterpieceMVC.Models.Entities;

/// <summary>Another number of seats for Gather at certain hours, for example 12 seats on Friday evenings. 0 closes those hours to groups.</summary>
public class PartnerSeatWindow
{
    public int Id { get; set; }
    public int PartnerId { get; set; }
    /// <summary>One bit per day, Sunday first (see Weekdays).</summary>
    public byte Days { get; set; } = 127;
    public TimeOnly FromTime { get; set; }
    /// <summary>Before FromTime means after midnight.</summary>
    public TimeOnly ToTime { get; set; }
    public short Seats { get; set; }

    public Partner Partner { get; set; } = null!;
}
