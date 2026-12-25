namespace MasterpieceMVC.Models.Entities;

/// <summary>A percentage off the whole bill or one dish, between two dates.</summary>
public class GroupOffer
{
    public int ListingId { get; set; }
    public int PartnerId { get; set; }
    /// <summary>Null means the whole bill</summary>
    public int? MenuItemId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public byte PercentOff { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }
    /// <summary>Smallest group that gets it. Null means every group.</summary>
    public short? MinGroup { get; set; }
    /// <summary>One bit per day, Sunday first (see Weekdays).</summary>
    public byte Days { get; set; } = 127;
    /// <summary>Arrival time. Both times are set, or none.</summary>
    public TimeOnly? FromTime { get; set; }
    public TimeOnly? ToTime { get; set; }
    /// <summary>The partner saved the conditions above. Only then may the offer change a group's price.</summary>
    public bool TermsChecked { get; set; }
    /// <summary>Ended early by the partner</summary>
    public DateTime? EndedAt { get; set; }

    public Listing Listing { get; set; } = null!;
    public Partner Partner { get; set; } = null!;
    public MenuItem? MenuItem { get; set; }
}
