namespace MasterpieceMVC.Models.Entities;

/// <summary>Views per day for Insights. Request counts come from the requests themselves.</summary>
public class PartnerDailyStat
{
    public int PartnerId { get; set; }
    public DateOnly StatDate { get; set; }
    public int ProfileViews { get; set; }
    public int ListingOpens { get; set; }

    public Partner Partner { get; set; } = null!;
}
