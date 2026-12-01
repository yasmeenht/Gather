namespace MasterpieceMVC.Models.Entities;

/// <summary>Which tags satisfy a choice, e.g. “Sports &amp; courts” covers padel and tennis.</summary>
public class OptionTag
{
    public int OptionId { get; set; }
    public int TagId { get; set; }

    public PreferenceOption Option { get; set; } = null!;
    public Tag Tag { get; set; } = null!;
}
